using PhotoWatermarkPro.Core.Models;
using SkiaSharp;

namespace PhotoWatermarkPro.Tests;

public class LogoWatermarkTests
{
    [Fact]
    public void TransparentLogo_PreservesAlphaAndCornersStayTransparent()
    {
        using var fx = new TestFixture();
        var logoPath = fx.CreateTransparentLogoPng("alpha_logo.png", 200);
        var bgPath = fx.CreateSamplePhoto("alpha_bg.png", 600, 400, withAlpha: true);

        using var baseBmp = fx.Codec.LoadImageNormalized(bgPath);
        var layer = WatermarkLayer.CreateDefaultLogo(logoPath);
        layer.PositionPreset = PositionPreset.Center;
        layer.ScalePercent = 30;
        layer.Opacity = 1.0;
        layer.EnableShadow = false;

        using var res = fx.Engine.Render(baseBmp, [layer]);
        // Outer corner of transparent base image MUST stay fully transparent (not flattened!)
        Assert.Equal(0, res.Bitmap.GetPixel(2, 2).Alpha);
        // Center where gold/navy circle logo sits must be opaque
        Assert.Equal(255, res.Bitmap.GetPixel(300, 200).Alpha);
        Assert.True(TestFixture.CountDifferentPixels(baseBmp, res.Bitmap) > 1000);
    }

    [Fact]
    public void LogoWatermark_SvgRendersSafely_WithAlpha()
    {
        using var fx = new TestFixture();
        var svgPath = fx.CreateSampleSvgLogo("brand.svg");
        using var logoBmp = fx.LogoRenderer.LoadLogoSafely(svgPath);

        Assert.True(logoBmp.Width > 0 && logoBmp.Height > 0);
        Assert.Equal(0, logoBmp.GetPixel(0, 0).Alpha); // SVG background stays transparent
        Assert.True(logoBmp.GetPixel(logoBmp.Width / 2, logoBmp.Height / 2).Alpha > 200);
    }

    [Fact]
    public void LogoWatermark_ScaleAspectRatioAndRotation()
    {
        using var fx = new TestFixture();
        var logoPath = fx.CreateTransparentLogoPng("logo_sq.png", 200);
        using var logo = fx.LogoRenderer.LoadLogoSafely(logoPath);

        var layer = WatermarkLayer.CreateDefaultLogo(logoPath);
        layer.ScalePercent = 25;
        layer.MaintainAspectRatio = true;
        layer.EnableBackground = false;
        layer.EnableBorder = false;

        var (boxW, boxH, drawW, drawH, _) = fx.LogoRenderer.MeasureBox(logo, layer, 1000, 800);
        // 25% of short edge (800) = 200 px
        Assert.Equal(200f, drawW, 1f);
        Assert.Equal(200f, drawH, 1f);
        Assert.Equal(boxW, boxH, 1f);

        // Rotate and render onto canvas
        using var baseBmp = new SKBitmap(new SKImageInfo(1000, 800, SKColorType.Rgba8888, SKAlphaType.Opaque));
        baseBmp.Erase(SKColors.DarkSlateBlue);
        layer.RotationDegrees = 35;
        layer.EnableLogoOutline = true;
        layer.EnableBorder = true;
        layer.EnableBackground = true;

        using var res = fx.Engine.Render(baseBmp, [layer]);
        Assert.Equal(1, res.WatermarksDrawn);
        Assert.True(TestFixture.CountDifferentPixels(baseBmp, res.Bitmap) > 2000);
    }
}
