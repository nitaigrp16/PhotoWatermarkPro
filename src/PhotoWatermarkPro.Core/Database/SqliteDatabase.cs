using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using PhotoWatermarkPro.Core.Services;

namespace PhotoWatermarkPro.Core.Database;

public interface ISqliteDatabase
{
    string DatabasePath { get; }
    SqliteConnection OpenConnection();
    void Initialize();
}

/// <summary>
/// Manages local SQLite schema for processing history, templates, Brand Kit metadata,
/// recent projects/files, and batch statistics. Image binaries are never stored in SQLite.
/// </summary>
public sealed class SqliteDatabase : ISqliteDatabase
{
    private readonly string _connectionString;
    private readonly ILogger<SqliteDatabase> _logger;
    private readonly object _initLock = new();
    private bool _initialized;

    public string DatabasePath { get; }

    public SqliteDatabase(AppPaths paths, ILogger<SqliteDatabase> logger)
    {
        DatabasePath = paths.DatabasePath;
        _logger = logger;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();
    }

    public SqliteConnection OpenConnection()
    {
        Initialize();
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA busy_timeout=5000; PRAGMA foreign_keys=ON;";
        pragma.ExecuteNonQuery();
        return conn;
    }

    public void Initialize()
    {
        if (_initialized) return;
        lock (_initLock)
        {
            if (_initialized) return;
            Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);

            using var conn = new SqliteConnection(_connectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                PRAGMA journal_mode=WAL;

                CREATE TABLE IF NOT EXISTS processing_history (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    processed_utc TEXT NOT NULL,
                    source_path TEXT NOT NULL,
                    source_file_name TEXT NOT NULL,
                    output_path TEXT NOT NULL,
                    output_file_name TEXT NOT NULL,
                    watermark_type TEXT NOT NULL,
                    template_name TEXT NOT NULL,
                    output_format TEXT NOT NULL,
                    width INTEGER NOT NULL,
                    height INTEGER NOT NULL,
                    output_size_bytes INTEGER NOT NULL,
                    status TEXT NOT NULL,
                    error_message TEXT NOT NULL DEFAULT '',
                    watermark_count INTEGER NOT NULL DEFAULT 1,
                    config_snapshot_json TEXT NOT NULL DEFAULT ''
                );

                CREATE INDEX IF NOT EXISTS idx_history_date ON processing_history(processed_utc DESC);
                CREATE INDEX IF NOT EXISTS idx_history_status ON processing_history(status);

                CREATE TABLE IF NOT EXISTS templates (
                    id TEXT PRIMARY KEY,
                    name TEXT NOT NULL,
                    description TEXT NOT NULL DEFAULT '',
                    category TEXT NOT NULL DEFAULT 'Custom',
                    is_built_in INTEGER NOT NULL DEFAULT 0,
                    schema_version INTEGER NOT NULL DEFAULT 1,
                    created_utc TEXT NOT NULL,
                    modified_utc TEXT NOT NULL,
                    template_json TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS brand_assets (
                    id TEXT PRIMARY KEY,
                    name TEXT NOT NULL,
                    asset_type INTEGER NOT NULL,
                    category TEXT NOT NULL DEFAULT 'General',
                    file_path TEXT NOT NULL DEFAULT '',
                    text_value TEXT NOT NULL DEFAULT '',
                    color_hex TEXT NOT NULL DEFAULT '#FF1976D2',
                    font_family TEXT NOT NULL DEFAULT 'DejaVu Sans',
                    default_opacity REAL NOT NULL DEFAULT 0.85,
                    default_position INTEGER NOT NULL DEFAULT 8,
                    config_json TEXT NOT NULL DEFAULT '',
                    notes TEXT NOT NULL DEFAULT '',
                    created_utc TEXT NOT NULL,
                    modified_utc TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS app_metrics (
                    metric_key TEXT PRIMARY KEY,
                    metric_value INTEGER NOT NULL DEFAULT 0
                );

                INSERT OR IGNORE INTO app_metrics(metric_key, metric_value) VALUES ('batch_runs', 0);

                CREATE TABLE IF NOT EXISTS app_kv (
                    key TEXT PRIMARY KEY,
                    value TEXT NOT NULL
                );
                """;
            cmd.ExecuteNonQuery();
            _initialized = true;
            _logger.LogInformation("SQLite database initialized at {DbPath}", DatabasePath);
        }
    }
}
