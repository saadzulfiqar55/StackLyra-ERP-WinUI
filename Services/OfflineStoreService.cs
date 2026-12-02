using System.Text.Json;
using Microsoft.Data.Sqlite;
using StackLyra_ERP_WinUI.Models;

namespace StackLyra_ERP_WinUI.Services;

/// <summary>
/// Tenant-scoped local SQLite persistence for offline-first POS & crash recovery.
/// Stored in %LocalAppData%\StackLyraERP\stacklyra_offline.db with WAL mode enabled.
/// </summary>
public sealed class OfflineStoreService
{
    private readonly string _connectionString;

    public string DatabasePath { get; }

    public OfflineStoreService()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "StackLyraERP");
        Directory.CreateDirectory(dir);
        DatabasePath = Path.Combine(dir, "stacklyra_offline.db");
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();

        InitializeSchema();
    }

    private void InitializeSchema()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode = WAL;
            CREATE TABLE IF NOT EXISTS app_settings (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS tenant_state_cache (
                tenant_id TEXT PRIMARY KEY,
                state_json TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS outbox_orders (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                tenant_id TEXT NOT NULL,
                idempotency_key TEXT NOT NULL UNIQUE,
                payload_json TEXT NOT NULL,
                summary TEXT NOT NULL,
                estimated_total_pkr REAL NOT NULL,
                created_at TEXT NOT NULL,
                status TEXT NOT NULL DEFAULT 'PENDING',
                last_error TEXT
            );
            CREATE INDEX IF NOT EXISTS idx_outbox_tenant_status ON outbox_orders(tenant_id, status);
            """;
        cmd.ExecuteNonQuery();
    }

    public string? GetSetting(string key)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT value FROM app_settings WHERE key = $k LIMIT 1";
        cmd.Parameters.AddWithValue("$k", key);
        return cmd.ExecuteScalar() as string;
    }

    public void SetSetting(string key, string value)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO app_settings (key, value) VALUES ($k, $v)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value
            """;
        cmd.Parameters.AddWithValue("$k", key);
        cmd.Parameters.AddWithValue("$v", value);
        cmd.ExecuteNonQuery();
    }

    public void SaveWorkspaceCache(string tenantId, WorkspaceState state)
    {
        if (string.IsNullOrWhiteSpace(tenantId)) return;
        var json = JsonSerializer.Serialize(state, StackLyraApiClient.JsonOptions);
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO tenant_state_cache (tenant_id, state_json, updated_at)
            VALUES ($tid, $json, $at)
            ON CONFLICT(tenant_id) DO UPDATE SET state_json = excluded.state_json, updated_at = excluded.updated_at
            """;
        cmd.Parameters.AddWithValue("$tid", tenantId);
        cmd.Parameters.AddWithValue("$json", json);
        cmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public WorkspaceState? LoadWorkspaceCache(string tenantId)
    {
        if (string.IsNullOrWhiteSpace(tenantId)) return null;
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT state_json FROM tenant_state_cache WHERE tenant_id = $tid LIMIT 1";
        cmd.Parameters.AddWithValue("$tid", tenantId);
        var json = cmd.ExecuteScalar() as string;
        if (string.IsNullOrWhiteSpace(json)) return null;
        return JsonSerializer.Deserialize<WorkspaceState>(json, StackLyraApiClient.JsonOptions);
    }

    public void EnqueueOfflineOrder(string tenantId, string idempotencyKey, object payload, string summary, double estimatedTotalPkr)
    {
        var json = JsonSerializer.Serialize(payload, StackLyraApiClient.JsonOptions);
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT OR IGNORE INTO outbox_orders
            (tenant_id, idempotency_key, payload_json, summary, estimated_total_pkr, created_at, status)
            VALUES ($tid, $key, $json, $sum, $tot, $at, 'PENDING')
            """;
        cmd.Parameters.AddWithValue("$tid", tenantId);
        cmd.Parameters.AddWithValue("$key", idempotencyKey);
        cmd.Parameters.AddWithValue("$json", json);
        cmd.Parameters.AddWithValue("$sum", summary);
        cmd.Parameters.AddWithValue("$tot", estimatedTotalPkr);
        cmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public List<QueuedOfflineOrder> ListPendingOrders(string tenantId)
    {
        var list = new List<QueuedOfflineOrder>();
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT id, tenant_id, idempotency_key, payload_json, summary, estimated_total_pkr, created_at, status, last_error
            FROM outbox_orders
            WHERE tenant_id = $tid AND status <> 'SYNCED'
            ORDER BY id ASC
            """;
        cmd.Parameters.AddWithValue("$tid", tenantId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            list.Add(new QueuedOfflineOrder
            {
                RowId = reader.GetInt64(0),
                TenantId = reader.GetString(1),
                IdempotencyKey = reader.GetString(2),
                PayloadJson = reader.GetString(3),
                Summary = reader.GetString(4),
                EstimatedTotalPkr = reader.GetDouble(5),
                CreatedAt = reader.GetString(6),
                Status = reader.GetString(7),
                LastError = reader.IsDBNull(8) ? null : reader.GetString(8)
            });
        }
        return list;
    }

    public void MarkOrderSynced(long rowId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE outbox_orders SET status = 'SYNCED', last_error = NULL WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", rowId);
        cmd.ExecuteNonQuery();
    }

    public void MarkOrderError(long rowId, string error)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE outbox_orders SET status = 'RETRY', last_error = $err WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", rowId);
        cmd.Parameters.AddWithValue("$err", error);
        cmd.ExecuteNonQuery();
    }

    public void DeleteQueuedOrder(long rowId)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM outbox_orders WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", rowId);
        cmd.ExecuteNonQuery();
    }
}
