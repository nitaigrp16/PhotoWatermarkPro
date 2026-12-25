using System.Text.Json.Serialization;

namespace PhotoWatermarkPro.Core.Models;

/// <summary>
/// Represents a single watermark layer (Text, Logo, or Image), optionally repeating/tiled.
/// Coordinates are normalized or relative to the rendered image dimensions so templates
/// and preview/export remain consistent across different image sizes.
/// </summary>
public sealed class WatermarkLayer
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "Watermark Layer";
    public WatermarkLayerType Type { get; set; } = WatermarkLayerType.Text;
    public bool IsEnabled { get; set; } = true;
    public int ZIndex { get; set; }

    // Common positioning & transform
    public PositionPreset PositionPreset { get; set; } = PositionPreset.BottomRight;
    /// <summary>Normalized X coordinate (0..1) of layer center when PositionPreset is Custom.</summary>
    public double CustomX { get; set; } = 0.5;
    /// <summary>Normalized Y coordinate (0..1) of layer center when PositionPreset is Custom.</summary>
    public double CustomY { get; set; } = 0.5;
    /// <summary>Horizontal offset in pixels (scaled relative to ReferenceShortEdge when ScaleWithImage is true).</summary>
    public double OffsetX { get; set; }
    /// <summary>Vertical offset in pixels.</summary>
    public double OffsetY { get; set; }
    /// <summary>Safe margin from image edges in percent of short edge (0..25).</summary>
    public double MarginPercent { get; set; } = 4.0;
    /// <summary>Padding around watermark box contents in pixels.</summary>
    public double Padding { get; set; } = 12.0;
    /// <summary>Opacity from 0.0 (transparent) to 1.0 (opaque).</summary>
    public double Opacity { get; set; } = 0.85;
    /// <summary>Rotation angle in degrees (-180..180).</summary>
    public double RotationDegrees { get; set; }
    /// <summary>When true, sizes and offsets scale proportionally to image dimensions.</summary>
    public bool ScaleWithImage { get; set; } = true;
    /// <summary>Reference short edge in pixels for relative sizing (default 1080px).</summary>
    public double ReferenceShortEdge { get; set; } = 1080.0;

    // Text properties
    public string Text { get; set; } = "© NitaiStudio";
    public string FontFamily { get; set; } = "DejaVu Sans";
    /// <summary>Font size in pixels at ReferenceShortEdge (or absolute px if ScaleWithImage is false).</summary>
    public double FontSize { get; set; } = 44.0;
    /// <summary>Font weight (100..900, 400 normal, 700 bold).</summary>
    public int FontWeight { get; set; } = 600;
    public bool IsBold { get; set; } = true;
    public bool IsItalic { get; set; }
    public bool IsUnderline { get; set; }
    public string TextColorHex { get; set; } = "#FFFFFFFF";
    public double LetterSpacing { get; set; }
    public double LineSpacing { get; set; } = 1.25;
    public TextAlignMode TextAlignment { get; set; } = TextAlignMode.Center;
    /// <summary>Maximum text wrap width as percent of image width (0 disables wrapping).</summary>
    public double MaxWrapWidthPercent { get; set; } = 85.0;

    // Text gradient
    public bool UseGradient { get; set; }
    public string GradientStartHex { get; set; } = "#FFFFFFFF";
    public string GradientEndHex { get; set; } = "#FFFFD54F";
    public double GradientAngleDegrees { get; set; }

    // Text outline / stroke
    public bool EnableStroke { get; set; }
    public string StrokeColorHex { get; set; } = "#CC000000";
    public double StrokeWidth { get; set; } = 2.0;

    // Shadow (shared by text and logo)
    public bool EnableShadow { get; set; } = true;
    public string ShadowColorHex { get; set; } = "#99000000";
    public double ShadowOffsetX { get; set; } = 3.0;
    public double ShadowOffsetY { get; set; } = 3.0;
    public double ShadowBlur { get; set; } = 6.0;

    // Background label / card (shared by text and logo)
    public bool EnableBackground { get; set; }
    public string BackgroundColorHex { get; set; } = "#990B192E";
    public double BackgroundOpacity { get; set; } = 0.7;
    public double BackgroundCornerRadius { get; set; } = 10.0;
    public double BackgroundPaddingX { get; set; } = 18.0;
    public double BackgroundPaddingY { get; set; } = 10.0;

    // Border / outline for logo or image watermark
    public bool EnableBorder { get; set; }
    public string BorderColorHex { get; set; } = "#FFFFFFFF";
    public double BorderWidth { get; set; } = 2.0;
    public double BorderCornerRadius { get; set; } = 8.0;

    // Logo / Image properties
    public string ImagePath { get; set; } = string.Empty;
    /// <summary>Width of logo/image watermark as percent of base image short edge (1..100).</summary>
    public double ScalePercent { get; set; } = 22.0;
    public bool MaintainAspectRatio { get; set; } = true;
    /// <summary>Height multiplier relative to natural aspect ratio when MaintainAspectRatio is false.</summary>
    public double NonUniformHeightFactor { get; set; } = 1.0;
    public bool EnableLogoOutline { get; set; }
    public string LogoOutlineColorHex { get; set; } = "#FFFFFFFF";
    public double LogoOutlineWidth { get; set; } = 3.0;

    // Repeating / Tiled properties
    public RepeatingPatternMode PatternMode { get; set; } = RepeatingPatternMode.None;
    /// <summary>Horizontal gap between tiles as percent of short edge (or px if not scaling).</summary>
    public double TileSpacingX { get; set; } = 24.0;
    /// <summary>Vertical gap between tiles as percent of short edge.</summary>
    public double TileSpacingY { get; set; } = 18.0;
    /// <summary>Density multiplier (0.25 sparse .. 3.0 dense).</summary>
    public double PatternDensity { get; set; } = 1.0;
    /// <summary>Custom angle in degrees for diagonal/custom repeating pattern.</summary>
    public double PatternAngleDegrees { get; set; } = -30.0;
    /// <summary>Horizontal stagger offset fraction (0..1) on alternate rows.</summary>
    public double PatternOffsetX { get; set; } = 0.5;
    /// <summary>Vertical pattern origin offset fraction (0..1).</summary>
    public double PatternOffsetY { get; set; }

    [JsonIgnore]
    public bool IsRepeating => PatternMode != RepeatingPatternMode.None;

    public WatermarkLayer Clone()
    {
        return (WatermarkLayer)MemberwiseClone();
    }

    public static WatermarkLayer CreateDefaultText(string text = "© NitaiStudio") => new()
    {
        Name = "Text Watermark",
        Type = WatermarkLayerType.Text,
        Text = text,
        FontFamily = "DejaVu Sans",
        FontSize = 48,
        IsBold = true,
        FontWeight = 700,
        TextColorHex = "#FFFFFFFF",
        Opacity = 0.85,
        PositionPreset = PositionPreset.BottomRight,
        MarginPercent = 4.0,
        EnableShadow = true,
        ShadowColorHex = "#AA000000",
        ShadowOffsetX = 2,
        ShadowOffsetY = 2,
        ShadowBlur = 5
    };

    public static WatermarkLayer CreateDefaultLogo(string logoPath = "") => new()
    {
        Name = "Logo Watermark",
        Type = WatermarkLayerType.Logo,
        ImagePath = logoPath,
        ScalePercent = 20.0,
        MaintainAspectRatio = true,
        Opacity = 0.90,
        PositionPreset = PositionPreset.BottomRight,
        MarginPercent = 4.0,
        EnableShadow = true,
        ShadowColorHex = "#66000000",
        ShadowOffsetX = 2,
        ShadowOffsetY = 2,
        ShadowBlur = 4
    };

    public static WatermarkLayer CreateDefaultRepeating(string text = "© NitaiStudio") => new()
    {
        Name = "Repeating Pattern",
        Type = WatermarkLayerType.Text,
        Text = text,
        FontFamily = "DejaVu Sans",
        FontSize = 38,
        IsBold = true,
        FontWeight = 700,
        TextColorHex = "#FFFFFFFF",
        Opacity = 0.28,
        PatternMode = RepeatingPatternMode.Diagonal,
        PatternAngleDegrees = -30,
        TileSpacingX = 26,
        TileSpacingY = 20,
        PatternDensity = 1.0,
        PatternOffsetX = 0.5,
        EnableShadow = false
    };
}
