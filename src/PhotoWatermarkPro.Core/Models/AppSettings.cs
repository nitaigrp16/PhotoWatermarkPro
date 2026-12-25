namespace PhotoWatermarkPro.Core.Models;

public sealed class AppSettings
{
    public ThemeMode Theme { get; set; } = ThemeMode.Dark;
    public string Language { get; set; } = "en";
    public string DefaultOutputDirectory { get; set; } = string.Empty;
    public WatermarkLayerType DefaultWatermarkType { get; set; } = WatermarkLayerType.Text;
    public double DefaultOpacity { get; set; } = 0.85;
    public string DefaultLogoPath { get; set; } = string.Empty;
    public string DefaultFontFamily { get; set; } = "DejaVu Sans";
    public PositionPreset DefaultPosition { get; set; } = PositionPreset.BottomRight;
    public ExportImageFormat DefaultOutputFormat { get; set; } = ExportImageFormat.Png;
    public int DefaultJpegQuality { get; set; } = 92;
    public MetadataPolicy DefaultMetadataPolicy { get; set; } = MetadataPolicy.RemoveGpsOnly;
    public bool PreserveColorProfile { get; set; } = true;
    /// <summary>Max parallel batch workers (1..4). Lower values save RAM on 4 GB PCs.</summary>
    public int MaxBatchConcurrency { get; set; } = 2;
    /// <summary>Soft image megapixel cap for safety warning (default 100 MP).</summary>
    public int MaxImageMegapixels { get; set; } = 100;
    public bool EnableNotifications { get; set; } = true;
    public int UndoHistoryLimit { get; set; } = 50;
    public bool AutoSaveProjectReminder { get; set; } = true;
    public bool ShowAlignmentGuides { get; set; } = true;
    public bool SnapToGuides { get; set; } = true;
    public double SnapThresholdPixels { get; set; } = 10.0;
    public List<string> RecentFiles { get; set; } = new();
    public List<string> RecentProjects { get; set; } = new();

    public AppSettings Clone()
    {
        var copy = (AppSettings)MemberwiseClone();
        copy.RecentFiles = new List<string>(RecentFiles);
        copy.RecentProjects = new List<string>(RecentProjects);
        return copy;
    }

    public static AppSettings CreateDefaults() => new();
}
