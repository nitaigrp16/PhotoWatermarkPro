using System.Windows;
using Microsoft.Win32;
using PhotoWatermarkPro.Core.Models;
using ThemeMode = PhotoWatermarkPro.Core.Models.ThemeMode;

namespace PhotoWatermarkPro.Services;

public interface IThemeService
{
    ThemeMode CurrentMode { get; }
    void ApplyTheme(ThemeMode mode);
}

public sealed class WpfThemeService : IThemeService
{
    private static readonly Uri DarkUri = new("pack://application:,,,/Themes/DarkTheme.xaml", UriKind.Absolute);
    private static readonly Uri LightUri = new("pack://application:,,,/Themes/LightTheme.xaml", UriKind.Absolute);

    public ThemeMode CurrentMode { get; private set; } = ThemeMode.Dark;

    public void ApplyTheme(ThemeMode mode)
    {
        CurrentMode = mode;
        var resolved = mode == ThemeMode.System ? DetectSystemTheme() : mode;
        var uri = resolved == ThemeMode.Light ? LightUri : DarkUri;

        var app = Application.Current;
        if (app is null) return;

        var merged = app.Resources.MergedDictionaries;
        var existing = merged.FirstOrDefault(d =>
            d.Source is not null &&
            (d.Source.OriginalString.Contains("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
             d.Source.OriginalString.Contains("LightTheme.xaml", StringComparison.OrdinalIgnoreCase)));

        var dict = new ResourceDictionary { Source = uri };
        if (existing is not null)
        {
            int idx = merged.IndexOf(existing);
            merged[idx] = dict;
        }
        else
        {
            merged.Insert(0, dict);
        }
    }

    private static ThemeMode DetectSystemTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var val = key?.GetValue("AppsUseLightTheme");
            if (val is int i)
                return i == 1 ? ThemeMode.Light : ThemeMode.Dark;
        }
        catch { }
        return ThemeMode.Dark;
    }
}
