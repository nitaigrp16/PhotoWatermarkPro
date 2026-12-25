using SkiaSharp;

namespace PhotoWatermarkPro.Core.Services;

public interface IFontService
{
    IReadOnlyList<string> GetInstalledFontFamilies();
    SKTypeface ResolveTypeface(string? familyName, int weight = 400, bool isBold = false, bool isItalic = false);
    bool IsFontInstalled(string familyName);
}

public sealed class FontService : IFontService
{
    private readonly Lazy<IReadOnlyList<string>> _families = new(() =>
    {
        try
        {
            return SKFontManager.Default.FontFamilies
                .Where(f => !string.IsNullOrWhiteSpace(f))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return ["DejaVu Sans", "Liberation Sans", "Segoe UI", "Arial"];
        }
    });

    public IReadOnlyList<string> GetInstalledFontFamilies() => _families.Value;

    public bool IsFontInstalled(string familyName)
    {
        if (string.IsNullOrWhiteSpace(familyName)) return false;
        return _families.Value.Contains(familyName, StringComparer.OrdinalIgnoreCase);
    }

    public SKTypeface ResolveTypeface(string? familyName, int weight = 400, bool isBold = false, bool isItalic = false)
    {
        var effectiveWeight = isBold ? Math.Max(weight, 700) : Math.Clamp(weight, 100, 900);
        var style = new SKFontStyle(
            (SKFontStyleWeight)effectiveWeight,
            SKFontStyleWidth.Normal,
            isItalic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);

        if (!string.IsNullOrWhiteSpace(familyName))
        {
            var matched = SKFontManager.Default.MatchFamily(familyName, style);
            if (matched is not null) return matched;
        }

        string[] fallbacks = ["Segoe UI", "Liberation Sans", "DejaVu Sans", "Noto Sans", "Arial"];
        foreach (var fb in fallbacks)
        {
            var tf = SKFontManager.Default.MatchFamily(fb, style);
            if (tf is not null) return tf;
        }

        return SKTypeface.Default;
    }
}
