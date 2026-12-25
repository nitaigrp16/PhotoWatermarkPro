using CommunityToolkit.Mvvm.ComponentModel;

namespace PhotoWatermarkPro.Core.Models;

public partial class BatchItem : ObservableObject
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N")[..10];
    public string SourcePath { get; init; } = string.Empty;
    public string FileName => Path.GetFileName(SourcePath);

    [ObservableProperty]
    private int _index;

    [ObservableProperty]
    private string _dimensions = "—";

    [ObservableProperty]
    private string _format = "—";

    [ObservableProperty]
    private long _sourceSizeBytes;

    [ObservableProperty]
    private BatchItemStatus _status = BatchItemStatus.Pending;

    [ObservableProperty]
    private string _statusMessage = "Queued";

    [ObservableProperty]
    private string _outputPath = string.Empty;

    [ObservableProperty]
    private long _outputSizeBytes;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private string? _assignedTemplateId;

    [ObservableProperty]
    private string _assignedTemplateName = "Default";

    public string SourceSizeDisplay => ImageInfo.FormatBytes(SourceSizeBytes);
    public string OutputSizeDisplay => OutputSizeBytes > 0 ? ImageInfo.FormatBytes(OutputSizeBytes) : "—";
}

public sealed class BatchProgressReport
{
    public int Total { get; init; }
    public int Completed { get; init; }
    public int Processing { get; init; }
    public int Failed { get; init; }
    public int Skipped { get; init; }
    public int Cancelled { get; init; }
    public int Remaining => Math.Max(0, Total - Completed - Failed - Skipped - Cancelled);
    public double OverallPercent => Total == 0 ? 0 : (double)(Completed + Failed + Skipped + Cancelled) / Total * 100.0;
    public string CurrentFileName { get; init; } = string.Empty;
    public bool IsPaused { get; init; }
    public bool IsRunning { get; init; }
}
