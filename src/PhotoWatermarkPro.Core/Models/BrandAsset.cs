namespace PhotoWatermarkPro.Core.Models;

public sealed class BrandAsset
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "Brand Asset";
    public BrandAssetType AssetType { get; set; } = BrandAssetType.Logo;
    public string Category { get; set; } = "General";
    /// <summary>File path reference for logos/images (never duplicates large binaries in DB).</summary>
    public string FilePath { get; set; } = string.Empty;
    /// <summary>Text signature value, hex color, or font family name depending on AssetType.</summary>
    public string TextValue { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#FF1976D2";
    public string FontFamily { get; set; } = "DejaVu Sans";
    public double DefaultOpacity { get; set; } = 0.85;
    public PositionPreset DefaultPosition { get; set; } = PositionPreset.BottomRight;
    /// <summary>Optional serialized WatermarkLayer JSON for complete saved watermark configurations.</summary>
    public string ConfigJson { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
}
