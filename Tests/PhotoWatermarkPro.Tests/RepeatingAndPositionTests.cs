using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.WatermarkEngine;

namespace PhotoWatermarkPro.Tests;

public class RepeatingAndPositionTests
{
    [Theory]
    [InlineData(PositionPreset.TopLeft)]
    [InlineData(PositionPreset.TopCenter)]
    [InlineData(PositionPreset.TopRight)]
    [InlineData(PositionPreset.MiddleLeft)]
    [InlineData(PositionPreset.Center)]
    [InlineData(PositionPreset.MiddleRight)]
    [InlineData(PositionPreset.BottomLeft)]
    [InlineData(PositionPreset.BottomCenter)]
    [InlineData(PositionPreset.BottomRight)]
    public void PositionPresets_PlaceWatermarkInExpectedQuadrant(PositionPreset preset)
    {
        var layer = WatermarkLayer.CreateDefaultText("POS");
        layer.PositionPreset = preset;
        layer.MarginPercent = 5;
        layer.OffsetX = 0;
        layer.OffsetY = 0;

        var pt = PositionCalculator.ComputeCenterPoint(1000, 600, 100, 40, layer);
        switch (preset)
        {
            case PositionPreset.TopLeft: Assert.True(pt.X < 200 && pt.Y < 100); break;
            case PositionPreset.TopCenter: Assert.True(Math.Abs(pt.X - 500) < 1 && pt.Y < 100); break;
            case PositionPreset.TopRight: Assert.True(pt.X > 800 && pt.Y < 100); break;
            case PositionPreset.MiddleLeft: Assert.True(pt.X < 200 && Math.Abs(pt.Y - 300) < 1); break;
            case PositionPreset.Center: Assert.True(Math.Abs(pt.X - 500) < 1 && Math.Abs(pt.Y - 300) < 1); break;
            case PositionPreset.MiddleRight: Assert.True(pt.X > 800 && Math.Abs(pt.Y - 300) < 1); break;
            case PositionPreset.BottomLeft: Assert.True(pt.X < 200 && pt.Y > 500); break;
            case PositionPreset.BottomCenter: Assert.True(Math.Abs(pt.X - 500) < 1 && pt.Y > 500); break;
            case PositionPreset.BottomRight: Assert.True(pt.X > 800 && pt.Y > 500); break;
        }
    }

    [Fact]
    public void SnapToGuides_SnapsNearCenterLine()
    {
        var snap = PositionCalculator.ApplySnapToGuides(0.506, 0.494, 1000, 1000, marginPercent: 4, thresholdPixels: 12);
        Assert.True(snap.SnappedVerticalCenter);
        Assert.True(snap.SnappedHorizontalCenter);
        Assert.Equal(0.5, snap.NormalizedX, 4);
        Assert.Equal(0.5, snap.NormalizedY, 4);
    }

    [Fact]
    public void RepeatingPattern_CoversImageAndScalesConsistentlyAcrossResolutions()
    {
        using var fx = new TestFixture();
        var smallPath = fx.CreateSamplePhoto("small.png", 600, 400);
        var largePath = fx.CreateSamplePhoto("large.png", 1800, 1200);

        var layer = WatermarkLayer.CreateDefaultRepeating("© PROOF");
        layer.PatternMode = RepeatingPatternMode.Diagonal;
        layer.PatternAngleDegrees = -30;
        layer.PatternDensity = 1.2;
        layer.Opacity = 0.4;

        using var smallBmp = fx.Codec.LoadImageNormalized(smallPath);
        using var largeBmp = fx.Codec.LoadImageNormalized(largePath);

        using var rSmall = fx.Engine.Render(smallBmp, [layer]);
        using var rLarge = fx.Engine.Render(largeBmp, [layer]);

        Assert.True(rSmall.WatermarksDrawn >= 4);
        Assert.True(rLarge.WatermarksDrawn >= 4);
        // Proportional spacing means roughly similar tile counts across 3x scaled images!
        Assert.InRange(Math.Abs(rSmall.WatermarksDrawn - rLarge.WatermarksDrawn), 0, Math.Max(6, rSmall.WatermarksDrawn));
    }
}
