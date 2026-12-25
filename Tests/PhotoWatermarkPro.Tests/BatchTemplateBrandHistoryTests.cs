using PhotoWatermarkPro.Core.Export;
using PhotoWatermarkPro.Core.History;
using PhotoWatermarkPro.Core.Models;
using PhotoWatermarkPro.Core.Projects;

namespace PhotoWatermarkPro.Tests;

public class BatchTemplateBrandHistoryTests
{
    [Fact]
    public async Task BatchProcessor_HandlesMultipleFilesConflictsFailuresAndRetry()
    {
        using var fx = new TestFixture();
        var outDir = Path.Combine(fx.TempRoot, "batch_out");
        Directory.CreateDirectory(outDir);

        var p1 = fx.CreateSamplePhoto("photo_a.png", 500, 350);
        var p2 = fx.CreateSamplePhoto("photo_b.jpg", 600, 400);
        var bad = Path.Combine(fx.TempRoot, "corrupt_c.png");
        await File.WriteAllTextAsync(bad, "not an image");

        var items = new List<BatchItem>
        {
            new() { SourcePath = p1, Index = 1 },
            new() { SourcePath = p2, Index = 2 },
            new() { SourcePath = bad, Index = 3 }
        };

        var settings = new ExportSettings
        {
            OutputFormat = ExportImageFormat.Png,
            OutputDirectory = outDir,
            FilenameTemplate = "pwp_{name}_{seq:000}",
            ConflictResolution = ConflictResolution.AutoRename,
            MetadataPolicy = MetadataPolicy.RemoveGpsOnly
        };

        var report = await fx.Batch.ProcessAsync(items, [WatermarkLayer.CreateDefaultText("© Batch")], settings, maxConcurrency: 2);
        Assert.Equal(3, report.Total);
        Assert.Equal(2, report.Completed);
        Assert.Equal(1, report.Failed); // never silently skips failures!

        // Verify Skip conflict policy on re-run of existing outputs
        items[0].Status = BatchItemStatus.Pending;
        settings.FilenameTemplate = "{name}_wm";
        settings.ConflictResolution = ConflictResolution.Skip;
        var firstOut = await fx.Export.ExportSingleAsync(p1, [WatermarkLayer.CreateDefaultText("©")], settings);
        Assert.True(firstOut.Success && !firstOut.Skipped);
        var secondOut = await fx.Export.ExportSingleAsync(p1, [WatermarkLayer.CreateDefaultText("©")], settings);
        Assert.True(secondOut.Success && secondOut.Skipped);

        // Verify SQLite recorded history and dashboard stats reflect real exports
        var stats = fx.History.GetDashboardStats();
        Assert.True(stats.TotalImagesProcessed >= 3);
        Assert.True(stats.FailedOperations >= 1);
    }

    [Fact]
    public async Task BatchProcessor_SupportsCancellation()
    {
        using var fx = new TestFixture();
        var items = Enumerable.Range(1, 10)
            .Select(i => new BatchItem { SourcePath = fx.CreateSamplePhoto($"c_{i}.png", 600, 400), Index = i })
            .ToList();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var report = await fx.Batch.ProcessAsync(
            items,
            [WatermarkLayer.CreateDefaultText("CANCEL")],
            new ExportSettings { OutputDirectory = Path.Combine(fx.TempRoot, "cancel_out") },
            cancellationToken: cts.Token);

        Assert.Equal(0, report.Completed);
    }

    [Fact]
    public void FilenameTemplateService_NeverOverwritesSourceByDefault()
    {
        using var fx = new TestFixture();
        var src = fx.CreateSamplePhoto("original.png", 100, 100);
        var settings = new ExportSettings
        {
            FilenameTemplate = "{name}",
            Prefix = "",
            Suffix = ""
        };
        var baseName = FilenameTemplateService.BuildBaseName(src, settings, 1, "png", 100, 100);
        var resolved = FilenameTemplateService.ResolveOutputPath(src, Path.GetDirectoryName(src)!, baseName, ".png", ConflictResolution.AutoRename);
        Assert.NotEqual(Path.GetFullPath(src), Path.GetFullPath(resolved.FullPath));
    }

