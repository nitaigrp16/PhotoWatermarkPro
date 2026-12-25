using PhotoWatermarkPro.Core.Database;
using PhotoWatermarkPro.Core.Models;

namespace PhotoWatermarkPro.Core.Services;

public interface IHistoryService
{
    long AddRecord(HistoryRecord record);
    IReadOnlyList<HistoryRecord> Query(string? search = null, DateTime? fromUtc = null, DateTime? toUtc = null, string? status = null, int limit = 500);
    void DeleteRecords(IEnumerable<long> ids);
    void ClearAll();
    void IncrementBatchRuns();
    DashboardStats GetDashboardStats();
}

public sealed class HistoryService(ISqliteDatabase db) : IHistoryService
{
    public long AddRecord(HistoryRecord record)
    {
        using var conn = db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO processing_history(
                processed_utc, source_path, source_file_name, output_path, output_file_name,
                watermark_type, template_name, output_format, width, height, output_size_bytes,
                status, error_message, watermark_count, config_snapshot_json)
            VALUES (
                $dt, $sp, $sfn, $op, $ofn,
                $wt, $tn, $fmt, $w, $h, $bytes,
                $st, $err, $wc, $cfg);
            SELECT last_insert_rowid();
            """;
        cmd.Parameters.AddWithValue("$dt", record.ProcessedUtc.ToString("O"));
        cmd.Parameters.AddWithValue("$sp", record.SourcePath);
        cmd.Parameters.AddWithValue("$sfn", record.SourceFileName);
        cmd.Parameters.AddWithValue("$op", record.OutputPath);
        cmd.Parameters.AddWithValue("$ofn", record.OutputFileName);
        cmd.Parameters.AddWithValue("$wt", record.WatermarkType);
        cmd.Parameters.AddWithValue("$tn", record.TemplateName);
        cmd.Parameters.AddWithValue("$fmt", record.OutputFormat);
        cmd.Parameters.AddWithValue("$w", record.Width);
        cmd.Parameters.AddWithValue("$h", record.Height);
        cmd.Parameters.AddWithValue("$bytes", record.OutputSizeBytes);
        cmd.Parameters.AddWithValue("$st", record.Status);
        cmd.Parameters.AddWithValue("$err", record.ErrorMessage);
        cmd.Parameters.AddWithValue("$wc", record.WatermarkCount);
        cmd.Parameters.AddWithValue("$cfg", record.ConfigSnapshotJson);
        return Convert.ToInt64(cmd.ExecuteScalar());
    }

    public IReadOnlyList<HistoryRecord> Query(string? search = null, DateTime? fromUtc = null, DateTime? toUtc = null, string? status = null, int limit = 500)
    {
        var list = new List<HistoryRecord>();
        using var conn = db.OpenConnection();
        using var cmd = conn.CreateCommand();

        var clauses = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
        {
            clauses.Add("(source_file_name LIKE $q OR output_file_name LIKE $q OR template_name LIKE $q OR watermark_type LIKE $q)");
            cmd.Parameters.AddWithValue("$q", $"%{search.Trim()}%");
        }
        if (fromUtc.HasValue)
        {
            clauses.Add("processed_utc >= $from");
            cmd.Parameters.AddWithValue("$from", fromUtc.Value.ToString("O"));
        }
        if (toUtc.HasValue)
        {
            clauses.Add("processed_utc <= $to");
            cmd.Parameters.AddWithValue("$to", toUtc.Value.ToString("O"));
        }
        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
        {
            clauses.Add("status = $status");
            cmd.Parameters.AddWithValue("$status", status);
        }

        var where = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : string.Empty;
        cmd.CommandText = $"""
            SELECT id, processed_utc, source_path, source_file_name, output_path, output_file_name,
                   watermark_type, template_name, output_format, width, height, output_size_bytes,
                   status, error_message, watermark_count, config_snapshot_json
            FROM processing_history
            {where}
            ORDER BY processed_utc DESC
            LIMIT {Math.Clamp(limit, 1, 2000)};
            """;

        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new HistoryRecord
            {
                Id = r.GetInt64(0),
                ProcessedUtc = DateTime.TryParse(r.GetString(1), null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt) ? dt : DateTime.UtcNow,
                SourcePath = r.GetString(2),
                SourceFileName = r.GetString(3),
                OutputPath = r.GetString(4),
                OutputFileName = r.GetString(5),
                WatermarkType = r.GetString(6),
                TemplateName = r.GetString(7),
                OutputFormat = r.GetString(8),
                Width = r.GetInt32(9),
                Height = r.GetInt32(10),
                OutputSizeBytes = r.GetInt64(11),
                Status = r.GetString(12),
                ErrorMessage = r.GetString(13),
                WatermarkCount = r.GetInt32(14),
                ConfigSnapshotJson = r.GetString(15)
            });
        }
        return list;
    }

    public void DeleteRecords(IEnumerable<long> ids)
    {
        var list = ids.ToList();
        if (list.Count == 0) return;

        using var conn = db.OpenConnection();
        using var tx = conn.BeginTransaction();
        using var cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM processing_history WHERE id = $id";
        var p = cmd.Parameters.Add("$id", Microsoft.Data.Sqlite.SqliteType.Integer);
        foreach (var id in list)
        {
            p.Value = id;
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    public void ClearAll()
    {
        using var conn = db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM processing_history;";
        cmd.ExecuteNonQuery();
    }

    public void IncrementBatchRuns()
    {
        using var conn = db.OpenConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO app_metrics(metric_key, metric_value) VALUES ('batch_runs', 1)
            ON CONFLICT(metric_key) DO UPDATE SET metric_value = metric_value + 1;
            """;
        cmd.ExecuteNonQuery();
    }

    public DashboardStats GetDashboardStats()
    {
        using var conn = db.OpenConnection();
        var stats = new DashboardStats();

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT
                    COUNT(CASE WHEN status = 'Completed' THEN 1 END),
                    COALESCE(SUM(CASE WHEN status = 'Completed' THEN watermark_count ELSE 0 END), 0),
                    COUNT(CASE WHEN status = 'Failed' THEN 1 END),
                    COALESCE(SUM(CASE WHEN status = 'Completed' THEN output_size_bytes ELSE 0 END), 0)
                FROM processing_history;
                """;
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                stats.TotalImagesProcessed = r.GetInt32(0);
                stats.TotalWatermarksApplied = r.GetInt32(1);
                stats.FailedOperations = r.GetInt32(2);
                stats.TotalOutputBytes = r.GetInt64(3);
            }
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT COUNT(*) FROM templates";
            stats.SavedTemplatesCount = Convert.ToInt32(cmd.ExecuteScalar());
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT COUNT(*) FROM brand_assets";
            stats.BrandAssetsCount = Convert.ToInt32(cmd.ExecuteScalar());
        }

        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "SELECT metric_value FROM app_metrics WHERE metric_key = 'batch_runs'";
            var val = cmd.ExecuteScalar();
            stats.TotalBatchRuns = val is null ? 0 : Convert.ToInt32(val);
        }

        return stats;
    }
}
