namespace PhotoWatermarkPro.Core.Services;

/// <summary>
/// Resolves local privacy-first storage paths for settings, SQLite DB, logs, and templates.
/// Can be overridden with a temporary path during automated testing.
/// </summary>
public sealed class AppPaths
{
    public string DataDirectory { get; }
    public string DatabasePath => Path.Combine(DataDirectory, "photowatermarkpro.db");
    public string SettingsPath => Path.Combine(DataDirectory, "settings.json");
    public string LogsDirectory => Path.Combine(DataDirectory, "logs");
    public string TemplatesDirectory => Path.Combine(DataDirectory, "templates");
    public string BrandAssetsDirectory => Path.Combine(DataDirectory, "brand-assets");
    public string TempDirectory => Path.Combine(DataDirectory, "temp");
    public string DefaultOutputDirectory { get; }

    public AppPaths(string? customDataDirectory = null)
    {
        if (!string.IsNullOrWhiteSpace(customDataDirectory))
        {
            DataDirectory = customDataDirectory;
            DefaultOutputDirectory = Path.Combine(customDataDirectory, "output");
        }
        else
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(localAppData))
            {
                localAppData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
            }
            DataDirectory = Path.Combine(localAppData, "NitaiStudio", "PhotoWatermarkPro");

            var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            DefaultOutputDirectory = string.IsNullOrWhiteSpace(pictures)
                ? Path.Combine(DataDirectory, "Output")
                : Path.Combine(pictures, "Photo Watermark Pro");
        }

        EnsureDirectories();
    }

    public void EnsureDirectories()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(TemplatesDirectory);
        Directory.CreateDirectory(BrandAssetsDirectory);
        Directory.CreateDirectory(TempDirectory);
    }

    public string DescribeStoredData()
    {
        return $"Local App Data: {DataDirectory}\n" +
               $"• SQLite Database (history, templates, brand kit metadata): {DatabasePath}\n" +
               $"• Preferences (settings.json): {SettingsPath}\n" +
               $"• Diagnostic Logs (no image contents recorded): {LogsDirectory}\n" +
               $"• Exported/Custom Templates: {TemplatesDirectory}\n" +
               $"• Temporary atomic write staging: {TempDirectory}";
    }
}
