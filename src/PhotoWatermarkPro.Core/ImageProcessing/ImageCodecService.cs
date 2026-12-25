using PhotoWatermarkPro.Core.Metadata;
using PhotoWatermarkPro.Core.Models;
using SkiaSharp;
using Svg.Skia;

namespace PhotoWatermarkPro.Core.ImageProcessing;

public interface IImageCodecService
{
    SKBitmap LoadImageNormalized(string filePath, int maxDimension = 0);
    SKBitmap LoadLogoBitmap(string logoPath, int targetMaxDimension = 2048);
    SKBitmap ApplyAdjustments(SKBitmap source, ImageAdjustments? adjustments);
    bool HasNonOpaqueAlpha(SKBitmap bitmap);
    byte[] Encode(
        SKBitmap bitmap,
        ExportImageFormat targetFormat,
        SupportedImageFormat sourceFormat,
        ExportSettings settings,
        RawMetadataBundle? metadata = null);
    ExportImageFormat ResolveOutputFormat(ExportImageFormat requested, SupportedImageFormat sourceFormat);
    string GetFileExtension(ExportImageFormat format);
}

public sealed class ImageCodecService : IImageCodecService
{
    private static readonly SKSamplingOptions HighQualitySampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    public SKBitmap LoadImageNormalized(string filePath, int maxDimension = 0)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException("Image file was not found.", filePath);

        var format = MetadataService.DetectFormat(filePath);
        if (format == SupportedImageFormat.Unknown)
            throw new NotSupportedException($"Unsupported image format: {Path.GetExtension(filePath)}");

        SKBitmap raw;
        if (format == SupportedImageFormat.Tiff)
        {
            raw = TiffCodec.Decode(filePath);
        }
        else if (format == SupportedImageFormat.Svg)
        {
            raw = RenderSvgToBitmap(filePath, maxDimension > 0 ? maxDimension : 1600);
        }
        else
        {
            using var stream = File.OpenRead(filePath);
            using var codec = SKCodec.Create(stream)
                ?? throw new InvalidDataException($"Corrupted or unsupported image data: {Path.GetFileName(filePath)}");

            var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
            var decoded = new SKBitmap(info);
            var result = codec.GetPixels(info, decoded.GetPixels());
            if (result != SKCodecResult.Success && result != SKCodecResult.IncompleteInput)
            {
                decoded.Dispose();
                throw new InvalidDataException($"Failed to decode image ({result}): {Path.GetFileName(filePath)}");
            }

            raw = ApplyExifOrientation(decoded, codec.EncodedOrigin);
            if (!ReferenceEquals(raw, decoded))
                decoded.Dispose();
        }

        if (maxDimension > 0 && (raw.Width > maxDimension || raw.Height > maxDimension))
        {
            var scaled = DownscaleToFit(raw, maxDimension);
            raw.Dispose();
            return scaled;
        }

