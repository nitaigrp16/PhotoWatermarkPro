using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PhotoWatermarkPro.Core.Database;
using PhotoWatermarkPro.Core.Services;
using PhotoWatermarkPro.Services;
using PhotoWatermarkPro.ViewModels;
using PhotoWatermarkPro.Views;

namespace PhotoWatermarkPro;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var services = new ServiceCollection();
        services.AddPhotoWatermarkProCore();

        // WPF platform services
        services.AddSingleton<IThemeService, WpfThemeService>();
        services.AddSingleton<IDialogService, WpfDialogService>();

        // ViewModels
        services.AddSingleton<WorkspaceViewModel>();
        services.AddSingleton<DashboardViewModel>();
        services.AddSingleton<BatchViewModel>();
        services.AddSingleton<TemplatesViewModel>();
        services.AddSingleton<BrandKitViewModel>();
        services.AddSingleton<HistoryViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<HelpViewModel>();
        services.AddSingleton<MainViewModel>();

        // Main window
        services.AddSingleton<MainWindow>();

        _serviceProvider = services.BuildServiceProvider();

        // Initialize SQLite schema & log unhandled crashes safely
        var logger = _serviceProvider.GetRequiredService<ILogger<App>>();
        DispatcherUnhandledException += (_, args) =>
        {
            logger.LogCritical(args.Exception, "Unhandled UI exception");
            MessageBox.Show(
                $"An unexpected error occurred:\n{args.Exception.Message}\n\nDetails were logged locally without image contents.",
                "Photo Watermark Pro",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        try
        {
            _serviceProvider.GetRequiredService<ISqliteDatabase>().Initialize();
            var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
            MainWindow = mainWindow;
            mainWindow.Show();

            // Support opening images passed via command-line arguments
            if (e.Args.Length > 0)
            {
                var vm = _serviceProvider.GetRequiredService<MainViewModel>();
                if (e.Args.Length == 1 && System.IO.File.Exists(e.Args[0]))
                {
                    if (e.Args[0].EndsWith(".pwpproj", StringComparison.OrdinalIgnoreCase))
                        vm.Workspace.LoadProjectFile(e.Args[0]);
                    else
                        vm.Workspace.LoadImageFile(e.Args[0]);
                    vm.Navigate(Core.Models.NavPage.WatermarkEditor);
                }
                else
                {
                    vm.Batch.AddPaths(e.Args);
                    vm.Navigate(Core.Models.NavPage.BatchWatermark);
                }
            }
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Startup failed");
            MessageBox.Show($"Photo Watermark Pro failed to start:\n{ex.Message}", "Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(-1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_serviceProvider is not null)
        {
            _serviceProvider.GetService<WorkspaceViewModel>()?.Dispose();
            _serviceProvider.Dispose();
        }
        base.OnExit(e);
    }
}
