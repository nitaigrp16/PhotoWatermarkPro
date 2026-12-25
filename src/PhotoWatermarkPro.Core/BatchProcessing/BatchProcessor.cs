using Microsoft.Extensions.Logging;
using PhotoWatermarkPro.Core.Export;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.Services;

namespace PhotoWatermarkPro.Core.BatchProcessing;

public interface IBatchProcessor
{
    bool IsRunning { get; }
    bool IsPaused { get; }
    void Pause();
    void Resume();
    Task<BatchProgressReport> ProcessAsync(
        IList<BatchItem> items,
        IReadOnlyList<WatermarkLayer> defaultLayers,
        ExportSettings settings,
        ImageAdjustments? adjustments = null,
        IReadOnlyDictionary<string, WatermarkTemplate>? templateLookup = null,
        string defaultTemplateName = "Default",
        int maxConcurrency = 2,
        IProgress<BatchProgressReport>? progress = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Memory-aware batch processor that loads, watermarks, encodes, and immediately disposes
/// each image with bounded concurrency so hundreds of images can run on 4 GB RAM PCs.
/// Supports pause, resume, cancel, skip existing, retry failed, and per-item templates.
/// </summary>
public sealed class BatchProcessor(
    IExportService exportService,
    IHistoryService historyService,
    ILogger<BatchProcessor> logger) : IBatchProcessor
{
    private readonly ManualResetEventSlim _pauseGate = new(true);
    private volatile bool _isRunning;
    private volatile bool _isPaused;

    public bool IsRunning => _isRunning;
    public bool IsPaused => _isPaused;

    public void Pause()
    {
        if (!_isRunning) return;
        _isPaused = true;
        _pauseGate.Reset();
        logger.LogInformation("Batch processing paused.");
    }

    public void Resume()
    {
        _isPaused = false;
        _pauseGate.Set();
        logger.LogInformation("Batch processing resumed.");
    }

    public async Task<BatchProgressReport> ProcessAsync(
        IList<BatchItem> items,
        IReadOnlyList<WatermarkLayer> defaultLayers,
        ExportSettings settings,
        ImageAdjustments? adjustments = null,
        IReadOnlyDictionary<string, WatermarkTemplate>? templateLookup = null,
        string defaultTemplateName = "Default",
        int maxConcurrency = 2,
        IProgress<BatchProgressReport>? progress = null,
        CancellationToken cancellationToken = default)
    {
        _isRunning = true;
        _isPaused = false;
        _pauseGate.Set();
        historyService.IncrementBatchRuns();

        var targets = items.Where(i => i.Status is BatchItemStatus.Pending or BatchItemStatus.Failed or BatchItemStatus.Cancelled).ToList();
        int total = items.Count;
        int concurrency = Math.Clamp(maxConcurrency, 1, 4);
        using var semaphore = new SemaphoreSlim(concurrency, concurrency);

        int seqCounter = settings.SequenceStart - 1;
        int processedSinceGc = 0;
        var reportLock = new object();

        void EmitProgress(string currentFile, bool running)
        {
            var snap = BuildReport(items, total, currentFile, running, _isPaused);
            progress?.Report(snap);
        }

        try
        {
            EmitProgress(string.Empty, true);

            var tasks = targets.Select(async item =>
            {
                bool acquired = false;
                try
                {
                    await semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
                    acquired = true;

                    // Respect pause gate without busy-looping
                    while (!_pauseGate.IsSet)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        EmitProgress(item.FileName, true);
                        await Task.Delay(150, cancellationToken).ConfigureAwait(false);
                    }

                    cancellationToken.ThrowIfCancellationRequested();

                    int seq = Interlocked.Increment(ref seqCounter);
                    item.Status = BatchItemStatus.Processing;
                    item.StatusMessage = "Processing…";
                    item.ErrorMessage = string.Empty;
                    EmitProgress(item.FileName, true);

                    var itemLayers = defaultLayers;
                    var itemTemplateName = defaultTemplateName;
                    if (!string.IsNullOrWhiteSpace(item.AssignedTemplateId) &&
                        templateLookup is not null &&
                        templateLookup.TryGetValue(item.AssignedTemplateId, out var assigned))
                    {
                        itemLayers = assigned.Layers;
                        itemTemplateName = assigned.Name;
                    }

                    var result = await exportService.ExportSingleAsync(
                        item.SourcePath,
                        itemLayers,
                        settings,
                        adjustments,
                        itemTemplateName,
                        seq,
                        recordHistory: true,
                        cancellationToken).ConfigureAwait(false);

                    if (cancellationToken.IsCancellationRequested)
                    {
                        item.Status = BatchItemStatus.Cancelled;
                        item.StatusMessage = "Cancelled";
                    }
                    else if (result.Success && result.Skipped)
                    {
                        item.Status = BatchItemStatus.Skipped;
                        item.OutputPath = result.OutputPath;
                        item.OutputSizeBytes = result.OutputSizeBytes;
                        item.StatusMessage = "Skipped (exists)";
                    }
                    else if (result.Success)
                    {
                        item.Status = BatchItemStatus.Completed;
                        item.OutputPath = result.OutputPath;
                        item.OutputSizeBytes = result.OutputSizeBytes;
                        item.StatusMessage = result.Warnings.Count > 0 ? $"Done ({result.Warnings.Count} warning)" : "Completed";
                    }
                    else
                    {
                        item.Status = BatchItemStatus.Failed;
                        item.ErrorMessage = result.ErrorMessage ?? "Unknown processing error";
                        item.StatusMessage = "Failed";
                    }

                    // Periodic gentle memory trim for large batches on 4 GB RAM systems
                    if (Interlocked.Increment(ref processedSinceGc) % 25 == 0)
                    {
                        GC.Collect(1, GCCollectionMode.Optimized, false);
                    }

                    lock (reportLock)
                    {
                        EmitProgress(item.FileName, true);
                    }
                }
                catch (OperationCanceledException)
                {
                    item.Status = BatchItemStatus.Cancelled;
                    item.StatusMessage = "Cancelled";
                    lock (reportLock)
                    {
                        EmitProgress(item.FileName, true);
                    }
                }
                catch (Exception ex)
                {
                    item.Status = BatchItemStatus.Failed;
                    item.ErrorMessage = ex.Message;
                    item.StatusMessage = "Failed";
                    logger.LogError(ex, "Batch item failed: {FileName}", item.FileName);
                    lock (reportLock)
                    {
                        EmitProgress(item.FileName, true);
                    }
                }
                finally
                {
                    if (acquired)
                        semaphore.Release();
                }
            }).ToList();

            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        finally
        {
            _isRunning = false;
            _isPaused = false;
            _pauseGate.Set();
        }

        var finalReport = BuildReport(items, total, string.Empty, false, false);
        progress?.Report(finalReport);
        logger.LogInformation("Batch finished: {Completed} completed, {Skipped} skipped, {Failed} failed, {Cancelled} cancelled",
            finalReport.Completed, finalReport.Skipped, finalReport.Failed, finalReport.Cancelled);
        return finalReport;
    }

    private static BatchProgressReport BuildReport(IList<BatchItem> items, int total, string currentFile, bool running, bool paused) => new()
    {
        Total = total,
        Completed = items.Count(i => i.Status == BatchItemStatus.Completed),
        Processing = items.Count(i => i.Status == BatchItemStatus.Processing),
        Failed = items.Count(i => i.Status == BatchItemStatus.Failed),
        Skipped = items.Count(i => i.Status == BatchItemStatus.Skipped),
        Cancelled = items.Count(i => i.Status == BatchItemStatus.Cancelled),
        CurrentFileName = currentFile,
        IsRunning = running,
        IsPaused = paused
    };
}