        return raw;
    }

    public SKBitmap LoadLogoBitmap(string logoPath, int targetMaxDimension = 2048)
    {
        if (string.IsNullOrWhiteSpace(logoPath) || !File.Exists(logoPath))
            throw new FileNotFoundException("Logo file was not found.", logoPath);

        var format = MetadataService.DetectFormat(logoPath);
        if (format == SupportedImageFormat.Svg)
            return RenderSvgToBitmap(logoPath, targetMaxDimension);

        return LoadImageNormalized(logoPath, targetMaxDimension);
    }

    public SKBitmap ApplyAdjustments(SKBitmap source, ImageAdjustments? adjustments)
    {
        if (adjustments is null || !adjustments.HasAnyAdjustment)
            return source.Copy();

        SKBitmap working = source.Copy();

        // 1. Crop (normalized 0..1)
        if (adjustments.EnableCrop)
        {
            int cx = (int)Math.Clamp(Math.Round(adjustments.CropLeft * working.Width), 0, working.Width - 1);
            int cy = (int)Math.Clamp(Math.Round(adjustments.CropTop * working.Height), 0, working.Height - 1);
            int cw = (int)Math.Clamp(Math.Round(adjustments.CropWidth * working.Width), 1, working.Width - cx);
            int ch = (int)Math.Clamp(Math.Round(adjustments.CropHeight * working.Height), 1, working.Height - cy);

            var cropped = new SKBitmap(new SKImageInfo(cw, ch, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            using (var canvas = new SKCanvas(cropped))
            {
                canvas.Clear(SKColors.Transparent);
                using var img = SKImage.FromBitmap(working);
                canvas.DrawImage(img, new SKRect(cx, cy, cx + cw, cy + ch), new SKRect(0, 0, cw, ch), HighQualitySampling);
            }
            working.Dispose();
            working = cropped;
        }

        // 2. Rotate 90/180/270 and Flip H/V
        int rot = ((adjustments.RotateDegrees % 360) + 360) % 360;
        if (rot != 0 || adjustments.FlipHorizontal || adjustments.FlipVertical)
        {
            bool swap = rot is 90 or 270;
            int nw = swap ? working.Height : working.Width;
            int nh = swap ? working.Width : working.Height;
            var transformed = new SKBitmap(new SKImageInfo(nw, nh, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            using (var canvas = new SKCanvas(transformed))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.Translate(nw / 2f, nh / 2f);
                canvas.Scale(adjustments.FlipHorizontal ? -1f : 1f, adjustments.FlipVertical ? -1f : 1f);
                canvas.RotateDegrees(rot);
                canvas.Translate(-working.Width / 2f, -working.Height / 2f);
                using var img = SKImage.FromBitmap(working);
                canvas.DrawImage(img, 0, 0);
            }
            working.Dispose();
            working = transformed;
        }

        // 3. Resize
        if (adjustments.ResizeMode != ResizeMode.None)
        {
            var (rw, rh) = ComputeTargetSize(working.Width, working.Height, adjustments);
            if (rw > 0 && rh > 0 && (rw != working.Width || rh != working.Height))
            {
                var resized = new SKBitmap(new SKImageInfo(rw, rh, SKColorType.Rgba8888, SKAlphaType.Unpremul));
                using (var img = SKImage.FromBitmap(working))
                using (var canvas = new SKCanvas(resized))
                {
                    canvas.Clear(SKColors.Transparent);
                    canvas.DrawImage(img, new SKRect(0, 0, rw, rh), HighQualitySampling);
                }
                working.Dispose();
                working = resized;
            }
        }

        // 4. Brightness / Contrast / Saturation color matrix
        if (Math.Abs(adjustments.Brightness) > 0.01 ||
            Math.Abs(adjustments.Contrast) > 0.01 ||
            Math.Abs(adjustments.Saturation) > 0.01)
        {
            var adjusted = new SKBitmap(new SKImageInfo(working.Width, working.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            using var filter = CreateColorAdjustmentFilter(adjustments.Brightness, adjustments.Contrast, adjustments.Saturation);
            using var paint = new SKPaint { ColorFilter = filter };
            using var canvas = new SKCanvas(adjusted);
            canvas.Clear(SKColors.Transparent);
            using var img = SKImage.FromBitmap(working);
            canvas.DrawImage(img, 0, 0, HighQualitySampling, paint);
            working.Dispose();
            working = adjusted;
        }

        return working;
    }

    public bool HasNonOpaqueAlpha(SKBitmap bitmap)
    {
        if (bitmap.AlphaType == SKAlphaType.Opaque) return false;
        var span = bitmap.GetPixelSpan();
        int bpp = bitmap.BytesPerPixel;
        if (bpp < 4) return false;

        // Fast scan checking alpha byte
        if (bitmap.ColorType is SKColorType.Rgba8888 or SKColorType.Bgra8888)
        {
            int stride = bitmap.RowBytes;
            for (int y = 0; y < bitmap.Height; y++)
            {
                int row = y * stride;
                for (int x = 0; x < bitmap.Width; x++)
                {
                    if (span[row + x * 4 + 3] < 254)
                        return true;
                }
            }
            return false;
        }

        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).Alpha < 254)
                    return true;
            }
        }
        return false;
    }

    public byte[] Encode(
        SKBitmap bitmap,
        ExportImageFormat targetFormat,
        SupportedImageFormat sourceFormat,
        ExportSettings settings,
        RawMetadataBundle? metadata = null)
    {
        var resolved = ResolveOutputFormat(targetFormat, sourceFormat);

        // Optional export max dimension clamp
        SKBitmap working = bitmap;
        bool disposeWorking = false;
        if (settings.MaxExportWidth > 0 || settings.MaxExportHeight > 0)
        {
            int maxW = settings.MaxExportWidth > 0 ? settings.MaxExportWidth : int.MaxValue;
            int maxH = settings.MaxExportHeight > 0 ? settings.MaxExportHeight : int.MaxValue;
            if (working.Width > maxW || working.Height > maxH)
            {
                double scale = Math.Min((double)maxW / working.Width, (double)maxH / working.Height);
                int nw = Math.Max(1, (int)Math.Round(working.Width * scale));
                int nh = Math.Max(1, (int)Math.Round(working.Height * scale));
                working = new SKBitmap(new SKImageInfo(nw, nh, SKColorType.Rgba8888, SKAlphaType.Unpremul));
                using var srcImg = SKImage.FromBitmap(bitmap);
                using var canvas = new SKCanvas(working);
                canvas.Clear(SKColors.Transparent);
                canvas.DrawImage(srcImg, new SKRect(0, 0, nw, nh), HighQualitySampling);
                disposeWorking = true;
            }
        }

        try
        {
            bool hasAlpha = HasNonOpaqueAlpha(working);
            if (resolved == ExportImageFormat.Jpeg && hasAlpha)
            {
                if (!settings.AllowTransparencyFlatten)
                {
                    throw new InvalidOperationException(
                        "Cannot encode transparent image to JPEG without user confirmation to flatten the alpha channel.");
                }
                var flattened = FlattenBackground(working, ParseHexColor(settings.FlattenBackgroundHex, SKColors.White));
                if (disposeWorking) working.Dispose();
                working = flattened;
                disposeWorking = true;
            }

            double dpiX = metadata?.DpiX > 0 ? metadata.DpiX : 96;
            double dpiY = metadata?.DpiY > 0 ? metadata.DpiY : 96;

            byte[] encoded;
            SupportedImageFormat encodedFormat;

            switch (resolved)
            {
                case ExportImageFormat.Jpeg:
                    using (var img = SKImage.FromBitmap(working))
                    using (var data = img.Encode(SKEncodedImageFormat.Jpeg, Math.Clamp(settings.JpegQuality, 1, 100)))
                        encoded = data?.ToArray() ?? throw new InvalidOperationException("JPEG encoding returned empty output.");
                    encodedFormat = SupportedImageFormat.Jpeg;
                    break;

                case ExportImageFormat.Png:
                    int pngQuality = Math.Clamp(100 - settings.PngCompressionLevel * 10, 0, 100);
                    using (var img = SKImage.FromBitmap(working))
                    using (var data = img.Encode(SKEncodedImageFormat.Png, pngQuality))
                        encoded = data?.ToArray() ?? throw new InvalidOperationException("PNG encoding returned empty output.");
                    encodedFormat = SupportedImageFormat.Png;
                    break;

                case ExportImageFormat.WebP:
                    int q = settings.WebPLossless ? 100 : Math.Clamp(settings.WebPQuality, 1, 100);
                    using (var img = SKImage.FromBitmap(working))
                    using (var data = img.Encode(SKEncodedImageFormat.Webp, q))
                        encoded = data?.ToArray() ?? throw new InvalidOperationException("WebP encoding returned empty output.");
                    encodedFormat = SupportedImageFormat.WebP;
                    break;

                case ExportImageFormat.Bmp:
                    bool includeBmpAlpha = hasAlpha && !settings.AllowTransparencyFlatten;
                    encoded = BmpEncoder.Encode(working, includeBmpAlpha, dpiX, dpiY);
                    encodedFormat = SupportedImageFormat.Bmp;
                    break;

                case ExportImageFormat.Tiff:
                    encoded = TiffCodec.Encode(working, settings.TiffUseCompression, dpiX, dpiY);
                    encodedFormat = SupportedImageFormat.Tiff;
                    break;

                default:
                    throw new NotSupportedException($"Unsupported export format: {resolved}");
            }

            if (encodedFormat is SupportedImageFormat.Jpeg or SupportedImageFormat.Png or SupportedImageFormat.WebP)
            {
                encoded = BinaryMetadataProcessor.ApplyToEncodedBytes(
                    encoded,
                    encodedFormat,
                    metadata,
                    settings.MetadataPolicy,
                    settings.PreserveColorProfile,
                    resetOrientationToNormal: true);
            }

            return encoded;
        }
        finally
        {
            if (disposeWorking) working.Dispose();
        }
    }

    public ExportImageFormat ResolveOutputFormat(ExportImageFormat requested, SupportedImageFormat sourceFormat)
    {
        if (requested != ExportImageFormat.Original) return requested;
        return sourceFormat switch
        {
            SupportedImageFormat.Jpeg => ExportImageFormat.Jpeg,
            SupportedImageFormat.Png => ExportImageFormat.Png,
            SupportedImageFormat.WebP => ExportImageFormat.WebP,
            SupportedImageFormat.Bmp => ExportImageFormat.Bmp,
            SupportedImageFormat.Tiff => ExportImageFormat.Tiff,
            _ => ExportImageFormat.Png
        };
    }

    public string GetFileExtension(ExportImageFormat format) => format switch
    {
        ExportImageFormat.Jpeg => ".jpg",
        ExportImageFormat.Png => ".png",
        ExportImageFormat.WebP => ".webp",
        ExportImageFormat.Bmp => ".bmp",
        ExportImageFormat.Tiff => ".tiff",
        _ => ".png"
    };

    public static SKColor ParseHexColor(string? hex, SKColor fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        return SKColor.TryParse(hex.Trim(), out var parsed) ? parsed : fallback;
    }

    public static SKBitmap FlattenBackground(SKBitmap source, SKColor background)
    {
        var result = new SKBitmap(new SKImageInfo(source.Width, source.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var canvas = new SKCanvas(result);
        canvas.Clear(background);
        using var img = SKImage.FromBitmap(source);
        canvas.DrawImage(img, 0, 0);
        return result;
    }

    private static SKBitmap RenderSvgToBitmap(string svgPath, int maxDimension)
    {
        var svg = new SKSvg();
        svg.Load(svgPath);
        if (svg.Picture is null)
            throw new InvalidDataException($"Unable to render SVG logo safely: {Path.GetFileName(svgPath)}");

        var bounds = svg.Picture.CullRect;
        float w = bounds.Width > 0 ? bounds.Width : 512;
        float h = bounds.Height > 0 ? bounds.Height : 512;
        float scale = maxDimension / Math.Max(w, h);
        int outW = Math.Max(1, (int)Math.Round(w * scale));
        int outH = Math.Max(1, (int)Math.Round(h * scale));

        var bitmap = new SKBitmap(new SKImageInfo(outW, outH, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(scale);
        canvas.DrawPicture(svg.Picture);
        return bitmap;
    }

    private static SKBitmap ApplyExifOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
            return source;

        bool swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        int nw = swap ? source.Height : source.Width;
        int nh = swap ? source.Width : source.Height;

        var dest = new SKBitmap(new SKImageInfo(nw, nh, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        using var canvas = new SKCanvas(dest);
        canvas.Clear(SKColors.Transparent);

        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Translate(nw, 0);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.Translate(nw, nh);
                canvas.RotateDegrees(180);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Translate(0, nh);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.Translate(nw, 0);
                canvas.RotateDegrees(90);
                canvas.Translate(0, nw);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.Translate(nw, 0);
                canvas.RotateDegrees(90);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.Translate(0, nh);
                canvas.RotateDegrees(-90);
                canvas.Translate(nh, 0);
                canvas.Scale(-1, 1);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, nh);
                canvas.RotateDegrees(-90);
                break;
        }

        using var img = SKImage.FromBitmap(source);
        canvas.DrawImage(img, 0, 0);
        return dest;
    }

    private static SKBitmap DownscaleToFit(SKBitmap source, int maxDimension)
    {
        double scale = (double)maxDimension / Math.Max(source.Width, source.Height);
        int nw = Math.Max(1, (int)Math.Round(source.Width * scale));
        int nh = Math.Max(1, (int)Math.Round(source.Height * scale));
        var dest = new SKBitmap(new SKImageInfo(nw, nh, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        using var img = SKImage.FromBitmap(source);
        using var canvas = new SKCanvas(dest);
        canvas.Clear(SKColors.Transparent);
        canvas.DrawImage(img, new SKRect(0, 0, nw, nh), HighQualitySampling);
        return dest;
    }

    private static (int Width, int Height) ComputeTargetSize(int srcW, int srcH, ImageAdjustments adj)
    {
        double aspect = (double)srcW / Math.Max(1, srcH);
        return adj.ResizeMode switch
        {
            ResizeMode.ByPercentage => (
                Math.Max(1, (int)Math.Round(srcW * Math.Clamp(adj.ResizePercent, 1, 500) / 100.0)),
                Math.Max(1, (int)Math.Round(srcH * Math.Clamp(adj.ResizePercent, 1, 500) / 100.0))),
            ResizeMode.ByWidth => (
                Math.Max(1, adj.TargetWidth),
                adj.MaintainAspectRatio ? Math.Max(1, (int)Math.Round(adj.TargetWidth / aspect)) : srcH),
            ResizeMode.ByHeight => (
                adj.MaintainAspectRatio ? Math.Max(1, (int)Math.Round(adj.TargetHeight * aspect)) : srcW,
                Math.Max(1, adj.TargetHeight)),
            ResizeMode.FitWithinBox => FitBox(srcW, srcH, Math.Max(1, adj.TargetWidth), Math.Max(1, adj.TargetHeight)),
            ResizeMode.ExactDimensions => (Math.Max(1, adj.TargetWidth), Math.Max(1, adj.TargetHeight)),
            _ => (srcW, srcH)
        };
    }

    private static (int, int) FitBox(int srcW, int srcH, int boxW, int boxH)
    {
        double s = Math.Min((double)boxW / srcW, (double)boxH / srcH);
        return (Math.Max(1, (int)Math.Round(srcW * s)), Math.Max(1, (int)Math.Round(srcH * s)));
    }

    private static SKColorFilter CreateColorAdjustmentFilter(double brightness, double contrast, double saturation)
    {
        // Normalize -100..100
        float b = (float)(brightness / 100.0); // additive -1..1
        float c = (float)Math.Pow(1.0 + Math.Clamp(contrast, -95, 100) / 100.0, 1.3);
        float s = (float)(1.0 + Math.Clamp(saturation, -100, 100) / 100.0);

        float t = 0.5f * (1f - c) + b;

        const float lumR = 0.2126f;
        const float lumG = 0.7152f;
        const float lumB = 0.0722f;

        float sr = (1f - s) * lumR;
        float sg = (1f - s) * lumG;
        float sb = (1f - s) * lumB;

        float[] matrix =
        [
            c * (sr + s), c * sg,       c * sb,       0, t,
            c * sr,       c * (sg + s), c * sb,       0, t,
            c * sr,       c * sg,       c * (sb + s), 0, t,
            0,            0,            0,            1, 0
        ];

        return SKColorFilter.CreateColorMatrix(matrix);
    }
}
