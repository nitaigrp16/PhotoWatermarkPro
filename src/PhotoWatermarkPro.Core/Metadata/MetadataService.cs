using MetadataExtractor;
using MetadataExtractor.Formats.Exif;
using MetadataExtractor.Formats.Icc;
using PhotoWatermarkPro.Core.Models;
using SkiaSharp;

namespace PhotoWatermarkPro.Core.Metadata;

public interface IMetadataService
{
    ImageInfo InspectImage(string filePath);
    RawMetadataBundle ExtractRawMetadata(string filePath);
    string GetMetadataWarning(ExportImageFormat format, MetadataPolicy policy);
}

public sealed class MetadataService : IMetadataService
{
    public ImageInfo InspectImage(string filePath)
    {
        var fi = new FileInfo(filePath);
        if (!fi.Exists)
            throw new FileNotFoundException("Image file was not found.", filePath);

        var info = new ImageInfo
        {
            FilePath = filePath,
            FileSizeBytes = fi.Length,
            Format = DetectFormat(filePath)
        };

        try
        {
            var directories = ImageMetadataReader.ReadMetadata(filePath);
            foreach (var dir in directories)
            {
                if (dir is ExifIfd0Directory ifd0)
                {
                    info.HasExifData = true;
                    if (ifd0.TryGetInt32(ExifDirectoryBase.TagOrientation, out int orient) && orient is >= 1 and <= 8)
                        info.ExifOrientation = orient;
                    info.CameraMake = ifd0.GetString(ExifDirectoryBase.TagMake) ?? info.CameraMake;
                    info.CameraModel = ifd0.GetString(ExifDirectoryBase.TagModel) ?? info.CameraModel;
                    if (ifd0.TryGetRational(ExifDirectoryBase.TagXResolution, out var xr) && xr.Denominator != 0)
                        info.DpiX = Math.Round(xr.ToDouble(), 1);
                    if (ifd0.TryGetRational(ExifDirectoryBase.TagYResolution, out var yr) && yr.Denominator != 0)
                        info.DpiY = Math.Round(yr.ToDouble(), 1);
                }
                else if (dir is ExifSubIfdDirectory sub)
                {
                    info.HasExifData = true;
                    info.DateTaken = sub.GetString(ExifDirectoryBase.TagDateTimeOriginal) ?? info.DateTaken;
                    var exp = sub.GetDescription(ExifDirectoryBase.TagExposureTime);
                    var fnum = sub.GetDescription(ExifDirectoryBase.TagFNumber);
                    var iso = sub.GetDescription(ExifDirectoryBase.TagIsoEquivalent);
                    var parts = new[] { fnum, exp, iso is null ? null : $"ISO {iso}" }.Where(p => !string.IsNullOrWhiteSpace(p));
                    info.ExposureInfo = string.Join("  •  ", parts);
                }
                else if (dir is GpsDirectory gps)
                {
                    if (gps.Tags.Count > 0 && gps.GetGeoLocation() is not null)
                        info.HasGpsData = true;
                }
                else if (dir is IccDirectory)
                {
                    info.HasIccProfile = true;
                }

                foreach (var tag in dir.Tags.Take(60))
                {
                    var desc = tag.Description ?? string.Empty;
                    if (desc.Length > 200) desc = desc[..200] + "…";
                    info.Entries.Add(new ImageMetadataEntry
                    {
                        Group = dir.Name,
                        Tag = tag.Name,
                        Value = desc
                    });
                }
            }
        }
        catch
        {
            // Some minimal BMP/ICO/SVG images do not contain metadata directories recognized by MetadataExtractor.
        }

        // Fill exact dimensions, alpha, color info from codec header
        if (info.Format == SupportedImageFormat.Tiff)
        {
            try
            {
                var (w, h, hasAlpha, dpiX, dpiY) = ImageProcessing.TiffCodec.ProbeHeader(filePath);
                info.RawWidth = w;
                info.RawHeight = h;
                info.HasAlpha = hasAlpha;
                if (dpiX > 0) info.DpiX = dpiX;
                if (dpiY > 0) info.DpiY = dpiY;
                ApplyOrientationDimensions(info);
            }
            catch { }
        }
        else if (info.Format == SupportedImageFormat.Svg)
        {
            info.HasAlpha = true;
            info.ColorSpace = "Vector (sRGB)";
        }
        else
        {
            try
            {
                using var stream = File.OpenRead(filePath);
                using var codec = SKCodec.Create(stream);
                if (codec is not null)
                {
                    info.RawWidth = codec.Info.Width;
                    info.RawHeight = codec.Info.Height;
                    info.HasAlpha = codec.Info.AlphaType is SKAlphaType.Unpremul or SKAlphaType.Premul;
                    info.BitsPerPixel = codec.Info.BytesPerPixel * 8;
                    info.ColorSpace = codec.Info.ColorSpace?.IsSrgb == true ? "sRGB" : (codec.Info.ColorSpace is null ? "sRGB" : "Wide Gamut / Custom");
                    info.FrameCount = Math.Max(1, codec.FrameCount);
                    if (info.ExifOrientation == 1 && (int)codec.EncodedOrigin is >= 1 and <= 8)
                        info.ExifOrientation = (int)codec.EncodedOrigin;
                    ApplyOrientationDimensions(info);
                }
            }
            catch { }
        }

        return info;
    }

