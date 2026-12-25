using System.Reflection;
using System.Text.Json;

namespace PhotoWatermarkPro.Core.Localization;

public sealed record LanguageOption(string Code, string DisplayName, string NativeName);

public interface ILocalizationService
{
    string CurrentLanguage { get; }
    IReadOnlyList<LanguageOption> SupportedLanguages { get; }
    event EventHandler? LanguageChanged;
    void SetLanguage(string languageCode);
    string GetString(string key, string? fallback = null);
    string this[string key] { get; }
}

public sealed class LocalizationService : ILocalizationService
{
    private readonly Dictionary<string, string> _english = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _current = new(StringComparer.OrdinalIgnoreCase);

    public string CurrentLanguage { get; private set; } = "en";
    public event EventHandler? LanguageChanged;

    public IReadOnlyList<LanguageOption> SupportedLanguages { get; } =
    [
        new("en", "English", "English"),
        new("bn", "Bengali", "বাংলা"),
        new("hi", "Hindi", "हिन्दी"),
        new("de", "German", "Deutsch"),
        new("fr", "French", "Français"),
        new("es", "Spanish", "Español")
    ];

    public LocalizationService()
    {
        LoadResource("en", _english);
        _current = new Dictionary<string, string>(_english, StringComparer.OrdinalIgnoreCase);
    }

    public string this[string key] => GetString(key);

    public void SetLanguage(string languageCode)
    {
        var normalized = string.IsNullOrWhiteSpace(languageCode) ? "en" : languageCode.Trim().ToLowerInvariant();
        if (!SupportedLanguages.Any(l => l.Code == normalized))
            normalized = "en";

        var merged = new Dictionary<string, string>(_english, StringComparer.OrdinalIgnoreCase);
        if (normalized != "en")
        {
            var overlay = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            LoadResource(normalized, overlay);
            foreach (var kv in overlay)
                merged[kv.Key] = kv.Value;
        }

        _current = merged;
        CurrentLanguage = normalized;
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public string GetString(string key, string? fallback = null)
    {
        if (_current.TryGetValue(key, out var val) && !string.IsNullOrEmpty(val))
            return val;
        if (_english.TryGetValue(key, out var enVal) && !string.IsNullOrEmpty(enVal))
            return enVal;
        return fallback ?? key;
    }

    private static void LoadResource(string code, Dictionary<string, string> target)
    {
        var asm = Assembly.GetExecutingAssembly();
        var resourceName = asm.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith($".Strings.{code}.json", StringComparison.OrdinalIgnoreCase));
        if (resourceName is null) return;

        using var stream = asm.GetManifestResourceStream(resourceName);
        if (stream is null) return;
        var map = JsonSerializer.Deserialize<Dictionary<string, string>>(stream);
        if (map is null) return;
        foreach (var kv in map)
            target[kv.Key] = kv.Value;
    }
}
