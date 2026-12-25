using PhotoWatermarkPro.Core.Metadata;
using PhotoWatermarkPro.Core.Models;

namespace PhotoWatermarkPro.Tests;

public class ImageCodecAndEditingTests
{
    [Theory]
    [InlineData(ExportImageFormat.Jpeg, ".jpg")]
    [InlineData(ExportImageFormat.Png, ".png")]
    [InlineData(ExportImageFormat.WebP, ".webp")]
    [InlineData(ExportImageFormat.Bmp, ".bmp")]
    [InlineData(ExportImageFormat.Tiff, ".tiff")]
    public async Task Export_ProducesRealDecodableImagesInAllFormats(ExportImageFormat fmt, string expectedExt)
    {
        using var fx = new TestFixture();
        var src = fx.CreateSamplePhoto("input.png", 640, 420);
        var settings = new ExportSettings
        {
            OutputFormat = fmt,
            OutputDirectory = Path.Combine(fx.TempRoot, $"exp_{fmt}"),
            JpegQuality = 90,
            WebPQuality = 88,
            MetadataPolicy = MetadataPolicy.RemoveAll
        };

        var res = await fx.Export.ExportSingleAsync(src, [WatermarkLayer.CreateDefaultText("TEST")], settings);
        Assert.True(res.Success, res.ErrorMessage);
        Assert.Equal(expectedExt, Path.GetExtension(res.OutputPath).ToLowerInvariant());
        Assert.True(new FileInfo(res.OutputPath).Length > 100);

        using var decoded = fx.Codec.LoadImageNormalized(res.OutputPath);
        Assert.Equal(640, decoded.Width);
        Assert.Equal(420, decoded.Height);
    }

    [Fact]
    public async Task Export_RefusesSilentTransparencyFlattenToJpeg()
    {
        using var fx = new TestFixture();
        var src = fx.CreateSamplePhoto("transparent.png", 400, 300, withAlpha: true);
        var settings = new ExportSettings
        {
            OutputFormat = ExportImageFormat.Jpeg,
            AllowTransparencyFlatten = false,
            OutputDirectory = Path.Combine(fx.TempRoot, "flat_check")
        };

        var res = await fx.Export.ExportSingleAsync(src, [], settings);
        Assert.False(res.Success);
        Assert.Contains("transparent", res.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Adjustments_CropRotateFlipResizeAndToneWork()
    {
        using var fx = new TestFixture();
        var src = fx.CreateSamplePhoto("adj.png", 800, 600);
        using var bmp = fx.Codec.LoadImageNormalized(src);

        var adj = new ImageAdjustments
        {
            EnableCrop = true,
            CropLeft = 0.1,
            CropTop = 0.1,
            CropWidth = 0.8,
            CropHeight = 0.8,
            RotateDegrees = 90,
            FlipHorizontal = true,
            ResizeMode = ResizeMode.ByWidth,
            TargetWidth = 320,
            MaintainAspectRatio = true,
            Brightness = 15,
            Contrast = 20,
            Saturation = -30
        };

        using var adjusted = fx.Codec.ApplyAdjustments(bmp, adj);
        Assert.Equal(320, adjusted.Width);
        Assert.True(adjusted.Height > 300); // 90 deg rotated 640x480 -> 480x640 -> width 320 => height ~427
    }

    [Fact]
    public void Metadata_GpsScrubbingClearsGpsIfdPointer()
    {
        // Construct minimal little-endian TIFF/EXIF header containing Orientation=6 and GPS pointer tag 0x8825
        byte[] tiff = new byte[64];
        tiff[0] = (byte)'I'; tiff[1] = (byte)'I';
        tiff[2] = 42; tiff[3] = 0;
        tiff[4] = 8; // IFD0 offset = 8
        // IFD0 entry count = 2
        tiff[8] = 2; tiff[9] = 0;
        // Entry 0: Orientation (0x0112), SHORT(3), count=1, value=6
        tiff[10] = 0x12; tiff[11] = 0x01;
        tiff[12] = 3; tiff[14] = 1; tiff[18] = 6;
        // Entry 1: GPSInfoIFDPointer (0x8825), LONG(4), count=1, offset=40
        tiff[22] = 0x25; tiff[23] = 0x88;
        tiff[24] = 4; tiff[26] = 1; tiff[30] = 40;
        // GPS IFD at offset 40 with 1 dummy entry
        tiff[40] = 1; tiff[42] = 0x02; tiff[44] = 5; tiff[46] = 3; tiff[50] = 99;

        BinaryMetadataProcessor.ScrubGpsFromTiff(tiff);
        BinaryMetadataProcessor.SetTiffOrientation(tiff, 1);

        // Orientation reset to 1
        Assert.Equal(1, tiff[18]);
        // GPS pointer tag and GPS IFD completely zeroed
        Assert.All(tiff.AsSpan(22, 12).ToArray(), b => Assert.Equal(0, b));
        Assert.All(tiff.AsSpan(40, 14).ToArray(), b => Assert.Equal(0, b));
    }

    [Fact]
    public async Task CorruptedFile_ReturnsClearErrorWithoutCrashing()
    {
        using var fx = new TestFixture();
        var corrupt = Path.Combine(fx.TempRoot, "broken.jpg");
        await File.WriteAllBytesAsync(corrupt, [0xFF, 0xD8, 0xFF, 0x00, 0x01, 0x02]);

        var res = await fx.Export.ExportSingleAsync(corrupt, [], new ExportSettings { OutputDirectory = Path.Combine(fx.TempRoot, "err") });
        Assert.False(res.Success);
        Assert.False(string.IsNullOrWhiteSpace(res.ErrorMessage));
    }
}
