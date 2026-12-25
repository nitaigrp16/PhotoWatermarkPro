using PhotoWatermarkPro.Core.LogoRendering;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.TextRendering;
using SkiaSharp;

namespace PhotoWatermarkPro.Core.WatermarkEngine;

public sealed class RepeatingPatternRenderer(
    TextWatermarkRenderer textRenderer,
    LogoWatermarkRenderer logoRenderer)
{
    public int DrawRepeatingText(SKCanvas canvas, WatermarkLayer layer, int imageWidth, int imageHeight)
    {
        if (string.IsNullOrWhiteSpace(layer.Text)) return 0;

        var layout = textRenderer.MeasureLayout(layer, imageWidth, imageHeight);
        float angle = ResolvePatternAngle(layer);
        var (stepX, stepY) = ComputeTileSteps(layout.BoxWidth, layout.BoxHeight, imageWidth, imageHeight, layer);

        int count = 0;
        foreach (var pt in GenerateTileCenters(imageWidth, imageHeight, stepX, stepY, angle, layer))
        {
            textRenderer.DrawAt(canvas, layer, imageWidth, imageHeight, pt.X, pt.Y, angle, layout);
            count++;
        }
        return count;
    }

    public int DrawRepeatingLogo(SKCanvas canvas, SKBitmap logo, WatermarkLayer layer, int imageWidth, int imageHeight)
    {
        var (boxW, boxH, _, _, _) = logoRenderer.MeasureBox(logo, layer, imageWidth, imageHeight);
        float angle = ResolvePatternAngle(layer);
        var (stepX, stepY) = ComputeTileSteps(boxW, boxH, imageWidth, imageHeight, layer);

        int count = 0;
        foreach (var pt in GenerateTileCenters(imageWidth, imageHeight, stepX, stepY, angle, layer))
        {
            logoRenderer.DrawAt(canvas, logo, layer, imageWidth, imageHeight, pt.X, pt.Y, angle);
            count++;
        }
        return count;
    }

    public static float ResolvePatternAngle(WatermarkLayer layer) => layer.PatternMode switch
    {
        RepeatingPatternMode.Horizontal => 0f,
        RepeatingPatternMode.Vertical => -90f,
        RepeatingPatternMode.Diagonal => Math.Abs(layer.PatternAngleDegrees) < 0.01 ? -30f : (float)layer.PatternAngleDegrees,
        RepeatingPatternMode.CustomAngle => (float)layer.PatternAngleDegrees,
        _ => (float)layer.RotationDegrees
    };

    private static (float StepX, float StepY) ComputeTileSteps(
        float itemWidth,
        float itemHeight,
        int imageWidth,
        int imageHeight,
        WatermarkLayer layer)
    {
        double shortEdge = Math.Max(64, Math.Min(imageWidth, imageHeight));
        double density = Math.Clamp(layer.PatternDensity, 0.25, 3.0);

        float gapX = (float)(shortEdge * Math.Clamp(layer.TileSpacingX, 2.0, 120.0) / 100.0 / density);
        float gapY = (float)(shortEdge * Math.Clamp(layer.TileSpacingY, 2.0, 120.0) / 100.0 / density);

        float stepX = Math.Max(itemWidth * 1.1f, itemWidth + gapX);
        float stepY = Math.Max(itemHeight * 1.1f, itemHeight + gapY);
        return (stepX, stepY);
    }

    private static IEnumerable<SKPoint> GenerateTileCenters(
        int imageWidth,
        int imageHeight,
        float stepX,
        float stepY,
        float angleDegrees,
        WatermarkLayer layer)
    {
        float diag = (float)Math.Sqrt((double)imageWidth * imageWidth + (double)imageHeight * imageHeight);
        float pad = Math.Max(stepX, stepY) * 1.5f;
        float minX = -pad;
        float maxX = imageWidth + pad;
        float minY = -pad;
        float maxY = imageHeight + pad;

        // Bound maximum tiles to avoid pathological memory/CPU stalls on extreme density settings
        const int maxTiles = 600;
        double rad = angleDegrees * Math.PI / 180.0;
        double cos = Math.Cos(rad);
        double sin = Math.Sin(rad);

        float originX = imageWidth / 2f;
        float originY = imageHeight / 2f;
        float halfSpan = diag / 2f + pad;

        int row = 0;
        int yielded = 0;
        float yShift = (float)(Math.Clamp(layer.PatternOffsetY, 0.0, 1.0) * stepY);

        for (float v = -halfSpan + yShift; v <= halfSpan && yielded < maxTiles; v += stepY, row++)
        {
            float stagger = (row % 2 == 1) ? (float)(Math.Clamp(layer.PatternOffsetX, 0.0, 1.0) * stepX) : 0f;
            for (float u = -halfSpan + stagger; u <= halfSpan && yielded < maxTiles; u += stepX)
            {
                float x = originX + (float)(u * cos - v * sin);
                float y = originY + (float)(u * sin + v * cos);

                if (x >= minX && x <= maxX && y >= minY && y <= maxY)
                {
                    yielded++;
                    yield return new SKPoint(x, y);
                }
            }
        }
    }
}
