using PhotoWatermarkPro.Core.Models;
using SkiaSharp;

namespace PhotoWatermarkPro.Core.WatermarkEngine;

public sealed record SnapResult(
    double NormalizedX,
    double NormalizedY,
    bool SnappedVerticalCenter,
    bool SnappedHorizontalCenter,
    double? VerticalGuideX,
    double? HorizontalGuideY);

public static class PositionCalculator
{
    public static double GetScaleFactor(int imageWidth, int imageHeight, WatermarkLayer layer)
    {
        if (!layer.ScaleWithImage) return 1.0;
        double shortEdge = Math.Max(1, Math.Min(imageWidth, imageHeight));
        double reference = Math.Max(64.0, layer.ReferenceShortEdge);
        return shortEdge / reference;
    }

    /// <summary>
    /// Computes the center point (in pixels) of a watermark box within the canvas,
    /// honoring all 9 presets, custom normalized coordinates, offsets, and safe margins.
    /// </summary>
    public static SKPoint ComputeCenterPoint(
        int imageWidth,
        int imageHeight,
        float boxWidth,
        float boxHeight,
        WatermarkLayer layer)
    {
        double scale = GetScaleFactor(imageWidth, imageHeight, layer);
        double shortEdge = Math.Min(imageWidth, imageHeight);
        float margin = (float)(shortEdge * Math.Clamp(layer.MarginPercent, 0, 40) / 100.0);
        float offsetX = (float)(layer.OffsetX * scale);
        float offsetY = (float)(layer.OffsetY * scale);

        float halfW = boxWidth / 2f;
        float halfH = boxHeight / 2f;

        float x;
        float y;

        switch (layer.PositionPreset)
        {
            case PositionPreset.TopLeft:
                x = margin + halfW;
                y = margin + halfH;
                break;
            case PositionPreset.TopCenter:
                x = imageWidth / 2f;
                y = margin + halfH;
                break;
            case PositionPreset.TopRight:
                x = imageWidth - margin - halfW;
                y = margin + halfH;
                break;
            case PositionPreset.MiddleLeft:
                x = margin + halfW;
                y = imageHeight / 2f;
                break;
            case PositionPreset.Center:
                x = imageWidth / 2f;
                y = imageHeight / 2f;
                break;
            case PositionPreset.MiddleRight:
                x = imageWidth - margin - halfW;
                y = imageHeight / 2f;
                break;
            case PositionPreset.BottomLeft:
                x = margin + halfW;
                y = imageHeight - margin - halfH;
                break;
            case PositionPreset.BottomCenter:
                x = imageWidth / 2f;
                y = imageHeight - margin - halfH;
                break;
            case PositionPreset.BottomRight:
                x = imageWidth - margin - halfW;
                y = imageHeight - margin - halfH;
                break;
            case PositionPreset.Custom:
                x = (float)(Math.Clamp(layer.CustomX, 0.0, 1.0) * imageWidth);
                y = (float)(Math.Clamp(layer.CustomY, 0.0, 1.0) * imageHeight);
                break;
            default:
                x = imageWidth / 2f;
                y = imageHeight / 2f;
                break;
        }

        return new SKPoint(x + offsetX, y + offsetY);
    }

    /// <summary>
    /// Snaps a dragged normalized position to center lines, rule-of-thirds lines, and safe margin guides.
    /// </summary>
    public static SnapResult ApplySnapToGuides(
        double normalizedX,
        double normalizedY,
        double imageWidth,
        double imageHeight,
        double marginPercent = 4.0,
        double thresholdPixels = 12.0)
    {
        double tx = imageWidth > 0 ? thresholdPixels / imageWidth : 0.02;
        double ty = imageHeight > 0 ? thresholdPixels / imageHeight : 0.02;
        double marginFracX = imageHeight > 0 && imageWidth > 0
            ? (Math.Min(imageWidth, imageHeight) * marginPercent / 100.0) / imageWidth
            : 0.04;
        double marginFracY = imageHeight > 0 && imageWidth > 0
            ? (Math.Min(imageWidth, imageHeight) * marginPercent / 100.0) / imageHeight
            : 0.04;

        double[] xTargets = [0.5, 1.0 / 3.0, 2.0 / 3.0, marginFracX, 1.0 - marginFracX];
        double[] yTargets = [0.5, 1.0 / 3.0, 2.0 / 3.0, marginFracY, 1.0 - marginFracY];

        double outX = Math.Clamp(normalizedX, 0.0, 1.0);
        double outY = Math.Clamp(normalizedY, 0.0, 1.0);
        double? guideX = null;
        double? guideY = null;
        bool snappedVCenter = false;
        bool snappedHCenter = false;

        foreach (var target in xTargets)
        {
            if (Math.Abs(outX - target) <= tx)
            {
                outX = target;
                guideX = target;
                snappedVCenter = Math.Abs(target - 0.5) < 0.001;
                break;
            }
        }

        foreach (var target in yTargets)
        {
            if (Math.Abs(outY - target) <= ty)
            {
                outY = target;
                guideY = target;
                snappedHCenter = Math.Abs(target - 0.5) < 0.001;
                break;
            }
        }

        return new SnapResult(outX, outY, snappedVCenter, snappedHCenter, guideX, guideY);
    }

    public static (double CustomX, double CustomY) PresetToNormalized(PositionPreset preset, double marginPercent = 4.0)
    {
        double m = Math.Clamp(marginPercent / 100.0, 0.02, 0.25);
        return preset switch
        {
            PositionPreset.TopLeft => (m + 0.08, m + 0.06),
            PositionPreset.TopCenter => (0.5, m + 0.06),
            PositionPreset.TopRight => (1.0 - m - 0.08, m + 0.06),
            PositionPreset.MiddleLeft => (m + 0.08, 0.5),
            PositionPreset.Center => (0.5, 0.5),
            PositionPreset.MiddleRight => (1.0 - m - 0.08, 0.5),
            PositionPreset.BottomLeft => (m + 0.08, 1.0 - m - 0.06),
            PositionPreset.BottomCenter => (0.5, 1.0 - m - 0.06),
            PositionPreset.BottomRight => (1.0 - m - 0.08, 1.0 - m - 0.06),
            _ => (0.5, 0.5)
        };
    }
}
