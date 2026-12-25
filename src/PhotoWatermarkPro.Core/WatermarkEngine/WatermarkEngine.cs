using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using PhotoWatermarkPro.Core.ImageProcessing;
using PhotoWatermarkPro.Core.LogoRendering;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.TextRendering;
using SkiaSharp;

namespace PhotoWatermarkPro.Core.WatermarkEngine;

public sealed record LayerBounds(string LayerId, SKRect Bounds, float RotationDegrees, bool IsRepeating);

public sealed class WatermarkRenderResult : IDisposable
{
    public required SKBitmap Bitmap { get; init; }
    public List<LayerBounds> LayerBounds { get; init; } = new();
    public int WatermarksDrawn { get; init; }
    public List<string> Warnings { get; init; } = new();

    public void Dispose() => Bitmap.Dispose();
}

public interface IWatermarkEngine
{
    WatermarkRenderResult Render(
        SKBitmap baseImage,
        IReadOnlyList<WatermarkLayer> layers,
        ImageAdjustments? adjustments = null,
        CancellationToken cancellationToken = default);
    void ClearLogoCache();
}

/// <summary>
/// Unified watermark rendering pipeline shared identically by BOTH the interactive
/// preview canvas and the final file exporter, ensuring WYSIWYG accuracy.
/// </summary>
public sealed class WatermarkEngine(
    IImageCodecService codecService,
    TextWatermarkRenderer textRenderer,
    LogoWatermarkRenderer logoRenderer,
    RepeatingPatternRenderer repeatingRenderer,
    ILogger<WatermarkEngine> logger) : IWatermarkEngine
{
    private readonly ConcurrentDictionary<string, (DateTime WriteTimeUtc, SKBitmap Bitmap)> _logoCache = new(StringComparer.OrdinalIgnoreCase);

    public WatermarkRenderResult Render(
        SKBitmap baseImage,
        IReadOnlyList<WatermarkLayer> layers,
        ImageAdjustments? adjustments = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // 1. Apply non-destructive adjustments (crop/rotate/flip/resize/color)
        SKBitmap working = codecService.ApplyAdjustments(baseImage, adjustments);
        int width = working.Width;
        int height = working.Height;
        var boundsList = new List<LayerBounds>();
        var warnings = new List<string>();
        int drawn = 0;

        try
        {
            using var canvas = new SKCanvas(working);

            var orderedLayers = layers
                .Where(l => l.IsEnabled)
                .OrderBy(l => l.ZIndex)
                .ToList();

            foreach (var layer in orderedLayers)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (layer.Type == WatermarkLayerType.Text)
                {
                    if (string.IsNullOrWhiteSpace(layer.Text)) continue;

                    if (layer.IsRepeating)
                    {
                        int tiles = repeatingRenderer.DrawRepeatingText(canvas, layer, width, height);
                        if (tiles > 0)
                        {
                            drawn += tiles;
                            boundsList.Add(new LayerBounds(layer.Id, new SKRect(0, 0, width, height), RepeatingPatternRenderer.ResolvePatternAngle(layer), true));
                        }
                    }
                    else
                    {
                        var layout = textRenderer.MeasureLayout(layer, width, height);
                        var center = PositionCalculator.ComputeCenterPoint(width, height, layout.BoxWidth, layout.BoxHeight, layer);
                        var rect = textRenderer.DrawAt(canvas, layer, width, height, center.X, center.Y, precomputed: layout);
                        if (!rect.IsEmpty)
                        {
                            drawn++;
                            boundsList.Add(new LayerBounds(layer.Id, rect, (float)layer.RotationDegrees, false));
                        }
                    }
                }
                else // Logo or Image watermark
                {
                    if (string.IsNullOrWhiteSpace(layer.ImagePath))
                    {
                        warnings.Add($"Layer '{layer.Name}' has no image selected.");
                        continue;
                    }

                    SKBitmap? logo = GetOrLoadLogo(layer.ImagePath, warnings);
                    if (logo is null) continue;

                    if (layer.IsRepeating)
                    {
                        int tiles = repeatingRenderer.DrawRepeatingLogo(canvas, logo, layer, width, height);
                        if (tiles > 0)
                        {
                            drawn += tiles;
                            boundsList.Add(new LayerBounds(layer.Id, new SKRect(0, 0, width, height), RepeatingPatternRenderer.ResolvePatternAngle(layer), true));
                        }
                    }
                    else
                    {
                        var (boxW, boxH, _, _, _) = logoRenderer.MeasureBox(logo, layer, width, height);
                        var center = PositionCalculator.ComputeCenterPoint(width, height, boxW, boxH, layer);
                        var rect = logoRenderer.DrawAt(canvas, logo, layer, width, height, center.X, center.Y);
                        if (!rect.IsEmpty)
                        {
                            drawn++;
                            boundsList.Add(new LayerBounds(layer.Id, rect, (float)layer.RotationDegrees, false));
                        }
                    }
                }
            }

            return new WatermarkRenderResult
            {
                Bitmap = working,
                LayerBounds = boundsList,
                WatermarksDrawn = drawn,
                Warnings = warnings
            };
        }
        catch
        {
            working.Dispose();
            throw;
        }
    }

    public void ClearLogoCache()
    {
        foreach (var entry in _logoCache.Values)
            entry.Bitmap.Dispose();
        _logoCache.Clear();
    }

    private SKBitmap? GetOrLoadLogo(string path, List<string> warnings)
    {
        try
        {
            if (!File.Exists(path))
            {
                warnings.Add($"Logo/image file not found: {Path.GetFileName(path)}");
                return null;
            }

            var writeTime = File.GetLastWriteTimeUtc(path);
            if (_logoCache.TryGetValue(path, out var cached) && cached.WriteTimeUtc == writeTime)
                return cached.Bitmap;

            var loaded = logoRenderer.LoadLogoSafely(path);
            if (_logoCache.Count > 24) ClearLogoCache();

            _logoCache[path] = (writeTime, loaded);
            if (cached.Bitmap is not null && !ReferenceEquals(cached.Bitmap, loaded))
                cached.Bitmap.Dispose();

            return loaded;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to load watermark logo {LogoPath}", path);
            warnings.Add($"Could not load logo '{Path.GetFileName(path)}': {ex.Message}");
            return null;
        }
    }
}
