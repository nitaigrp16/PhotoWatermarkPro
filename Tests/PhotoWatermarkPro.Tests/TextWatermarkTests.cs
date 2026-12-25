using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.WatermarkEngine;
using SkiaSharp;

namespace PhotoWatermarkPro.Tests;

public class TextWatermarkTests
{
    [Fact]
    public void TextWatermark_RendersVisiblePixels_AndLeavesSourceUnchanged()
    {
        using var fx = new TestFixture();
        var srcPath = fx.CreateSamplePhoto("source.png", 800, 500);
        var originalBytes = File.ReadAllBytes(srcPath);

        using var baseBmp = fx.Codec.LoadImageNormalized(srcPath);
        var layer = WatermarkLayer.CreateDefaultText("© NitaiStudio Test");
        layer.PositionPreset = PositionPreset.Center;
        layer.FontSize = 56;
        layer.TextColorHex = "#FFFFC815";
        layer.Opacity = 0.95;

        using var res = fx.Engine.Render(baseBmp, [layer]);
        Assert.Equal(1, res.WatermarksDrawn);
        Assert.True(TestFixture.CountDifferentPixels(baseBmp, res.Bitmap) > 500);
        Assert.Equal(originalBytes, File.ReadAllBytes(srcPath));
    }

    [Fact]
    public void TextWatermark_SupportsEffects_ShadowStrokeBackgroundGradientUnderlineRotation()
    {
        using var fx = new TestFixture();
        var srcPath = fx.CreateSamplePhoto("fx_base.png", 900, 600);
        using var baseBmp = fx.Codec.LoadImageNormalized(srcPath);

        var layer = new WatermarkLayer
        {
            Type = WatermarkLayerType.Text,
            Text = "Line One\nLine Two • বাংলা",
            FontFamily = "DejaVu Sans",
            FontSize = 44,
            IsBold = true,
            IsItalic = true,
            IsUnderline = true,
            UseGradient = true,
            GradientStartHex = "#FFFFFFFF",
            GradientEndHex = "#FFFFC815",
            EnableStroke = true,
            StrokeColorHex = "#FF000000",
            StrokeWidth = 2,
            EnableShadow = true,
            ShadowBlur = 5,
            EnableBackground = true,
            BackgroundColorHex = "#CC0B192E",
            BackgroundOpacity = 0.8,
            BackgroundCornerRadius = 12,
            BackgroundPaddingX = 20,
            BackgroundPaddingY = 12,
            RotationDegrees = -12,
            PositionPreset = PositionPreset.Center,
            Opacity = 0.95
        };

        using var res = fx.Engine.Render(baseBmp, [layer]);
        Assert.Equal(1, res.WatermarksDrawn);
        Assert.True(TestFixture.CountDifferentPixels(baseBmp, res.Bitmap) > 2000);
    }

    [Fact]
    public void TextWatermark_OpacityScalesPixelDelta()
    {
        using var fx = new TestFixture();
        var srcPath = fx.CreateSamplePhoto("op.png", 640, 400);
        using var baseBmp = fx.Codec.LoadImageNormalized(srcPath);

        var low = WatermarkLayer.CreateDefaultText("OPACITY");
        low.PositionPreset = PositionPreset.Center;
        low.Opacity = 0.15;
        low.EnableShadow = false;

        var high = low.Clone();
        high.Opacity = 1.0;

        using var rLow = fx.Engine.Render(baseBmp, [low]);
        using var rHigh = fx.Engine.Render(baseBmp, [high]);

        int diffLow = TestFixture.CountDifferentPixels(baseBmp, rLow.Bitmap, threshold: 40);
        int diffHigh = TestFixture.CountDifferentPixels(baseBmp, rHigh.Bitmap, threshold: 40);
        Assert.True(diffHigh > diffLow, $"Expected high opacity ({diffHigh}) > low opacity ({diffLow})");
    }

    [Fact]
    public async Task TextWatermark_PreviewMatchesExportedPngPixelExact()
    {
        using var fx = new TestFixture();
        var srcPath = fx.CreateSamplePhoto("wysiwyg.png", 640, 480);
        var layer = WatermarkLayer.CreateDefaultText("WYSIWYG CHECK");
        layer.PositionPreset = PositionPreset.BottomRight;
        layer.FontSize = 40;

        using var baseBmp = fx.Codec.LoadImageNormalized(srcPath);
        using var preview = fx.Engine.Render(baseBmp, [layer]);

        var expSettings = new ExportSettings
        {
            OutputFormat = ExportImageFormat.Png,
            OutputDirectory = Path.Combine(fx.TempRoot, "out"),
            MetadataPolicy = MetadataPolicy.RemoveAll
        };
        var exp = await fx.Export.ExportSingleAsync(srcPath, [layer], expSettings, recordHistory: false);

        Assert.True(exp.Success);
        using var reloaded = fx.Codec.LoadImageNormalized(exp.OutputPath);
        Assert.Equal(0, TestFixture.CountDifferentPixels(preview.Bitmap, reloaded, threshold: 0));
    }
}
