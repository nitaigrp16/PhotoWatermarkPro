using System.Text.Json;
using PhotoWatermarkPro.Core.Models;

namespace PhotoWatermarkPro.Core.Services;

public interface ISettingsService
{
    AppSettings Current { get; }
    event EventHandler<AppSettings>? SettingsChanged;
    void Load();
    void Save();
    void ResetToDefaults();
    void AddRecentFile(string filePath);
    void AddRecentProject(string projectPath);
}

public sealed class SettingsService : ISettingsService
{
    private readonly AppPaths _paths;
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public AppSettings Current { get; private set; } = AppSettings.CreateDefaults();
    public event EventHandler<AppSettings>? SettingsChanged;

    public SettingsService(AppPaths paths)
    {
        _paths = paths;
        Load();
    }

    public void Load()
    {
        try
        {
            if (File.Exists(_paths.SettingsPath))
            {
                var json = File.ReadAllText(_paths.SettingsPath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts);
                if (loaded is not null)
                {
                    Current = loaded;
                    if (string.IsNullOrWhiteSpace(Current.DefaultOutputDirectory))
                        Current.DefaultOutputDirectory = _paths.DefaultOutputDirectory;
                    return;
                }
            }
        }
        catch
        {
            // Fall back safely to defaults if settings file is corrupted.
        }

        Current = AppSettings.CreateDefaults();
        Current.DefaultOutputDirectory = _paths.DefaultOutputDirectory;
    }

    public void Save()
    {
        Directory.CreateDirectory(_paths.DataDirectory);
        var temp = _paths.SettingsPath + ".tmp";
        var json = JsonSerializer.Serialize(Current, JsonOpts);
        File.WriteAllText(temp, json);
        File.Move(temp, _paths.SettingsPath, overwrite: true);
        SettingsChanged?.Invoke(this, Current);
    }

    public void ResetToDefaults()
    {
        Current = AppSettings.CreateDefaults();
        Current.DefaultOutputDirectory = _paths.DefaultOutputDirectory;
        Save();
    }

    public void AddRecentFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return;
        Current.RecentFiles.RemoveAll(p => string.Equals(p, filePath, StringComparison.OrdinalIgnoreCase));
        Current.RecentFiles.Insert(0, filePath);
        if (Current.RecentFiles.Count > 20)
            Current.RecentFiles.RemoveRange(20, Current.RecentFiles.Count - 20);
        Save();
    }

    public void AddRecentProject(string projectPath)
    {
        if (string.IsNullOrWhiteSpace(projectPath)) return;
        Current.RecentProjects.RemoveAll(p => string.Equals(p, projectPath, StringComparison.OrdinalIgnoreCase));
        Current.RecentProjects.Insert(0, projectPath);
        if (Current.RecentProjects.Count > 15)
            Current.RecentProjects.RemoveRange(15, Current.RecentProjects.Count - 15);
        Save();
    }
}
