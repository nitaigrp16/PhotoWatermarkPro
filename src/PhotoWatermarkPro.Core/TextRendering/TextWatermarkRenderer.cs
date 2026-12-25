using PhotoWatermarkPro.Core.ImageProcessing;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.Services;
using PhotoWatermarkPro.Core.WatermarkEngine;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace PhotoWatermarkPro.Core.TextRendering;

public sealed record TextLayoutMetrics(
    List<string> Lines,
    List<float> LineWidths,
    float ContentWidth,
    float ContentHeight,
    float BoxWidth,
    float BoxHeight,
    float LineHeight,
    float Ascent,
    float Descent,
    float FontSizePx,
    float PadX,
    float PadY);

public sealed class TextWatermarkRenderer(IFontService fontService)
{
    public TextLayoutMetrics MeasureLayout(WatermarkLayer layer, int imageWidth, int imageHeight)
    {
        double scale = PositionCalculator.GetScaleFactor(imageWidth, imageHeight, layer);
        float fontSizePx = (float)Math.Max(6.0, layer.FontSize * scale);
        float letterSpacingPx = (float)(layer.LetterSpacing * scale);
        float padX = layer.EnableBackground ? (float)(layer.BackgroundPaddingX * scale) : 0f;
        float padY = layer.EnableBackground ? (float)(layer.BackgroundPaddingY * scale) : 0f;

        using var typeface = fontService.ResolveTypeface(layer.FontFamily, layer.FontWeight, layer.IsBold, layer.IsItalic);
        using var font = new SKFont(typeface, fontSizePx) { Edging = SKFontEdging.Antialias, Subpixel = true };

        var metrics = font.Metrics;
        float ascent = Math.Abs(metrics.Ascent);
        float descent = Math.Abs(metrics.Descent);
        float baseLineHeight = Math.Max(fontSizePx * 1.1f, ascent + descent);
        float lineHeight = baseLineHeight * (float)Math.Clamp(layer.LineSpacing, 0.75, 3.0);

        float maxWrapPx = layer.MaxWrapWidthPercent > 0
            ? (float)(imageWidth * Math.Clamp(layer.MaxWrapWidthPercent, 10, 100) / 100.0) - padX * 2
            : float.MaxValue;
        maxWrapPx = Math.Max(fontSizePx * 2, maxWrapPx);

        var rawLines = (layer.Text ?? string.Empty).Replace("\r\n", "\n").Split('\n');
        var wrappedLines = new List<string>();
        var lineWidths = new List<float>();

        foreach (var raw in rawLines)
        {
            if (string.IsNullOrEmpty(raw))
            {
                wrappedLines.Add(string.Empty);
                lineWidths.Add(0f);
                continue;
            }

            if (MeasureTextWidth(raw, font, letterSpacingPx) <= maxWrapPx || raw.IndexOf(' ') < 0)
            {
                wrappedLines.Add(raw);
                lineWidths.Add(MeasureTextWidth(raw, font, letterSpacingPx));
                continue;
            }

            var words = raw.Split(' ');
            var current = string.Empty;
            foreach (var word in words)
            {
                var candidate = string.IsNullOrEmpty(current) ? word : $"{current} {word}";
                if (MeasureTextWidth(candidate, font, letterSpacingPx) <= maxWrapPx || string.IsNullOrEmpty(current))
                {
                    current = candidate;
                }
                else
                {
                    wrappedLines.Add(current);
                    lineWidths.Add(MeasureTextWidth(current, font, letterSpacingPx));
                    current = word;
                }
            }
            if (!string.IsNullOrEmpty(current))
            {
                wrappedLines.Add(current);
                lineWidths.Add(MeasureTextWidth(current, font, letterSpacingPx));
            }
        }

        if (wrappedLines.Count == 0)
        {
            wrappedLines.Add(string.Empty);
            lineWidths.Add(0f);
        }

        float contentW = Math.Max(1f, lineWidths.Max());
        float contentH = (wrappedLines.Count - 1) * lineHeight + ascent + descent;

        return new TextLayoutMetrics(
            wrappedLines,
            lineWidths,
            contentW,
            contentH,
            contentW + padX * 2f,
            contentH + padY * 2f,
            lineHeight,
            ascent,
            descent,
            fontSizePx,
            padX,
            padY);
    }

