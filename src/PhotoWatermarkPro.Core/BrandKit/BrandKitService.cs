using Microsoft.Data.Sqlite;
using PhotoWatermarkPro.Core.Database;
using PhotoWatermarkPro.Core.Models;

namespace PhotoWatermarkPro.Core.BrandKit;

public interface IBrandKitService
{
    IReadOnlyList<BrandAsset> GetAll(BrandAssetType? filterType = null);
    BrandAsset Save(BrandAsset asset);
    void Delete(string id);
}

/// <summary>
/// Manages saved Brand Kit logos, signatures, brand colors, fonts, and watermark presets.
/// Stores file references rather than duplicating large binaries in SQLite.
/// </summary>
public sealed class BrandKitService : IBrandKitService
{
    private readonly ISqliteDatabase _db;

    public BrandKitService(ISqliteDatabase db)
    {
        _db = db;
        SeedDefaults();
    }

    public IReadOnlyList<BrandAsset> GetAll(BrandAssetType? filterType = null)
    {
        var list = new List<BrandAsset>();
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        if (filterType.HasValue)
        {
            cmd.CommandText = "SELECT id, name, asset_type, category, file_path, text_value, color_hex, font_family, default_opacity, default_position, config_json, notes, created_utc, modified_utc FROM brand_assets WHERE asset_type = $type ORDER BY modified_utc DESC";
            cmd.Parameters.AddWithValue("$type", (int)filterType.Value);
        }
        else
        {
            cmd.CommandText = "SELECT id, name, asset_type, category, file_path, text_value, color_hex, font_family, default_opacity, default_position, config_json, notes, created_utc, modified_utc FROM brand_assets ORDER BY asset_type ASC, modified_utc DESC";
        }

        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new BrandAsset
            {
                Id = r.GetString(0),
                Name = r.GetString(1),
                AssetType = (BrandAssetType)r.GetInt32(2),
                Category = r.GetString(3),
                FilePath = r.GetString(4),
                TextValue = r.GetString(5),
                ColorHex = r.GetString(6),
                FontFamily = r.GetString(7),
                DefaultOpacity = r.GetDouble(8),
                DefaultPosition = (PositionPreset)r.GetInt32(9),
                ConfigJson = r.GetString(10),
                Notes = r.GetString(11),
                CreatedUtc = DateTime.TryParse(r.GetString(12), out var c) ? c : DateTime.UtcNow,
                ModifiedUtc = DateTime.TryParse(r.GetString(13), out var m) ? m : DateTime.UtcNow
            });
        }
        return list;
    }

    public BrandAsset Save(BrandAsset asset)
    {
        if (string.IsNullOrWhiteSpace(asset.Name))
            throw new ArgumentException("Brand asset name cannot be empty.");
        if (string.IsNullOrWhiteSpace(asset.Id))
            asset.Id = Guid.NewGuid().ToString("N")[..12];
        asset.ModifiedUtc = DateTime.UtcNow;

        using var conn = _db.OpenConnection();
        Upsert(conn, asset);
        return asset;
    }

    public void Delete(string id)
    {
        using var conn = _db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM brand_assets WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    private void SeedDefaults()
    {
        using var conn = _db.OpenConnection();
        using var cntCmd = conn.CreateCommand();
        cntCmd.CommandText = "SELECT COUNT(*) FROM brand_assets";
        if (Convert.ToInt64(cntCmd.ExecuteScalar()) > 0) return;

        BrandAsset[] defaults =
        [
            new() { Id = "brand-sig-nitai", Name = "NitaiStudio Copyright", AssetType = BrandAssetType.TextSignature, Category = "Copyright", TextValue = "© NitaiStudio • www.nitaistudio.org", ColorHex = "#FFFFFFFF", DefaultOpacity = 0.85, DefaultPosition = PositionPreset.BottomRight },
            new() { Id = "brand-color-blue", Name = "NitaiStudio Royal Blue", AssetType = BrandAssetType.BrandColor, Category = "Palette", ColorHex = "#FF0D6EFD" },
            new() { Id = "brand-color-gold", Name = "NitaiStudio Protection Gold", AssetType = BrandAssetType.BrandColor, Category = "Palette", ColorHex = "#FFFFC815" },
            new() { Id = "brand-font-sans", Name = "Clean Studio Sans", AssetType = BrandAssetType.BrandFont, Category = "Typography", FontFamily = "Segoe UI", TextValue = "Segoe UI" }
        ];

        foreach (var item in defaults)
            Upsert(conn, item);
    }

    private static void Upsert(SqliteConnection conn, BrandAsset a)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO brand_assets(id, name, asset_type, category, file_path, text_value, color_hex, font_family, default_opacity, default_position, config_json, notes, created_utc, modified_utc)
            VALUES ($id, $name, $type, $cat, $path, $txt, $col, $font, $op, $pos, $cfg, $notes, $created, $modified)
            ON CONFLICT(id) DO UPDATE SET
                name = excluded.name,
                asset_type = excluded.asset_type,
                category = excluded.category,
                file_path = excluded.file_path,
                text_value = excluded.text_value,
                color_hex = excluded.color_hex,
                font_family = excluded.font_family,
                default_opacity = excluded.default_opacity,
                default_position = excluded.default_position,
                config_json = excluded.config_json,
                notes = excluded.notes,
                modified_utc = excluded.modified_utc;
            """;
        cmd.Parameters.AddWithValue("$id", a.Id);
        cmd.Parameters.AddWithValue("$name", a.Name);
        cmd.Parameters.AddWithValue("$type", (int)a.AssetType);
        cmd.Parameters.AddWithValue("$cat", a.Category);
        cmd.Parameters.AddWithValue("$path", a.FilePath);
        cmd.Parameters.AddWithValue("$txt", a.TextValue);
        cmd.Parameters.AddWithValue("$col", a.ColorHex);
        cmd.Parameters.AddWithValue("$font", a.FontFamily);
        cmd.Parameters.AddWithValue("$op", a.DefaultOpacity);
        cmd.Parameters.AddWithValue("$pos", (int)a.DefaultPosition);
        cmd.Parameters.AddWithValue("$cfg", a.ConfigJson);
        cmd.Parameters.AddWithValue("$notes", a.Notes);
        cmd.Parameters.AddWithValue("$created", a.CreatedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$modified", a.ModifiedUtc.ToString("O"));
        cmd.ExecuteNonQuery();
    }
}
