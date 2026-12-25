using System.Buffers.Binary;
using SkiaSharp;

namespace PhotoWatermarkPro.Core.ImageProcessing;

/// <summary>
/// Pure C# BMP encoder producing standard 24-bit BGR or 32-bit BGRA BITMAPV4HEADER BMP files with DPI.
/// No external GPL dependencies.
/// </summary>
public static class BmpEncoder
{
    public static byte[] Encode(SKBitmap bitmap, bool includeAlpha = false, double dpiX = 96, double dpiY = 96)
    {
        int width = bitmap.Width;
        int height = bitmap.Height;
        int bytesPerPixel = includeAlpha ? 4 : 3;
        int rawRowSize = width * bytesPerPixel;
        int stride = (rawRowSize + 3) & ~3;
        int pixelDataSize = stride * height;

        int headerSize = includeAlpha ? 108 : 40; // BITMAPV4HEADER for alpha mask support, else BITMAPINFOHEADER
        int pixelOffset = 14 + headerSize;
        int fileSize = pixelOffset + pixelDataSize;

        var buffer = new byte[fileSize];
        // BITMAPFILEHEADER
        buffer[0] = (byte)'B';
        buffer[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(2, 4), fileSize);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(10, 4), pixelOffset);

        // DIB Header
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(14, 4), headerSize);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(18, 4), width);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(22, 4), height); // positive = bottom-up
        BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(26, 2), 1); // planes
        BinaryPrimitives.WriteInt16LittleEndian(buffer.AsSpan(28, 2), (short)(bytesPerPixel * 8));
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(30, 4), includeAlpha ? 3 : 0); // BI_BITFIELDS or BI_RGB
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(34, 4), pixelDataSize);
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(38, 4), Math.Max(1, (int)Math.Round(dpiX * 39.3701)));
        BinaryPrimitives.WriteInt32LittleEndian(buffer.AsSpan(42, 4), Math.Max(1, (int)Math.Round(dpiY * 39.3701)));

        if (includeAlpha)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(54, 4), 0x00FF0000u); // Red mask
            BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(58, 4), 0x0000FF00u); // Green mask
            BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(62, 4), 0x000000FFu); // Blue mask
            BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(66, 4), 0xFF000000u); // Alpha mask
            // LCS_sRGB color space ('sRGB')
            buffer[70] = (byte)'B';
            buffer[71] = (byte)'G';
            buffer[72] = (byte)'R';
            buffer[73] = (byte)'s';
        }

        // Convert to known RGBA8888 unpremultiplied for deterministic output
        using var rgba = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        if (!bitmap.CopyTo(rgba, SKColorType.Rgba8888))
        {
            using var canvas = new SKCanvas(rgba);
            canvas.Clear(SKColors.Transparent);
            using var img = SKImage.FromBitmap(bitmap);
            canvas.DrawImage(img, 0, 0);
        }

        var pixels = rgba.GetPixelSpan();
        int srcStride = rgba.RowBytes;

        for (int y = 0; y < height; y++)
        {
            int dstY = height - 1 - y;
            int srcRow = y * srcStride;
            int dstRow = pixelOffset + dstY * stride;
            for (int x = 0; x < width; x++)
            {
                byte r = pixels[srcRow + x * 4 + 0];
                byte g = pixels[srcRow + x * 4 + 1];
                byte b = pixels[srcRow + x * 4 + 2];
                byte a = pixels[srcRow + x * 4 + 3];

                if (includeAlpha)
                {
                    buffer[dstRow + x * 4 + 0] = b;
                    buffer[dstRow + x * 4 + 1] = g;
                    buffer[dstRow + x * 4 + 2] = r;
                    buffer[dstRow + x * 4 + 3] = a;
                }
                else
                {
                    buffer[dstRow + x * 3 + 0] = b;
                    buffer[dstRow + x * 3 + 1] = g;
                    buffer[dstRow + x * 3 + 2] = r;
                }
            }
        }

        return buffer;
    }
}
