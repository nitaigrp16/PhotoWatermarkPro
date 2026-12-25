namespace PhotoWatermarkPro.Core.Services;

public enum AppErrorCode
{
    UnsupportedFormat,
    CorruptedImage,
    InvalidLogo,
    MissingFont,
    InvalidOutputDirectory,
    AccessDenied,
    InsufficientStorage,
    ImageTooLarge,
    EncodingFailure,
    BatchFailure,
    Cancelled,
    MissingSourceFile,
    InvalidTemplate,
    InvalidProject,
    TransparencyWarning,
    Unknown
}

public sealed record AppErrorInfo(AppErrorCode Code, string Title, string Message, string RecoverySuggestion);

public static class ErrorCatalog
{
    public static AppErrorInfo Get(AppErrorCode code, string? detail = null)
    {
        var suffix = string.IsNullOrWhiteSpace(detail) ? string.Empty : $" ({detail})";
        return code switch
        {
            AppErrorCode.UnsupportedFormat => new(code,
                "Unsupported Image Format",
                $"This file format is not supported for decoding{suffix}.",
                "Convert the file to JPG, PNG, WEBP, BMP, TIFF, GIF, or ICO and try importing again."),
            AppErrorCode.CorruptedImage => new(code,
                "Corrupted or Unreadable Image",
                $"The image file could not be decoded and may be damaged{suffix}.",
                "Verify the file opens in another image viewer or restore it from a backup."),
            AppErrorCode.InvalidLogo => new(code,
                "Invalid Logo File",
                $"The selected logo file is missing, empty, or unreadable{suffix}.",
                "Choose a valid PNG, transparent PNG, JPG, WEBP, or safe SVG logo file."),
            AppErrorCode.MissingFont => new(code,
                "Font Not Available",
                $"The requested font could not be found on this computer{suffix}.",
                "Install the font or select an installed fallback font from the Font dropdown."),
            AppErrorCode.InvalidOutputDirectory => new(code,
                "Invalid Output Folder",
                $"The selected output directory cannot be created or accessed{suffix}.",
                "Pick an existing local folder such as Pictures\\Photo Watermark Pro."),
            AppErrorCode.AccessDenied => new(code,
                "Access Denied",
                $"Permission was denied while accessing the file or folder{suffix}.",
                "Choose a folder where your Windows user account has read/write permission or close apps locking the file."),
            AppErrorCode.InsufficientStorage => new(code,
                "Insufficient Disk Space",
                $"There is not enough free storage space to save the exported image{suffix}.",
                "Free up disk space or choose an output folder on another drive."),
            AppErrorCode.ImageTooLarge => new(code,
                "Image Exceeds Safety Limit",
                $"This image is unusually large and may exhaust memory on low-RAM PCs{suffix}.",
                "Enable Resize before export, close other applications, or increase the megapixel limit in Settings."),
            AppErrorCode.EncodingFailure => new(code,
                "Image Encoding Failed",
                $"The output image could not be encoded in the chosen format{suffix}.",
                "Try exporting to PNG or JPEG, or check that the output dimensions are valid."),
            AppErrorCode.BatchFailure => new(code,
                "Batch Processing Error",
                $"One or more images failed during batch processing{suffix}.",
                "Review the failed items, fix any missing paths or permissions, and click Retry Failed."),
            AppErrorCode.Cancelled => new(code,
                "Operation Cancelled",
                "Processing was cancelled by the user. Original source images were not modified.",
                "Restart processing whenever you are ready."),
            AppErrorCode.MissingSourceFile => new(code,
                "Missing Source File",
                $"The referenced source file no longer exists at its saved location{suffix}.",
                "Reconnect the file using Replace / Relink or remove it from the queue."),
            AppErrorCode.InvalidTemplate => new(code,
                "Invalid Template File",
                $"The template JSON could not be validated{suffix}.",
                "Verify the file is a valid Photo Watermark Pro template (.json) exported from this app."),
            AppErrorCode.InvalidProject => new(code,
                "Invalid Project File",
                $"The project file could not be loaded{suffix}.",
                "Check that the file is a valid .pwpproj file created by Photo Watermark Pro."),
            AppErrorCode.TransparencyWarning => new(code,
                "Transparency Notice",
                "JPEG and BMP (24-bit) do not support transparent backgrounds.",
                "Export as PNG, WEBP, or TIFF to preserve transparency, or confirm flattening onto a solid background color."),
            _ => new(AppErrorCode.Unknown,
                "Unexpected Error",
                $"An unexpected error occurred{suffix}.",
                "Check Settings → Diagnostics Log for details and contact support@nitaistudio.org if needed.")
        };
    }

    public static AppErrorInfo ClassifyException(Exception ex, string? context = null)
    {
        return ex switch
        {
            OperationCanceledException => Get(AppErrorCode.Cancelled, context),
            UnauthorizedAccessException => Get(AppErrorCode.AccessDenied, context ?? ex.Message),
            FileNotFoundException fnf => Get(AppErrorCode.MissingSourceFile, context ?? fnf.FileName),
            DirectoryNotFoundException => Get(AppErrorCode.InvalidOutputDirectory, context ?? ex.Message),
            IOException io when (io.HResult & 0xFFFF) == 0x27 || (io.HResult & 0xFFFF) == 0x70 || io.Message.Contains("No space", StringComparison.OrdinalIgnoreCase)
                => Get(AppErrorCode.InsufficientStorage, context ?? ex.Message),
            OutOfMemoryException => Get(AppErrorCode.ImageTooLarge, context ?? "Out of memory"),
            _ => Get(AppErrorCode.Unknown, context ?? ex.Message)
        };
    }
}
