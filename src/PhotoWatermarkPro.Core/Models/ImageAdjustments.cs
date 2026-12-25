namespace PhotoWatermarkPro.Core.Models;

/// <summary>
/// Lightweight pre-watermark image editing adjustments (non-destructive).
/// </summary>
public sealed class ImageAdjustments
{
    public bool Enabled { get; set; }

    // Resize
    public ResizeMode ResizeMode { get; set; } = ResizeMode.None;
    public int TargetWidth { get; set; } = 1920;
    public int TargetHeight { get; set; } = 1080;
    public double ResizePercent { get; set; } = 100.0;
    public bool MaintainAspectRatio { get; set; } = true;

    // Crop (normalized 0..1 rectangle)
    public bool EnableCrop { get; set; }
    public double CropLeft { get; set; }
    public double CropTop { get; set; }
    public double CropWidth { get; set; } = 1.0;
    public double CropHeight { get; set; } = 1.0;

    // Transform
    /// <summary>Clockwise rotation: 0, 90, 180, or 270 degrees.</summary>
    public int RotateDegrees { get; set; }
    public bool FlipHorizontal { get; set; }
    public bool FlipVertical { get; set; }

    // Color adjustments (-100 .. +100)
    public double Brightness { get; set; }
    public double Contrast { get; set; }
    public double Saturation { get; set; }

    public bool HasAnyAdjustment =>
        ResizeMode != ResizeMode.None ||
        EnableCrop ||
        RotateDegrees % 360 != 0 ||
        FlipHorizontal ||
        FlipVertical ||
        Math.Abs(Brightness) > 0.01 ||
        Math.Abs(Contrast) > 0.01 ||
        Math.Abs(Saturation) > 0.01;

    public ImageAdjustments Clone() => (ImageAdjustments)MemberwiseClone();

    public void Reset()
    {
        Enabled = false;
        ResizeMode = ResizeMode.None;
        TargetWidth = 1920;
        TargetHeight = 1080;
        ResizePercent = 100.0;
        MaintainAspectRatio = true;
        EnableCrop = false;
        CropLeft = 0;
        CropTop = 0;
        CropWidth = 1.0;
        CropHeight = 1.0;
        RotateDegrees = 0;
        FlipHorizontal = false;
        FlipVertical = false;
        Brightness = 0;
        Contrast = 0;
        Saturation = 0;
    }
}