    /// <summary>
    /// Draws a single text watermark centered at (centerX, centerY) with optional rotation override.
    /// Returns the unrotated axis-aligned box size used for hit testing.
    /// </summary>
    public SKRect DrawAt(
        SKCanvas canvas,
        WatermarkLayer layer,
        int imageWidth,
        int imageHeight,
        float centerX,
        float centerY,
        float? rotationOverride = null,
        TextLayoutMetrics? precomputed = null)
    {
        if (string.IsNullOrWhiteSpace(layer.Text))
            return SKRect.Empty;

        double scale = PositionCalculator.GetScaleFactor(imageWidth, imageHeight, layer);
        var layout = precomputed ?? MeasureLayout(layer, imageWidth, imageHeight);
        double masterOpacity = Math.Clamp(layer.Opacity, 0.0, 1.0);
        if (masterOpacity <= 0.001) return SKRect.Empty;

        float angle = rotationOverride ?? (float)layer.RotationDegrees;
        float letterSpacingPx = (float)(layer.LetterSpacing * scale);

        using var typeface = fontService.ResolveTypeface(layer.FontFamily, layer.FontWeight, layer.IsBold, layer.IsItalic);
        using var font = new SKFont(typeface, layout.FontSizePx) { Edging = SKFontEdging.Antialias, Subpixel = true };

        canvas.Save();
        canvas.Translate(centerX, centerY);
        if (Math.Abs(angle) > 0.01f)
            canvas.RotateDegrees(angle);

        var boxRect = new SKRect(-layout.BoxWidth / 2f, -layout.BoxHeight / 2f, layout.BoxWidth / 2f, layout.BoxHeight / 2f);

        // 1. Optional rounded background label
        if (layer.EnableBackground)
        {
            var bgBase = ImageCodecService.ParseHexColor(layer.BackgroundColorHex, new SKColor(11, 25, 46, 200));
            byte bgAlpha = (byte)Math.Clamp(Math.Round(bgBase.Alpha * layer.BackgroundOpacity * masterOpacity), 0, 255);
            var bgColor = bgBase.WithAlpha(bgAlpha);
            float radius = (float)(layer.BackgroundCornerRadius * scale);

            using var bgPaint = new SKPaint
            {
                Color = bgColor,
                Style = SKPaintStyle.Fill,
                IsAntialias = true
            };

            if (layer.EnableShadow && !layer.EnableStroke)
            {
                var shColor = ApplyOpacity(ImageCodecService.ParseHexColor(layer.ShadowColorHex, new SKColor(0, 0, 0, 150)), masterOpacity);
                bgPaint.ImageFilter = SKImageFilter.CreateDropShadow(
                    (float)(layer.ShadowOffsetX * scale),
                    (float)(layer.ShadowOffsetY * scale),
                    (float)(layer.ShadowBlur * scale),
                    (float)(layer.ShadowBlur * scale),
                    shColor);
            }

            canvas.DrawRoundRect(boxRect, radius, radius, bgPaint);

            if (layer.EnableBorder)
            {
                var borderColor = ApplyOpacity(ImageCodecService.ParseHexColor(layer.BorderColorHex, SKColors.White), masterOpacity);
                using var borderPaint = new SKPaint
                {
                    Color = borderColor,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = Math.Max(1f, (float)(layer.BorderWidth * scale)),
                    IsAntialias = true
                };
                canvas.DrawRoundRect(boxRect, radius, radius, borderPaint);
            }
        }

        // 2. Prepare fill paint (solid or gradient)
        var textColor = ApplyOpacity(ImageCodecService.ParseHexColor(layer.TextColorHex, SKColors.White), masterOpacity);
        using var fillPaint = new SKPaint
        {
            Color = textColor,
            Style = SKPaintStyle.Fill,
            IsAntialias = true
        };

        if (layer.UseGradient)
        {
            var c1 = ApplyOpacity(ImageCodecService.ParseHexColor(layer.GradientStartHex, SKColors.White), masterOpacity);
            var c2 = ApplyOpacity(ImageCodecService.ParseHexColor(layer.GradientEndHex, new SKColor(255, 213, 79)), masterOpacity);
            double rad = layer.GradientAngleDegrees * Math.PI / 180.0;
            float rx = (float)(Math.Cos(rad) * layout.ContentWidth / 2f);
            float ry = (float)(Math.Sin(rad) * layout.ContentHeight / 2f);
            fillPaint.Shader = SKShader.CreateLinearGradient(
                new SKPoint(-rx, -ry),
                new SKPoint(rx, ry),
                [c1, c2],
                SKShaderTileMode.Clamp);
        }

        if (layer.EnableShadow && !layer.EnableBackground)
        {
            var shColor = ApplyOpacity(ImageCodecService.ParseHexColor(layer.ShadowColorHex, new SKColor(0, 0, 0, 160)), masterOpacity);
            fillPaint.ImageFilter = SKImageFilter.CreateDropShadow(
                (float)(layer.ShadowOffsetX * scale),
                (float)(layer.ShadowOffsetY * scale),
                (float)(layer.ShadowBlur * scale),
                (float)(layer.ShadowBlur * scale),
                shColor);
        }

        // 3. Optional outline/stroke paint
        SKPaint? strokePaint = null;
        if (layer.EnableStroke && layer.StrokeWidth > 0)
        {
            strokePaint = new SKPaint
            {
                Color = ApplyOpacity(ImageCodecService.ParseHexColor(layer.StrokeColorHex, SKColors.Black), masterOpacity),
                Style = SKPaintStyle.Stroke,
                StrokeWidth = Math.Max(0.5f, (float)(layer.StrokeWidth * scale * 2.0)),
                StrokeJoin = SKStrokeJoin.Round,
                StrokeCap = SKStrokeCap.Round,
                IsAntialias = true
            };
        }

        // 4. Draw each line with alignment, optional character spacing, HarfBuzz shaping, and underline
        float startY = -layout.ContentHeight / 2f + layout.Ascent;
        float contentLeft = -layout.ContentWidth / 2f;

        for (int i = 0; i < layout.Lines.Count; i++)
        {
            var line = layout.Lines[i];
            float lineW = layout.LineWidths[i];
            float y = startY + i * layout.LineHeight;

            float x = layer.TextAlignment switch
            {
                TextAlignMode.Left => contentLeft,
                TextAlignMode.Right => contentLeft + (layout.ContentWidth - lineW),
                _ => -lineW / 2f
            };

            if (!string.IsNullOrEmpty(line))
            {
                if (strokePaint is not null)
                    DrawStyledLine(canvas, line, x, y, font, strokePaint, letterSpacingPx);

                DrawStyledLine(canvas, line, x, y, font, fillPaint, letterSpacingPx);

                if (layer.IsUnderline)
                {
                    float underlineY = y + Math.Max(2f, layout.FontSizePx * 0.1f);
                    float underlineThick = Math.Max(1f, layout.FontSizePx * 0.065f);
                    using var uPaint = new SKPaint
                    {
                        Color = textColor,
                        StrokeWidth = underlineThick,
                        IsAntialias = true,
                        Style = SKPaintStyle.Stroke
                    };
                    if (strokePaint is not null)
                    {
                        using var usPaint = new SKPaint
                        {
                            Color = strokePaint.Color,
                            StrokeWidth = underlineThick + strokePaint.StrokeWidth * 0.6f,
                            IsAntialias = true,
                            Style = SKPaintStyle.Stroke
                        };
                        canvas.DrawLine(x, underlineY, x + lineW, underlineY, usPaint);
                    }
                    canvas.DrawLine(x, underlineY, x + lineW, underlineY, uPaint);
                }
            }
        }

        strokePaint?.Dispose();
        canvas.Restore();

        return SKRect.Create(centerX - layout.BoxWidth / 2f, centerY - layout.BoxHeight / 2f, layout.BoxWidth, layout.BoxHeight);
    }

