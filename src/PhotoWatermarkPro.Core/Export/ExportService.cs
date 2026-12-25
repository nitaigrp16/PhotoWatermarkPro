using Microsoft.Extensions.Logging;
using PhotoWatermarkPro.Core.ImageProcessing;
using PhotoWatermarkPro.Core.Metadata;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.Services;
using PhotoWatermarkPro.Core.WatermarkEngine;
using SkiaSharp;
using System.Text.Json;

namespace PhotoWatermarkPro.Core.Export;

public sealed record ExportResult(
    bool Success,
    bool Skipped,
    string OutputPath,
    int OutputWidth,
    int OutputHeight,
    long OutputSizeBytes,
    string FormatName,
    int WatermarksApplied,
    List<string> Warnings,
    string? ErrorMessage = null);

public interface IExportService
{
    Task<ExportResult> ExportSingleAsync(
        string sourcePath,
        IReadOnlyList<WatermarkLayer> layers,
        ExportSettings settings,
        ImageAdjustments? adjustments = null,
        string? templateName = null,
        int sequenceNumber = 1,
        bool recordHistory = true,
        CancellationToken cancellationToken = default);

    long EstimateEncodedSizeBytes(
        SKBitmap watermarkedBitmap,
        ExportImageFormat targetFormat,
        SupportedImageFormat sourceFormat,
        ExportSettings settings);

    bool WillFlattenTransparency(
        SKBitmap bitmap,
        ExportImageFormat requestedFormat,
        SupportedImageFormat sourceFormat);
}

