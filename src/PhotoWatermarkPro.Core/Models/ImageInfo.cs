namespace PhotoWatermarkPro.Core.Models;

public sealed class ImageMetadataEntry
{
    public string Group { get; set; } = string.Empty;
    public string Tag { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}

public sealed class ImageInfo
{
    public string FilePath { get; set; } = string.Empty;
    public string FileName => string.IsNullOrEmpty(FilePath) ? string.Empty : Path.GetFileName(FilePath);
    public SupportedImageFormat Format { get; set; }
    public string FormatDisplay => Format switch
    {
        SupportedImageFormat.Jpeg => "JPEG",
        SupportedImageFormat.Png => "PNG",
        SupportedImageFormat.WebP => "WEBP",
        SupportedImageFormat.Bmp => "BMP",
        SupportedImageFormat.Tiff => "TIFF",
        SupportedImageFormat.Gif => "GIF (Frame 1)",
        SupportedImageFormat.Ico => "ICO",
        SupportedImageFormat.Svg => "SVG",
        _ => "Unknown"
    };

    public int Width { get; set; }
    public int Height { get; set; }
    public int RawWidth { get; set; }
    public int RawHeight { get; set; }
    public long FileSizeBytes { get; set; }
    public double DpiX { get; set; } = 96;
    public double DpiY { get; set; } = 96;
    public int ExifOrientation { get; set; } = 1;
    public bool HasAlpha { get; set; }
    public string ColorSpace { get; set; } = "sRGB";
    public int BitsPerPixel { get; set; } = 32;
    public string CameraMake { get; set; } = string.Empty;
    public string CameraModel { get; set; } = string.Empty;
    public string DateTaken { get; set; } = string.Empty;
    public string ExposureInfo { get; set; } = string.Empty;
    public bool HasGpsData { get; set; }
    public bool HasIccProfile { get; set; }
    public bool HasExifData { get; set; }
    public int FrameCount { get; set; } = 1;
    public List<ImageMetadataEntry> Entries { get; set; } = new();

    public string DimensionsDisplay => Width > 0 && Height > 0 ? $"{Width} × {Height} px" : "—";
    public string FileSizeDisplay => FormatBytes(FileSizeBytes);
    public string CameraDisplay => $"{CameraMake} {CameraModel}".Trim();

    public static string FormatBytes(long bytes)
    {
        if (bytes < 0) return "0 B";
        string[] units = ["B", "KB", "MB", "GB"];
        double val = bytes;
        int idx = 0;
        while (val >= 1024 && idx < units.Length - 1)
        {
            val /= 1024;
            idx++;
        }
        return idx == 0 ? $"{bytes} B" : $"{val:0.##} {units[idx]}";
    }
}
