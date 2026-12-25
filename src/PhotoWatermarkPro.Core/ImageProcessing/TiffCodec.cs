using BitMiracle.LibTiff.Classic;
using SkiaSharp;

namespace PhotoWatermarkPro.Core.ImageProcessing;

/// <summary>
/// Full TIFF decoder & encoder powered by BitMiracle.LibTiff.NET (New BSD License).
/// Preserves alpha channel and DPI resolution tags.
/// </summary>
public static class TiffCodec
{
    public static (int Width, int Height, bool HasAlpha, double DpiX, double DpiY) ProbeHeader(string filePath)
    {
        using var tiff = Tiff.Open(filePath, "r")
            ?? throw new InvalidDataException($"Unable to open TIFF file: {filePath}");

        int w = tiff.GetField(TiffTag.IMAGEWIDTH)?[0].ToInt() ?? 0;
        int h = tiff.GetField(TiffTag.IMAGELENGTH)?[0].ToInt() ?? 0;
        int spp = tiff.GetField(TiffTag.SAMPLESPERPIXEL)?[0].ToInt() ?? 3;
        double dpiX = tiff.GetField(TiffTag.XRESOLUTION)?[0].ToDouble() ?? 96;
        double dpiY = tiff.GetField(TiffTag.YRESOLUTION)?[0].ToDouble() ?? 96;
        int unit = tiff.GetField(TiffTag.RESOLUTIONUNIT)?[0].ToInt() ?? 2; // 2 = inch, 3 = cm
        if (unit == 3)
        {
            dpiX *= 2.54;
            dpiY *= 2.54;
        }
        return (w, h, spp >= 4, Math.Round(dpiX, 1), Math.Round(dpiY, 1));
    }

    public static SKBitmap Decode(string filePath)
    {
        using var tiff = Tiff.Open(filePath, "r")
            ?? throw new InvalidDataException($"Unable to decode TIFF file: {filePath}");

        int width = tiff.GetField(TiffTag.IMAGEWIDTH)[0].ToInt();
        int height = tiff.GetField(TiffTag.IMAGELENGTH)[0].ToInt();
        if (width <= 0 || height <= 0)
            throw new InvalidDataException("Invalid TIFF dimensions.");

        var raster = new int[width * height];
        if (!tiff.ReadRGBAImageOriented(width, height, raster, Orientation.TOPLEFT, false))
            throw new InvalidDataException("Failed to decode TIFF raster data.");

        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        var span = bitmap.GetPixelSpan();
        int offset = 0;
        for (int i = 0; i < raster.Length; i++)
        {
            int abgr = raster[i];
            span[offset++] = (byte)Tiff.GetR(abgr);
            span[offset++] = (byte)Tiff.GetG(abgr);
            span[offset++] = (byte)Tiff.GetB(abgr);
            span[offset++] = (byte)Tiff.GetA(abgr);
        }
        return bitmap;
    }

    public static byte[] Encode(SKBitmap bitmap, bool useCompression = true, double dpiX = 96, double dpiY = 96)
    {
        using var ms = new MemoryStream();
        using (var tiff = Tiff.ClientOpen("in-memory", "w", ms, new TiffStream()))
        {
            if (tiff is null)
                throw new InvalidOperationException("Failed to initialize TIFF encoder.");

            int width = bitmap.Width;
            int height = bitmap.Height;

            tiff.SetField(TiffTag.IMAGEWIDTH, width);
            tiff.SetField(TiffTag.IMAGELENGTH, height);
            tiff.SetField(TiffTag.SAMPLESPERPIXEL, 4);
            tiff.SetField(TiffTag.BITSPERSAMPLE, 8);
            tiff.SetField(TiffTag.ORIENTATION, Orientation.TOPLEFT);
            tiff.SetField(TiffTag.PLANARCONFIG, PlanarConfig.CONTIG);
            tiff.SetField(TiffTag.PHOTOMETRIC, Photometric.RGB);
            tiff.SetField(TiffTag.EXTRASAMPLES, 1, new[] { (short)ExtraSample.UNASSALPHA });
            tiff.SetField(TiffTag.COMPRESSION, useCompression ? Compression.DEFLATE : Compression.NONE);
            tiff.SetField(TiffTag.ROWSPERSTRIP, Math.Max(1, tiff.DefaultStripSize(0)));
            tiff.SetField(TiffTag.XRESOLUTION, dpiX > 0 ? dpiX : 96.0);
            tiff.SetField(TiffTag.YRESOLUTION, dpiY > 0 ? dpiY : 96.0);
            tiff.SetField(TiffTag.RESOLUTIONUNIT, ResUnit.INCH);
            tiff.SetField(TiffTag.SOFTWARE, "Photo Watermark Pro by NitaiStudio");

            using var rgba = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            if (!bitmap.CopyTo(rgba, SKColorType.Rgba8888))
            {
                using var canvas = new SKCanvas(rgba);
                canvas.Clear(SKColors.Transparent);
                using var img = SKImage.FromBitmap(bitmap);
                canvas.DrawImage(img, 0, 0);
            }

            var srcSpan = rgba.GetPixelSpan();
            int srcStride = rgba.RowBytes;
            var rowBuffer = new byte[width * 4];
            for (int y = 0; y < height; y++)
            {
                srcSpan.Slice(y * srcStride, width * 4).CopyTo(rowBuffer);
                if (!tiff.WriteScanline(rowBuffer, y, 0))
                    throw new IOException($"Failed writing TIFF scanline {y}.");
            }
            tiff.WriteDirectory();
        }
        return ms.ToArray();
    }
}