public sealed class ExportService(
    IImageCodecService codecService,
    IMetadataService metadataService,
    IWatermarkEngine watermarkEngine,
    IHistoryService historyService,
    AppPaths appPaths,
    ILogger<ExportService> logger) : IExportService
{
    public async Task<ExportResult> ExportSingleAsync(
        string sourcePath,
        IReadOnlyList<WatermarkLayer> layers,
        ExportSettings settings,
        ImageAdjustments? adjustments = null,
        string? templateName = null,
        int sequenceNumber = 1,
        bool recordHistory = true,
        CancellationToken cancellationToken = default)
    {
        var warnings = new List<string>();
        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!File.Exists(sourcePath))
            {
                var err = ErrorCatalog.Get(AppErrorCode.MissingSourceFile, sourcePath);
                return Fail(sourcePath, err.Message);
            }

            var sourceFormat = MetadataService.DetectFormat(sourcePath);
            if (sourceFormat == SupportedImageFormat.Unknown)
            {
                var err = ErrorCatalog.Get(AppErrorCode.UnsupportedFormat, Path.GetExtension(sourcePath));
                return Fail(sourcePath, err.Message);
            }

            var outputDir = string.IsNullOrWhiteSpace(settings.OutputDirectory)
                ? appPaths.DefaultOutputDirectory
                : settings.OutputDirectory;
            Directory.CreateDirectory(outputDir);

            var targetFormat = codecService.ResolveOutputFormat(settings.OutputFormat, sourceFormat);
            var ext = codecService.GetFileExtension(targetFormat);

            // Execute CPU image work off the UI thread
            return await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var rawMeta = settings.MetadataPolicy == MetadataPolicy.RemoveAll && !settings.PreserveColorProfile
                    ? null
                    : metadataService.ExtractRawMetadata(sourcePath);

                using var sourceBitmap = codecService.LoadImageNormalized(sourcePath);
                cancellationToken.ThrowIfCancellationRequested();

                using var rendered = watermarkEngine.Render(sourceBitmap, layers, adjustments, cancellationToken);
                warnings.AddRange(rendered.Warnings);

                var outW = rendered.Bitmap.Width;
                var outH = rendered.Bitmap.Height;
                var baseName = FilenameTemplateService.BuildBaseName(
                    sourcePath, settings, sequenceNumber, ext.TrimStart('.'), outW, outH);

                var resolved = FilenameTemplateService.ResolveOutputPath(
                    sourcePath, outputDir, baseName, ext, settings.ConflictResolution);

                if (resolved.ShouldSkip)
                {
                    logger.LogInformation("Skipped existing output {OutputPath}", resolved.FullPath);
                    return new ExportResult(true, true, resolved.FullPath, outW, outH,
                        new FileInfo(resolved.FullPath).Length, targetFormat.ToString().ToUpperInvariant(), 0, warnings);
                }

                // Never overwrite source image even under Overwrite unless explicitly targeted outside source
                if (string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(resolved.FullPath), StringComparison.OrdinalIgnoreCase))
                {
                    var safeName = baseName + "_watermarked";
                    resolved = FilenameTemplateService.ResolveOutputPath(
                        sourcePath, outputDir, safeName, ext, ConflictResolution.AutoRename);
                    warnings.Add("Prevented overwriting the original source image; saved to a new filename instead.");
                }

                byte[] encoded = codecService.Encode(rendered.Bitmap, targetFormat, sourceFormat, settings, rawMeta);

                // Atomic write via temp file in destination directory (falls back to AppPaths.TempDirectory if needed)
                var destDir = Path.GetDirectoryName(resolved.FullPath)!;
                Directory.CreateDirectory(destDir);
                var tempPath = Path.Combine(destDir, $".pwp_{Guid.NewGuid():N}.tmp");
                try
                {
                    File.WriteAllBytes(tempPath, encoded);
                    File.Move(tempPath, resolved.FullPath, overwrite: true);
                }
                finally
                {
                    if (File.Exists(tempPath))
                    {
                        try { File.Delete(tempPath); } catch { }
                    }
                }

                if (recordHistory)
                {
                    var enabledTypes = layers.Where(l => l.IsEnabled).Select(l => l.IsRepeating ? "Repeating" : l.Type.ToString()).Distinct().ToList();
                    var typeLabel = enabledTypes.Count == 0 ? "None" : string.Join(" + ", enabledTypes);
                    historyService.AddRecord(new HistoryRecord
                    {
                        ProcessedUtc = DateTime.UtcNow,
                        SourcePath = sourcePath,
                        SourceFileName = Path.GetFileName(sourcePath),
                        OutputPath = resolved.FullPath,
                        OutputFileName = Path.GetFileName(resolved.FullPath),
                        WatermarkType = typeLabel,
                        TemplateName = string.IsNullOrWhiteSpace(templateName) ? "Custom" : templateName,
                        OutputFormat = targetFormat.ToString().ToUpperInvariant(),
                        Width = outW,
                        Height = outH,
                        OutputSizeBytes = encoded.LongLength,
                        Status = "Completed",
                        WatermarkCount = rendered.WatermarksDrawn,
                        ConfigSnapshotJson = JsonSerializer.Serialize(layers.Select(l => l.Clone()).ToList())
                    });
                }

                logger.LogInformation("Exported {OutputPath} ({Width}x{Height}, {Bytes} bytes, {Count} watermarks)",
                    resolved.FullPath, outW, outH, encoded.LongLength, rendered.WatermarksDrawn);

                return new ExportResult(
                    true,
                    false,
                    resolved.FullPath,
                    outW,
                    outH,
                    encoded.LongLength,
                    targetFormat.ToString().ToUpperInvariant(),
                    rendered.WatermarksDrawn,
                    warnings);
            }, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return new ExportResult(false, false, string.Empty, 0, 0, 0, string.Empty, 0, warnings,
                ErrorCatalog.Get(AppErrorCode.Cancelled).Message);
        }
        catch (Exception ex)
        {
            var err = ErrorCatalog.ClassifyException(ex, Path.GetFileName(sourcePath));
            logger.LogError(ex, "Export failed for {SourceFile}", Path.GetFileName(sourcePath));

            if (recordHistory)
            {
                historyService.AddRecord(new HistoryRecord
                {
                    ProcessedUtc = DateTime.UtcNow,
                    SourcePath = sourcePath,
                    SourceFileName = Path.GetFileName(sourcePath),
                    OutputPath = string.Empty,
                    OutputFileName = "—",
                    WatermarkType = "—",
                    TemplateName = templateName ?? "Custom",
                    OutputFormat = settings.OutputFormat.ToString().ToUpperInvariant(),
                    Status = "Failed",
                    ErrorMessage = err.Message
                });
            }

            return Fail(sourcePath, ex.Message);
        }
    }

    public long EstimateEncodedSizeBytes(
        SKBitmap watermarkedBitmap,
        ExportImageFormat targetFormat,
        SupportedImageFormat sourceFormat,
        ExportSettings settings)
    {
        try
        {
            var previewSettings = settings.Clone();
            previewSettings.AllowTransparencyFlatten = true;
            previewSettings.MetadataPolicy = MetadataPolicy.RemoveAll;
            var encoded = codecService.Encode(watermarkedBitmap, targetFormat, sourceFormat, previewSettings, null);
            return encoded.LongLength;
        }
        catch
        {
            return 0;
        }
    }

    public bool WillFlattenTransparency(SKBitmap bitmap, ExportImageFormat requestedFormat, SupportedImageFormat sourceFormat)
    {
        var resolved = codecService.ResolveOutputFormat(requestedFormat, sourceFormat);
        return resolved == ExportImageFormat.Jpeg && codecService.HasNonOpaqueAlpha(bitmap);
    }

    private static ExportResult Fail(string _, string message) =>
        new(false, false, string.Empty, 0, 0, 0, string.Empty, 0, new List<string>(), message);
}
