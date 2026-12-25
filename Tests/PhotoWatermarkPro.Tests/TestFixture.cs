using Microsoft.Extensions.DependencyInjection;
using PhotoWatermarkPro.Core.BatchProcessing;
using PhotoWatermarkPro.Core.BrandKit;
using PhotoWatermarkPro.Core.Export;
using PhotoWatermarkPro.Core.ImageProcessing;
using PhotoWatermarkPro.Core.LogoRendering;
using PhotoWatermarkPro.Core.Metadata;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.Projects;
using PhotoWatermarkPro.Core.Services;
using PhotoWatermarkPro.Core.TemplateEngine;
using PhotoWatermarkPro.Core.TextRendering;
using PhotoWatermarkPro.Core.WatermarkEngine;
using SkiaSharp;

namespace PhotoWatermarkPro.Tests;

public sealed class TestFixture : IDisposable
{
    public string TempRoot { get; }
    public ServiceProvider Services { get; }
    public IImageCodecService Codec => Services.GetRequiredService<IImageCodecService>();
    public IMetadataService Metadata => Services.GetRequiredService<IMetadataService>();
    public IWatermarkEngine Engine => Services.GetRequiredService<IWatermarkEngine>();
    public IExportService Export => Services.GetRequiredService<IExportService>();
    public IBatchProcessor Batch => Services.GetRequiredService<IBatchProcessor>();
    public ITemplateService Templates => Services.GetRequiredService<ITemplateService>();
    public IBrandKitService BrandKit => Services.GetRequiredService<IBrandKitService>();
    public IProjectService Projects => Services.GetRequiredService<IProjectService>();
    public IHistoryService History => Services.GetRequiredService<IHistoryService>();
    public ISettingsService Settings => Services.GetRequiredService<ISettingsService>();
    public TextWatermarkRenderer TextRenderer => Services.GetRequiredService<TextWatermarkRenderer>();
    public LogoWatermarkRenderer LogoRenderer => Services.GetRequiredService<LogoWatermarkRenderer>();

    public TestFixture()
    {
        TempRoot = Path.Combine(Path.GetTempPath(), $"pwp_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(TempRoot);
        var sc = new ServiceCollection();
        sc.AddPhotoWatermarkProCore(Path.Combine(TempRoot, "appdata"));
        Services = sc.BuildServiceProvider();
    }

    public string CreateSamplePhoto(string fileName, int width = 800, int height = 500, bool withAlpha = false)
    {
        var path = Path.Combine(TempRoot, fileName);
        using var bmp = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, withAlpha ? SKAlphaType.Unpremul : SKAlphaType.Opaque));
        using (var canvas = new SKCanvas(bmp))
        {
            if (withAlpha)
            {
                canvas.Clear(SKColors.Transparent);
                using var p = new SKPaint { Color = new SKColor(22, 108, 224, 255), IsAntialias = true };
                canvas.DrawRoundRect(new SKRect(40, 40, width - 40, height - 40), 40, 40, p);
            }
            else
            {
                using var bg = new SKPaint
                {
                    Shader = SKShader.CreateLinearGradient(
                        new SKPoint(0, 0), new SKPoint(width, height),
                        [new SKColor(18, 60, 130), new SKColor(38, 128, 198), new SKColor(12, 42, 84)],
                        SKShaderTileMode.Clamp)
                };
                canvas.DrawRect(0, 0, width, height, bg);
            }
        }

        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (ext == ".bmp")
        {
            File.WriteAllBytes(path, BmpEncoder.Encode(bmp, withAlpha));
        }
        else if (ext is ".tif" or ".tiff")
        {
            File.WriteAllBytes(path, TiffCodec.Encode(bmp, true));
        }
        else
        {
            var fmt = ext switch
            {
                ".jpg" or ".jpeg" => SKEncodedImageFormat.Jpeg,
                ".webp" => SKEncodedImageFormat.Webp,
                _ => SKEncodedImageFormat.Png
            };
            using var img = SKImage.FromBitmap(bmp);
            using var data = img.Encode(fmt, 92);
            File.WriteAllBytes(path, data.ToArray());
        }
        return path;
    }

    public string CreateTransparentLogoPng(string fileName = "logo_alpha.png", int size = 240)
    {
        var path = Path.Combine(TempRoot, fileName);
        using var bmp = new SKBitmap(new SKImageInfo(size, size, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        using (var canvas = new SKCanvas(bmp))
        {
            canvas.Clear(SKColors.Transparent);
            using var circle = new SKPaint { Color = new SKColor(255, 200, 21, 255), IsAntialias = true };
            canvas.DrawCircle(size / 2f, size / 2f, size * 0.4f, circle);
            using var inner = new SKPaint { Color = new SKColor(11, 25, 46, 255), IsAntialias = true };
            canvas.DrawCircle(size / 2f, size / 2f, size * 0.25f, inner);
        }
        using var img = SKImage.FromBitmap(bmp);
        using var data = img.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }

    public string CreateSampleSvgLogo(string fileName = "logo_vec.svg")
    {
        var path = Path.Combine(TempRoot, fileName);
        var svg = """
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 200 200">
              <circle cx="100" cy="100" r="80" fill="#0D6EFD" fill-opacity="0.95"/>
              <polygon points="100,35 145,145 55,145" fill="#FFC815"/>
            </svg>
            """;
        File.WriteAllText(path, svg);
        return path;
    }

    public static int CountDifferentPixels(SKBitmap a, SKBitmap b, int threshold = 10)
    {
        Assert.Equal(a.Width, b.Width);
        Assert.Equal(a.Height, b.Height);
        int diffs = 0;
        for (int y = 0; y < a.Height; y++)
        {
            for (int x = 0; x < a.Width; x++)
            {
                var pa = a.GetPixel(x, y);
                var pb = b.GetPixel(x, y);
                if (Math.Abs(pa.Red - pb.Red) > threshold ||
                    Math.Abs(pa.Green - pb.Green) > threshold ||
                    Math.Abs(pa.Blue - pb.Blue) > threshold ||
                    Math.Abs(pa.Alpha - pb.Alpha) > threshold)
                {
                    diffs++;
                }
            }
        }
        return diffs;
    }

    public void Dispose()
    {
        Services.Dispose();
        try { Directory.Delete(TempRoot, true); } catch { }
    }
}