    public RawMetadataBundle ExtractRawMetadata(string filePath) =>
        BinaryMetadataProcessor.ExtractFromFile(filePath);

    public string GetMetadataWarning(ExportImageFormat format, MetadataPolicy policy)
    {
        if (policy == MetadataPolicy.RemoveAll)
            return "All EXIF, XMP, and GPS metadata will be removed.";

        return format switch
        {
            ExportImageFormat.Bmp => "BMP does not support embedded EXIF, XMP, or ICC metadata. Metadata cannot be preserved in BMP exports.",
            ExportImageFormat.Tiff => "TIFF exports preserve DPI resolution tags; camera-specific EXIF/XMP blocks are not copied.",
            ExportImageFormat.Jpeg or ExportImageFormat.Png or ExportImageFormat.WebP =>
                policy == MetadataPolicy.RemoveGpsOnly
                    ? "EXIF/ICC/XMP metadata will be preserved while GPS location tags are scrubbed."
                    : "EXIF/ICC/XMP metadata will be preserved; orientation is normalized to 1 after baking pixels.",
            _ => "Metadata preservation depends on the original file's format."
        };
    }

    public static SupportedImageFormat DetectFormat(string filePath)
    {
        var ext = Path.GetExtension(filePath).ToLowerInvariant();
        if (ext == ".svg") return SupportedImageFormat.Svg;

        try
        {
            Span<byte> header = stackalloc byte[16];
            using var fs = File.OpenRead(filePath);
            int read = fs.Read(header);
            if (read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
                return SupportedImageFormat.Jpeg;
            if (read >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
                return SupportedImageFormat.Png;
            if (read >= 12 && header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F' &&
                header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P')
                return SupportedImageFormat.WebP;
            if (read >= 2 && header[0] == 'B' && header[1] == 'M')
                return SupportedImageFormat.Bmp;
            if (read >= 4 && ((header[0] == 'I' && header[1] == 'I' && header[2] == 42 && header[3] == 0) ||
                              (header[0] == 'M' && header[1] == 'M' && header[2] == 0 && header[3] == 42)))
                return SupportedImageFormat.Tiff;
            if (read >= 6 && header[0] == 'G' && header[1] == 'I' && header[2] == 'F')
                return SupportedImageFormat.Gif;
            if (read >= 4 && header[0] == 0 && header[1] == 0 && header[2] == 1 && header[3] == 0)
                return SupportedImageFormat.Ico;
        }
        catch { }

        return ext switch
        {
            ".jpg" or ".jpeg" or ".jpe" => SupportedImageFormat.Jpeg,
            ".png" => SupportedImageFormat.Png,
            ".webp" => SupportedImageFormat.WebP,
            ".bmp" => SupportedImageFormat.Bmp,
            ".tif" or ".tiff" => SupportedImageFormat.Tiff,
            ".gif" => SupportedImageFormat.Gif,
            ".ico" => SupportedImageFormat.Ico,
            ".svg" => SupportedImageFormat.Svg,
            _ => SupportedImageFormat.Unknown
        };
    }

    private static void ApplyOrientationDimensions(ImageInfo info)
    {
        bool swap = info.ExifOrientation is 5 or 6 or 7 or 8;
        info.Width = swap ? info.RawHeight : info.RawWidth;
        info.Height = swap ? info.RawWidth : info.RawHeight;
    }
}
