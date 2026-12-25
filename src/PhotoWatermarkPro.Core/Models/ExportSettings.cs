namespace PhotoWatermarkPro.Core.Models;

public sealed class ExportSettings
{
    public ExportImageFormat OutputFormat { get; set; } = ExportImageFormat.Png;
    public int JpegQuality { get; set; } = 92;
    public int WebPQuality { get; set; } = 90;
    public bool WebPLossless { get; set; }
    /// <summary>PNG compression level hint (0 fast/none .. 9 smallest).</summary>
    public int PngCompressionLevel { get; set; } = 6;
    /// <summary>Background fill color used only when user explicitly confirms flattening transparency to JPEG/BMP.</summary>
    public string FlattenBackgroundHex { get; set; } = "#FFFFFFFF";
    public bool AllowTransparencyFlatten { get; set; }
    public bool TiffUseCompression { get; set; } = true;

    // Metadata
    public MetadataPolicy MetadataPolicy { get; set; } = MetadataPolicy.RemoveGpsOnly;
    public bool PreserveColorProfile { get; set; } = true;
    public bool PreserveOrientation { get; set; } = true;

    // Output management
    public string OutputDirectory { get; set; } = string.Empty;
    /// <summary>
    /// Supported tokens: {name}, {prefix}, {suffix}, {seq}, {seq:000}, {date}, {time}, {format}, {w}, {h}
    /// </summary>
    public string FilenameTemplate { get; set; } = "{prefix}{name}{suffix}";
    public string Prefix { get; set; } = string.Empty;
    public string Suffix { get; set; } = "_watermarked";
    public int SequenceStart { get; set; } = 1;
    public ConflictResolution ConflictResolution { get; set; } = ConflictResolution.AutoRename;

    // Optional resize override at export
    public int MaxExportWidth { get; set; }
    public int MaxExportHeight { get; set; }

    public ExportSettings Clone() => (ExportSettings)MemberwiseClone();
}