    private static float MeasureTextWidth(string text, SKFont font, float letterSpacingPx)
    {
        if (string.IsNullOrEmpty(text)) return 0f;
        if (Math.Abs(letterSpacingPx) < 0.01f)
        {
            using var shaper = new SKShaper(font.Typeface);
            var shaped = shaper.Shape(text, font);
            return shaped.Width > 0 ? shaped.Width : font.MeasureText(text);
        }

        float total = 0f;
        var enumerator = System.Globalization.StringInfo.GetTextElementEnumerator(text);
        int count = 0;
        while (enumerator.MoveNext())
        {
            var cluster = enumerator.GetTextElement();
            total += font.MeasureText(cluster);
            count++;
        }
        if (count > 1) total += letterSpacingPx * (count - 1);
        return total;
    }

    private static void DrawStyledLine(
        SKCanvas canvas,
        string line,
        float x,
        float y,
        SKFont font,
        SKPaint paint,
        float letterSpacingPx)
    {
        if (Math.Abs(letterSpacingPx) < 0.01f)
        {
            // HarfBuzz complex script shaping supports Bengali, Hindi, Devanagari, ligatures, and Latin kerning!
            canvas.DrawShapedText(line, x, y, SKTextAlign.Left, font, paint);
            return;
        }

        float cursor = x;
        var enumerator = System.Globalization.StringInfo.GetTextElementEnumerator(line);
        while (enumerator.MoveNext())
        {
            var cluster = enumerator.GetTextElement();
            canvas.DrawText(cluster, cursor, y, SKTextAlign.Left, font, paint);
            cursor += font.MeasureText(cluster) + letterSpacingPx;
        }
    }

    private static SKColor ApplyOpacity(SKColor color, double opacity) =>
        color.WithAlpha((byte)Math.Clamp(Math.Round(color.Alpha * opacity), 0, 255));
}
