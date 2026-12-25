namespace PhotoWatermarkPro.Core.Models;

public enum SupportedImageFormat
{
    Unknown = 0,
    Jpeg,
    Png,
    WebP,
    Bmp,
    Tiff,
    Gif,
    Ico,
    Svg
}

public enum ExportImageFormat
{
    Original = 0,
    Jpeg,
    Png,
    WebP,
    Bmp,
    Tiff
}

public enum WatermarkLayerType
{
    Text = 0,
    Logo = 1,
    Image = 2
}

public enum PositionPreset
{
    TopLeft = 0,
    TopCenter = 1,
    TopRight = 2,
    MiddleLeft = 3,
    Center = 4,
    MiddleRight = 5,
    BottomLeft = 6,
    BottomCenter = 7,
    BottomRight = 8,
    Custom = 9
}

public enum TextAlignMode
{
    Left = 0,
    Center = 1,
    Right = 2
}

public enum RepeatingPatternMode
{
    None = 0,
    Diagonal = 1,
    Horizontal = 2,
    Vertical = 3,
    CustomAngle = 4
}

public enum MetadataPolicy
{
    PreserveAll = 0,
    RemoveGpsOnly = 1,
    RemoveAll = 2
}

public enum ConflictResolution
{
    AutoRename = 0,
    Skip = 1,
    Overwrite = 2,
    Ask = 3
}

public enum ThemeMode
{
    Dark = 0,
    Light = 1,
    System = 2
}

public enum BatchItemStatus
{
    Pending = 0,
    Processing = 1,
    Completed = 2,
    Skipped = 3,
    Failed = 4,
    Cancelled = 5
}

public enum BrandAssetType
{
    Logo = 0,
    TextSignature = 1,
    BrandColor = 2,
    BrandFont = 3,
    WatermarkConfig = 4
}

public enum PreviewComparisonMode
{
    Watermarked = 0,
    Original = 1,
    SideBySide = 2,
    BeforeAfterSlider = 3
}

public enum NavPage
{
    Dashboard = 0,
    WatermarkEditor,
    TextWatermark,
    LogoWatermark,
    ImageWatermark,
    BatchWatermark,
    RepeatingWatermark,
    TemplateLibrary,
    BrandKit,
    ImagePreview,
    ProcessingHistory,
    Settings,
    HelpSupport,
    About
}

public enum ResizeMode
{
    None = 0,
    ExactDimensions,
    FitWithinBox,
    ByWidth,
    ByHeight,
    ByPercentage
}
