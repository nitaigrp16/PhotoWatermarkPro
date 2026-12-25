using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;

namespace PhotoWatermarkPro.Services;

public static class SkiaToWpfConverter
{
    /// <summary>
    /// Converts an SKBitmap into a frozen WPF BitmapSource preserving alpha transparency cleanly.
    /// </summary>
    public static BitmapSource ToBitmapSource(SKBitmap source)
    {
        int w = source.Width;
        int h = source.Height;

        using var bgra = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bgra))
        {
            canvas.Clear(SKColors.Transparent);
            using var img = SKImage.FromBitmap(source);
            canvas.DrawImage(img, 0, 0, new SKSamplingOptions(SKFilterMode.Linear));
        }

        var wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Pbgra32, null);
        wb.WritePixels(new Int32Rect(0, 0, w, h), bgra.GetPixels(), bgra.RowBytes * h, bgra.RowBytes);
        wb.Freeze();
        return wb;
    }

    /// <summary>
    /// Generates a crisp scenic sample studio canvas so the interactive editor and preview
    /// remain live before a user imports their own photograph.
    /// </summary>
    public static SKBitmap CreateSampleCanvas(int width = 1280, int height = 800)
    {
        var bmp = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        using var canvas = new SKCanvas(bmp);

        // Sky gradient
        using (var skyPaint = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0),
                new SKPoint(0, height * 0.68f),
                [new SKColor(18, 86, 198), new SKColor(66, 165, 245), new SKColor(227, 242, 253)],
                SKShaderTileMode.Clamp)
        })
        {
            canvas.DrawRect(0, 0, width, height, skyPaint);
        }

        // Distant mountain range
        var mtnBuilder = new SKPathBuilder();
        mtnBuilder.MoveTo(0, height * 0.62f);
        mtnBuilder.LineTo(width * 0.16f, height * 0.38f);
        mtnBuilder.LineTo(width * 0.34f, height * 0.54f);
        mtnBuilder.LineTo(width * 0.52f, height * 0.27f);
        mtnBuilder.LineTo(width * 0.72f, height * 0.49f);
        mtnBuilder.LineTo(width * 0.87f, height * 0.34f);
        mtnBuilder.LineTo(width, height * 0.56f);
        mtnBuilder.LineTo(width, height * 0.7f);
        mtnBuilder.LineTo(0, height * 0.7f);
        mtnBuilder.Close();
        using (var mtn1 = mtnBuilder.Detach())
        {
            using var p = new SKPaint { Color = new SKColor(34, 71, 130), IsAntialias = true };
            canvas.DrawPath(mtn1, p);
        }

        // Snow caps
        var snowBuilder = new SKPathBuilder();
        snowBuilder.MoveTo(width * 0.52f, height * 0.27f);
        snowBuilder.LineTo(width * 0.46f, height * 0.37f);
        snowBuilder.LineTo(width * 0.50f, height * 0.35f);
        snowBuilder.LineTo(width * 0.53f, height * 0.39f);
        snowBuilder.LineTo(width * 0.58f, height * 0.35f);
        snowBuilder.Close();
        using (var snow = snowBuilder.Detach())
        {
            using var p = new SKPaint { Color = new SKColor(240, 248, 255, 225), IsAntialias = true };
            canvas.DrawPath(snow, p);
        }

        // Foreground pines/hills
        var hillBuilder = new SKPathBuilder();
        hillBuilder.MoveTo(0, height * 0.64f);
        hillBuilder.QuadTo(width * 0.25f, height * 0.54f, width * 0.5f, height * 0.66f);
        hillBuilder.QuadTo(width * 0.78f, height * 0.74f, width, height * 0.60f);
        hillBuilder.LineTo(width, height * 0.74f);
        hillBuilder.LineTo(0, height * 0.74f);
        hillBuilder.Close();
        using (var hill = hillBuilder.Detach())
        {
            using var p = new SKPaint { Color = new SKColor(20, 83, 62), IsAntialias = true };
            canvas.DrawPath(hill, p);
        }

        // Alpine lake reflection
        using (var lakePaint = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, height * 0.65f),
                new SKPoint(0, height),
                [new SKColor(18, 99, 152), new SKColor(9, 44, 88), new SKColor(5, 23, 52)],
                SKShaderTileMode.Clamp)
        })
        {
            canvas.DrawRect(0, height * 0.66f, width, height * 0.34f, lakePaint);
        }

        // Subtle watermarked sample badge top-left so user knows it's a preview sample
        using var font = new SKFont(SKTypeface.Default, 18) { Edging = SKFontEdging.Antialias };
        using var labelBg = new SKPaint { Color = new SKColor(11, 25, 46, 155), IsAntialias = true };
        canvas.DrawRoundRect(new SKRect(24, 24, 340, 62), 8, 8, labelBg);
        using var txt = new SKPaint { Color = new SKColor(255, 200, 21), IsAntialias = true };
        canvas.DrawText("SAMPLE PREVIEW — IMPORT AN IMAGE", 40, 49, SKTextAlign.Left, font, txt);

        return bmp;
    }
}
