using PhotoWatermarkPro.Core.ImageProcessing;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.WatermarkEngine;
using SkiaSharp;

namespace PhotoWatermarkPro.Core.LogoRendering;

public sealed class LogoWatermarkRenderer(IImageCodecService codecService)
{
    private static readonly SKSamplingOptions HighQualitySampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);

    public (float BoxWidth, float BoxHeight, float DrawWidth, float DrawHeight, float Pad) MeasureBox(
        SKBitmap logo,
        WatermarkLayer layer,
        int imageWidth,
        int imageHeight)
    {
        double scale = PositionCalculator.GetScaleFactor(imageWidth, imageHeight, layer);
        double shortEdge = Math.Max(1, Math.Min(imageWidth, imageHeight));
        float drawW = (float)Math.Max(4.0, shortEdge * Math.Clamp(layer.ScalePercent, 1.0, 100.0) / 100.0);
        double aspect = (double)logo.Width / Math.Max(1, logo.Height);
        float drawH = (float)(drawW / aspect);
        if (!layer.MaintainAspectRatio)
            drawH *= (float)Math.Clamp(layer.NonUniformHeightFactor, 0.2, 5.0);

        float pad = (layer.EnableBackground || layer.EnableBorder) ? (float)(layer.Padding * scale) : 0f;
        return (drawW + pad * 2f, drawH + pad * 2f, drawW, drawH, pad);
    }

    public SKRect DrawAt(
        SKCanvas canvas,
        SKBitmap logo,
        WatermarkLayer layer,
        int imageWidth,
        int imageHeight,
        float centerX,
        float centerY,
        float? rotationOverride = null)
    {
        double masterOpacity = Math.Clamp(layer.Opacity, 0.0, 1.0);
        if (masterOpacity <= 0.001) return SKRect.Empty;

        double scale = PositionCalculator.GetScaleFactor(imageWidth, imageHeight, layer);
        var (boxW, boxH, drawW, drawH, _) = MeasureBox(logo, layer, imageWidth, imageHeight);
        float angle = rotationOverride ?? (float)layer.RotationDegrees;

        canvas.Save();
        canvas.Translate(centerX, centerY);
        if (Math.Abs(angle) > 0.01f)
            canvas.RotateDegrees(angle);

        var boxRect = new SKRect(-boxW / 2f, -boxH / 2f, boxW / 2f, boxH / 2f);
        var drawRect = new SKRect(-drawW / 2f, -drawH / 2f, drawW / 2f, drawH / 2f);
        float radius = (float)(layer.BackgroundCornerRadius * scale);

        // 1. Optional background card (only drawn when user explicitly enables EnableBackground)
        if (layer.EnableBackground)
        {
            var bgBase = ImageCodecService.ParseHexColor(layer.BackgroundColorHex, new SKColor(255, 255, 255, 200));
            byte bgA = (byte)Math.Clamp(Math.Round(bgBase.Alpha * layer.BackgroundOpacity * masterOpacity), 0, 255);
            using var bgPaint = new SKPaint
            {
                Color = bgBase.WithAlpha(bgA),
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };
            canvas.DrawRoundRect(boxRect, radius, radius, bgPaint);
        }

        // 2. Optional silhouette outline glow around transparent logo
        if (layer.EnableLogoOutline && layer.LogoOutlineWidth > 0)
        {
            float outlinePx = Math.Max(1f, (float)(layer.LogoOutlineWidth * scale));
            var outColor = ImageCodecService.ParseHexColor(layer.LogoOutlineColorHex, SKColors.White);
            outColor = outColor.WithAlpha((byte)Math.Clamp(Math.Round(outColor.Alpha * masterOpacity), 0, 255));
            using var dilate = SKImageFilter.CreateDilate(outlinePx, outlinePx);
            using var tint = SKColorFilter.CreateBlendMode(outColor, SKBlendMode.SrcIn);
            using var outlinePaint = new SKPaint
            {
                ImageFilter = dilate,
                ColorFilter = tint,
                IsAntialias = true
            };
            using var logoImgOutline = SKImage.FromBitmap(logo);
            canvas.DrawImage(logoImgOutline, drawRect, HighQualitySampling, outlinePaint);
        }

        // 3. Draw logo preserving alpha channel cleanly
        byte imgAlpha = (byte)Math.Clamp(Math.Round(255 * masterOpacity), 0, 255);
        using var logoPaint = new SKPaint
        {
            Color = new SKColor(255, 255, 255, imgAlpha),
            IsAntialias = true
        };

        if (layer.EnableShadow)
        {
            var shBase = ImageCodecService.ParseHexColor(layer.ShadowColorHex, new SKColor(0, 0, 0, 120));
            var shColor = shBase.WithAlpha((byte)Math.Clamp(Math.Round(shBase.Alpha * masterOpacity), 0, 255));
            logoPaint.ImageFilter = SKImageFilter.CreateDropShadow(
                (float)(layer.ShadowOffsetX * scale),
                (float)(layer.ShadowOffsetY * scale),
                (float)(layer.ShadowBlur * scale),
                (float)(layer.ShadowBlur * scale),
                shColor);
        }

        using (var logoImage = SKImage.FromBitmap(logo))
        {
            canvas.DrawImage(logoImage, drawRect, HighQualitySampling, logoPaint);
        }

        // 4. Optional border frame
        if (layer.EnableBorder && layer.BorderWidth > 0)
        {
            var bBase = ImageCodecService.ParseHexColor(layer.BorderColorHex, SKColors.White);
            var bColor = bBase.WithAlpha((byte)Math.Clamp(Math.Round(bBase.Alpha * masterOpacity), 0, 255));
            using var borderPaint = new SKPaint
            {
                Color = bColor,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = Math.Max(1f, (float)(layer.BorderWidth * scale)),
                IsAntialias = true
            };
            float bRadius = (float)(layer.BorderCornerRadius * scale);
            canvas.DrawRoundRect(boxRect, bRadius, bRadius, borderPaint);
        }

        canvas.Restore();
        return SKRect.Create(centerX - boxW / 2f, centerY - boxH / 2f, boxW, boxH);
    }

    public SKBitmap LoadLogoSafely(string logoPath) => codecService.LoadLogoBitmap(logoPath, 2048);
}