    [Fact]
    public void Templates_BuiltInsCrudJsonImportExportAndValidation()
    {
        using var fx = new TestFixture();
        var builtIns = fx.Templates.GetAll();
        Assert.True(builtIns.Count >= 7);

        var custom = new WatermarkTemplate
        {
            Name = "My Test Template",
            Category = "Studio",
            Layers = [WatermarkLayer.CreateDefaultText("Studio Mark")]
        };
        fx.Templates.Save(custom);
        var dup = fx.Templates.Duplicate(custom.Id);
        Assert.Contains("Copy", dup.Name);

        var jsonPath = Path.Combine(fx.TempRoot, "tpl.json");
        fx.Templates.ExportToJsonFile(custom, jsonPath);
        var imported = fx.Templates.ImportFromJsonFile(jsonPath);
        Assert.Equal("My Test Template", imported.Name);
        Assert.False(imported.IsBuiltIn);

        var badPath = Path.Combine(fx.TempRoot, "bad_tpl.json");
        File.WriteAllText(badPath, "{\"SchemaVersion\": 99, \"Name\": \"Bad\", \"Layers\": []}");
        Assert.Throws<InvalidDataException>(() => fx.Templates.ImportFromJsonFile(badPath));
    }

    [Fact]
    public void BrandKit_ProjectSaveLoadAndMissingFilesRecovery()
    {
        using var fx = new TestFixture();
        var asset = fx.BrandKit.Save(new BrandAsset
        {
            Name = "Studio Signature",
            AssetType = BrandAssetType.TextSignature,
            TextValue = "© NitaiStudio"
        });
        Assert.Contains(fx.BrandKit.GetAll(), a => a.Id == asset.Id);

        var projPath = Path.Combine(fx.TempRoot, "test.pwpproj");
        var missingImg = Path.Combine(fx.TempRoot, "does_not_exist.png");
        fx.Projects.Save(new WatermarkProject
        {
            Name = "Test Project",
            ActiveImagePath = missingImg,
            SourceImagePaths = [missingImg],
            Layers = [WatermarkLayer.CreateDefaultText("Project Mark")]
        }, projPath);

        var loaded = fx.Projects.Load(projPath);
        Assert.Equal("Test Project", loaded.Name);
        Assert.Contains(missingImg, loaded.MissingFiles);
    }

    [Fact]
    public void UndoRedo_SettingsPersistenceAndHistoryFiltersWork()
    {
        using var fx = new TestFixture();
        var undo = new UndoRedoManager<List<string>>(maxEntries: 10);
        undo.Initialize(["A"]);
        undo.Record(["A", "B"]);
        undo.Record(["A", "B", "C"]);
        Assert.True(undo.TryUndo(out var s1) && s1!.Count == 2);
        Assert.True(undo.TryUndo(out var s2) && s2!.Count == 1);
        Assert.True(undo.TryRedo(out var s3) && s3!.Count == 2);

        fx.Settings.Current.DefaultJpegQuality = 77;
        fx.Settings.Current.Theme = ThemeMode.Light;
        fx.Settings.Save();
        fx.Settings.Load();
        Assert.Equal(77, fx.Settings.Current.DefaultJpegQuality);
        Assert.Equal(ThemeMode.Light, fx.Settings.Current.Theme);

        fx.History.AddRecord(new HistoryRecord { SourceFileName = "sunset.jpg", OutputFileName = "sunset_wm.png", WatermarkType = "Text", TemplateName = "Copyright", OutputFormat = "PNG", Status = "Completed", WatermarkCount = 1 });
        fx.History.AddRecord(new HistoryRecord { SourceFileName = "bad.jpg", OutputFileName = "—", WatermarkType = "—", TemplateName = "Custom", OutputFormat = "JPG", Status = "Failed", WatermarkCount = 0 });
        Assert.Single(fx.History.Query(search: "sunset", status: "Completed"));
        Assert.Single(fx.History.Query(status: "Failed"));
        fx.History.ClearAll();
        Assert.Empty(fx.History.Query());
    }
}
