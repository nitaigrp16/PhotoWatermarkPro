namespace PhotoWatermarkPro.Core.Models;

public sealed class HistoryRecord
{
    public long Id { get; set; }
    public DateTime ProcessedUtc { get; set; } = DateTime.UtcNow;
    public string SourcePath { get; set; } = string.Empty;
    public string SourceFileName { get; set; } = string.Empty;
    public string OutputPath { get; set; } = string.Empty;
    public string OutputFileName { get; set; } = string.Empty;
    public string WatermarkType { get; set; } = "Text";
    public string TemplateName { get; set; } = "Custom";
    public string OutputFormat { get; set; } = "PNG";
    public int Width { get; set; }
    public int Height { get; set; }
    public long OutputSizeBytes { get; set; }
    public string Status { get; set; } = "Completed";
    public string ErrorMessage { get; set; } = string.Empty;
    public int WatermarkCount { get; set; } = 1;
    /// <summary>Serialized layer configuration JSON so settings can be reused.</summary>
    public string ConfigSnapshotJson { get; set; } = string.Empty;

    public string DimensionsDisplay => Width > 0 && Height > 0 ? $"{Width} × {Height}" : "—";
    public string LocalDateDisplay => ProcessedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
    public string OutputSizeDisplay => OutputSizeBytes > 0 ? ImageInfo.FormatBytes(OutputSizeBytes) : "—";
}

public sealed class DashboardStats
{
    public int TotalImagesProcessed { get; set; }
    public int TotalWatermarksApplied { get; set; }
    public int SavedTemplatesCount { get; set; }
    public int BrandAssetsCount { get; set; }
    public int TotalBatchRuns { get; set; }
    public int FailedOperations { get; set; }
    public long TotalOutputBytes { get; set; }
    public string TotalOutputSizeDisplay => ImageInfo.FormatBytes(TotalOutputBytes);
}
