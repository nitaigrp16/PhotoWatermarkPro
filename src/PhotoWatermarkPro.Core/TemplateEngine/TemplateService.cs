using System.Text.Json;
using Microsoft.Data.Sqlite;
using PhotoWatermarkPro.Core.Database;
using PhotoWatermarkPro.Core.Models;

namespace PhotoWatermarkPro.Core.TemplateEngine;

public interface ITemplateService
{
    IReadOnlyList<WatermarkTemplate> GetAll();
    WatermarkTemplate? GetById(string id);
    WatermarkTemplate Save(WatermarkTemplate template);
    WatermarkTemplate Duplicate(string id);
    void Delete(string id);
    string ExportToJsonFile(WatermarkTemplate template, string filePath);
    WatermarkTemplate ImportFromJsonFile(string filePath);
    (bool IsValid, string? Error) ValidateTemplate(WatermarkTemplate? template);
}

public sealed class TemplateService : ITemplateService
{
    private readonly ISqliteDatabase _db;
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public TemplateService(ISqliteDatabase db)
    {
        _db = db;
        SeedBuiltInTemplates();
    }

    public IReadOnlyList<WatermarkTemplate> GetAll()
    {
        var list = new List<WatermarkTemplate>();
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT template_json FROM templates ORDER BY is_built_in DESC, modified_utc DESC";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            var json = reader.GetString(0);
            var tpl = JsonSerializer.Deserialize<WatermarkTemplate>(json, JsonOpts);
            if (tpl is not null) list.Add(tpl);
        }
        return list;
    }

    public WatermarkTemplate? GetById(string id)
    {
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT template_json FROM templates WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        var json = cmd.ExecuteScalar() as string;
        return json is null ? null : JsonSerializer.Deserialize<WatermarkTemplate>(json, JsonOpts);
    }

    public WatermarkTemplate Save(WatermarkTemplate template)
    {
        var (ok, err) = ValidateTemplate(template);
        if (!ok) throw new InvalidDataException(err);

        if (string.IsNullOrWhiteSpace(template.Id))
            template.Id = Guid.NewGuid().ToString("N")[..12];
        template.ModifiedUtc = DateTime.UtcNow;
        template.SchemaVersion = WatermarkTemplate.CurrentSchemaVersion;

        using var conn = _db.OpenConnection();
        Upsert(conn, template);
        return template;
    }

    public WatermarkTemplate Duplicate(string id)
    {
        var existing = GetById(id) ?? throw new KeyNotFoundException($"Template '{id}' not found.");
        var copy = existing.Clone();
        copy.Id = Guid.NewGuid().ToString("N")[..12];
        copy.Name = $"{existing.Name} (Copy)";
        copy.IsBuiltIn = false;
        copy.CreatedUtc = DateTime.UtcNow;
        copy.ModifiedUtc = DateTime.UtcNow;
        return Save(copy);
    }

    public void Delete(string id)
    {
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM templates WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public string ExportToJsonFile(WatermarkTemplate template, string filePath)
    {
        var (ok, err) = ValidateTemplate(template);
        if (!ok) throw new InvalidDataException(err);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath))!);
        var json = JsonSerializer.Serialize(template, JsonOpts);
        File.WriteAllText(filePath, json);
        return filePath;
    }

    public WatermarkTemplate ImportFromJsonFile(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException("Template JSON file not found.", filePath);

        var json = File.ReadAllText(filePath);
        WatermarkTemplate? tpl;
        try
        {
            tpl = JsonSerializer.Deserialize<WatermarkTemplate>(json, JsonOpts);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"Invalid JSON template format: {ex.Message}", ex);
        }

        var (ok, err) = ValidateTemplate(tpl);
        if (!ok) throw new InvalidDataException(err);

        tpl!.Id = Guid.NewGuid().ToString("N")[..12];
        tpl.IsBuiltIn = false;
        return Save(tpl);
    }

    public (bool IsValid, string? Error) ValidateTemplate(WatermarkTemplate? template)
    {
        if (template is null)
            return (false, "Template payload is empty.");
        if (template.SchemaVersion <= 0 || template.SchemaVersion > WatermarkTemplate.CurrentSchemaVersion)
            return (false, $"Unsupported template schema version: {template.SchemaVersion}.");
        if (string.IsNullOrWhiteSpace(template.Name))
            return (false, "Template name cannot be empty.");
        if (template.Layers is null || template.Layers.Count == 0)
            return (false, "Template must contain at least one watermark layer.");

        foreach (var layer in template.Layers)
        {
            if (layer.Opacity is < 0 or > 1)
                return (false, $"Layer '{layer.Name}' opacity must be between 0 and 1.");
            if (layer.Type == WatermarkLayerType.Text && layer.FontSize is < 4 or > 800)
                return (false, $"Layer '{layer.Name}' font size must be between 4 and 800.");
            if (layer.ScalePercent is < 1 or > 100)
                return (false, $"Layer '{layer.Name}' scale must be between 1% and 100%.");
        }
        return (true, null);
    }

    private void SeedBuiltInTemplates()
    {
        using var conn = _db.OpenConnection();
        using var countCmd = conn.CreateCommand();
        countCmd.CommandText = "SELECT COUNT(*) FROM templates";
        long count = Convert.ToInt64(countCmd.ExecuteScalar());
        if (count > 0) return;

        foreach (var tpl in CreateBuiltInTemplates())
            Upsert(conn, tpl);
    }

    private static void Upsert(SqliteConnection conn, WatermarkTemplate tpl)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO templates(id, name, description, category, is_built_in, schema_version, created_utc, modified_utc, template_json)
            VALUES ($id, $name, $desc, $cat, $builtin, $ver, $created, $modified, $json)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                description = excluded.description,
                category = excluded.category,
                schema_version = excluded.schema_version,
                modified_utc = excluded.modified_utc,
                template_json = excluded.template_json;
            """;
        cmd.Parameters.AddWithValue("$id", tpl.Id);
        cmd.Parameters.AddWithValue("$name", tpl.Name);
        cmd.Parameters.AddWithValue("$desc", tpl.Description);
        cmd.Parameters.AddWithValue("$cat", tpl.Category);
        cmd.Parameters.AddWithValue("$builtin", tpl.IsBuiltIn ? 1 : 0);
        cmd.Parameters.AddWithValue("$ver", tpl.SchemaVersion);
        cmd.Parameters.AddWithValue("$created", tpl.CreatedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$modified", tpl.ModifiedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(tpl, JsonOpts));
        cmd.ExecuteNonQuery();
    }

    public static List<WatermarkTemplate> CreateBuiltInTemplates() =>
    [
        new WatermarkTemplate
        {
            Id = "builtin-photographer-sig",
            Name = "Photographer Signature",
            Description = "Elegant italic signature with subtle drop shadow for portfolios.",
            Category = "Photography",
            IsBuiltIn = true,
            Layers =
            [
                new WatermarkLayer
                {
                    Name = "Signature",
                    Type = WatermarkLayerType.Text,
                    Text = "NitaiStudio Photography",
                    FontFamily = "DejaVu Serif",
                    FontSize = 46,
                    IsItalic = true,
                    IsBold = false,
                    FontWeight = 400,
                    TextColorHex = "#FFFFFFFF",
                    Opacity = 0.85,
                    LetterSpacing = 2.0,
                    PositionPreset = PositionPreset.BottomRight,
                    MarginPercent = 4.5,
                    EnableShadow = true,
                    ShadowOffsetX = 2, ShadowOffsetY = 2, ShadowBlur = 6
                }
            ]
        },
        new WatermarkTemplate
        {
            Id = "builtin-copyright",
            Name = "Copyright Watermark",
            Description = "Clear rounded dark badge copyright label protecting commercial photos.",
            Category = "Copyright",
            IsBuiltIn = true,
            Layers =
            [
                new WatermarkLayer
                {
                    Name = "Copyright Badge",
                    Type = WatermarkLayerType.Text,
                    Text = "© 2026 NitaiStudio • All Rights Reserved",
                    FontFamily = "DejaVu Sans",
                    FontSize = 30,
                    IsBold = true,
                    FontWeight = 600,
                    TextColorHex = "#FFFFFFFF",
                    Opacity = 0.90,
                    PositionPreset = PositionPreset.BottomCenter,
                    MarginPercent = 4.0,
                    EnableBackground = true,
                    BackgroundColorHex = "#D00B192E",
                    BackgroundOpacity = 0.78,
                    BackgroundCornerRadius = 10,
                    BackgroundPaddingX = 20,
                    BackgroundPaddingY = 10,
                    EnableBorder = true,
                    BorderColorHex = "#80FFD54F",
                    BorderWidth = 1.5,
                    EnableShadow = false
                }
            ]
        },
        new WatermarkTemplate
        {
            Id = "builtin-business-logo",
            Name = "Business Logo",
            Description = "Top-right logo placement paired with a crisp URL line at bottom right.",
            Category = "Branding",
            IsBuiltIn = true,
            Layers =
            [
                new WatermarkLayer
                {
                    Name = "Brand Logo",
                    Type = WatermarkLayerType.Logo,
                    ScalePercent = 18,
                    Opacity = 0.90,
                    PositionPreset = PositionPreset.TopRight,
                    MarginPercent = 4.0,
                    EnableShadow = true,
                    ZIndex = 0
                },
                new WatermarkLayer
                {
                    Name = "Brand URL",
                    Type = WatermarkLayerType.Text,
                    Text = "www.nitaistudio.org",
                    FontFamily = "DejaVu Sans",
                    FontSize = 26,
                    TextColorHex = "#FFFFD54F",
                    Opacity = 0.88,
                    PositionPreset = PositionPreset.BottomRight,
                    MarginPercent = 4.0,
                    EnableStroke = true,
                    StrokeColorHex = "#CC000000",
                    StrokeWidth = 1.5,
                    ZIndex = 1
                }
            ]
        },
        new WatermarkTemplate
        {
            Id = "builtin-product-photo",
            Name = "Product Photography",
            Description = "Clean e-commerce watermark label ideal for marketplaces and catalogs.",
            Category = "E-Commerce",
            IsBuiltIn = true,
            Layers =
            [
                new WatermarkLayer
                {
                    Name = "Store Stamp",
                    Type = WatermarkLayerType.Text,
                    Text = "OFFICIAL STORE • NITAISTUDIO",
                    FontFamily = "DejaVu Sans",
                    FontSize = 28,
                    IsBold = true,
                    LetterSpacing = 1.8,
                    TextColorHex = "#FFFFFFFF",
                    Opacity = 0.85,
                    PositionPreset = PositionPreset.TopLeft,
                    MarginPercent = 3.5,
                    EnableBackground = true,
                    BackgroundColorHex = "#CC0F172A",
                    BackgroundCornerRadius = 6,
                    BackgroundPaddingX = 16,
                    BackgroundPaddingY = 8,
                    EnableShadow = false
                }
            ]
        },
        new WatermarkTemplate
        {
            Id = "builtin-social-media",
            Name = "Social Media Branding",
            Description = "Bold gradient handle centered near the bottom for Instagram and Reels.",
            Category = "Social Media",
            IsBuiltIn = true,
            Layers =
            [
                new WatermarkLayer
                {
                    Name = "Social Handle",
                    Type = WatermarkLayerType.Text,
                    Text = "@NitaiStudio",
                    FontFamily = "DejaVu Sans",
                    FontSize = 50,
                    IsBold = true,
                    UseGradient = true,
                    GradientStartHex = "#FFFFFFFF",
                    GradientEndHex = "#FFFFD54F",
                    GradientAngleDegrees = 15,
                    Opacity = 0.92,
                    PositionPreset = PositionPreset.BottomCenter,
                    MarginPercent = 6.0,
                    EnableStroke = true,
                    StrokeColorHex = "#AA0B192E",
                    StrokeWidth = 2.0,
                    EnableShadow = true
                }
            ]
        },
        new WatermarkTemplate
        {
            Id = "builtin-repeating-copyright",
            Name = "Repeating Copyright Pattern",
            Description = "Diagonal tiled watermark protecting proofs and client previews.",
            Category = "Protection",
            IsBuiltIn = true,
            Layers =
            [
                new WatermarkLayer
                {
                    Name = "Proof Tile Grid",
                    Type = WatermarkLayerType.Text,
                    Text = "© NITAISTUDIO PROOF",
                    FontFamily = "DejaVu Sans",
                    FontSize = 34,
                    IsBold = true,
                    LetterSpacing = 2.0,
                    TextColorHex = "#FFFFFFFF",
                    Opacity = 0.24,
                    PatternMode = RepeatingPatternMode.Diagonal,
                    PatternAngleDegrees = -30,
                    TileSpacingX = 24,
                    TileSpacingY = 20,
                    PatternDensity = 1.0,
                    PatternOffsetX = 0.5,
                    EnableShadow = false
                }
            ]
        },
        new WatermarkTemplate
        {
            Id = "builtin-minimal-corner",
            Name = "Minimal Corner Logo",
            Description = "Subtle bottom-left emblem watermark preserving photo aesthetics.",
            Category = "Minimal",
            IsBuiltIn = true,
            Layers =
            [
                new WatermarkLayer
                {
                    Name = "Corner Mark",
                    Type = WatermarkLayerType.Text,
                    Text = "NS",
                    FontFamily = "DejaVu Sans",
                    FontSize = 40,
                    IsBold = true,
                    TextColorHex = "#FFFFFFFF",
                    Opacity = 0.72,
                    PositionPreset = PositionPreset.BottomLeft,
                    MarginPercent = 3.5,
                    EnableBackground = true,
                    BackgroundColorHex = "#880F172A",
                    BackgroundOpacity = 0.65,
                    BackgroundCornerRadius = 18,
                    BackgroundPaddingX = 16,
                    BackgroundPaddingY = 10,
                    EnableShadow = false
                }
            ]
        }
    ];
}
