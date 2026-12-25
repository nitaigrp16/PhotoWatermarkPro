using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PhotoWatermarkPro.Core.BatchProcessing;
using PhotoWatermarkPro.Core.BrandKit;
using PhotoWatermarkPro.Core.Database;
using PhotoWatermarkPro.Core.Export;
using PhotoWatermarkPro.Core.ImageProcessing;
using PhotoWatermarkPro.Core.Localization;
using PhotoWatermarkPro.Core.Logging;
using PhotoWatermarkPro.Core.LogoRendering;
using PhotoWatermarkPro.Core.Metadata;
using PhotoWatermarkPro.Core.Projects;
using PhotoWatermarkPro.Core.TemplateEngine;
using PhotoWatermarkPro.Core.TextRendering;
using PhotoWatermarkPro.Core.WatermarkEngine;

namespace PhotoWatermarkPro.Core.Services;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddPhotoWatermarkProCore(this IServiceCollection services, string? customDataDirectory = null)
    {
        var paths = new AppPaths(customDataDirectory);
        services.AddSingleton(paths);
        services.AddLogging(builder =>
        {
            builder.ClearProviders();
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddProvider(new LocalFileLoggerProvider(paths.LogsDirectory));
        });

        services.AddSingleton<ISqliteDatabase, SqliteDatabase>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<ILocalizationService, LocalizationService>();
        services.AddSingleton<IFontService, FontService>();
        services.AddSingleton<IMetadataService, MetadataService>();
        services.AddSingleton<IImageCodecService, ImageCodecService>();
        services.AddSingleton<TextWatermarkRenderer>();
        services.AddSingleton<LogoWatermarkRenderer>();
        services.AddSingleton<RepeatingPatternRenderer>();
        services.AddSingleton<IWatermarkEngine, WatermarkEngine.WatermarkEngine>();
        services.AddSingleton<IHistoryService, HistoryService>();
        services.AddSingleton<IExportService, ExportService>();
        services.AddSingleton<IBatchProcessor, BatchProcessor>();
        services.AddSingleton<ITemplateService, TemplateService>();
        services.AddSingleton<IBrandKitService, BrandKitService>();
        services.AddSingleton<IProjectService, ProjectService>();

        return services;
    }
}
