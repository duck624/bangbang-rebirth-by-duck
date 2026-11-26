using System.Text.Json;
using BangBang.Domain;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace BangBang.Infrastructure;

public sealed class PostgresBalanceOverrideStore(NpgsqlDataSource source) : IBalanceOverrideStore
{
    public IReadOnlyList<BalanceOverrideEntry> ListAll()
    {
        using var c = source.OpenConnection();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT table_name, row_key, patch_json, updated_by, updated_utc FROM balance_overrides ORDER BY table_name, row_key";
        using var reader = cmd.ExecuteReader();
        var list = new List<BalanceOverrideEntry>();
        while (reader.Read())
        {
            var patch = JsonSerializer.Deserialize<Dictionary<string, string>>(reader.GetString(2)) ?? [];
            list.Add(new BalanceOverrideEntry(reader.GetString(0), reader.GetString(1), patch, reader.GetString(3), reader.GetString(4)));
        }
        return list;
    }

    public BalanceOverrideEntry Upsert(string tableName, string rowKey, IReadOnlyDictionary<string, string> patch, string updatedBy)
    {
        var (canonical, _) = BalanceOverridePolicy.ParseRowKey(tableName, rowKey);
        var clean = BalanceOverridePolicy.ValidatePatch(tableName, patch);
        string by = string.IsNullOrWhiteSpace(updatedBy) ? "admin" : updatedBy.Trim();
        string utc = DateTimeOffset.UtcNow.ToString("O");
        string json = JsonSerializer.Serialize(clean);

        using var c = source.OpenConnection();
        using var tx = c.BeginTransaction();
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO balance_overrides(table_name, row_key, patch_json, updated_by, updated_utc)
            VALUES(@t, @k, @p, @u, @ts)
            ON CONFLICT(table_name, row_key)
            DO UPDATE SET patch_json = EXCLUDED.patch_json, updated_by = EXCLUDED.updated_by, updated_utc = EXCLUDED.updated_utc
            """;
        cmd.Parameters.AddWithValue("@t", tableName);
        cmd.Parameters.AddWithValue("@k", canonical);
        cmd.Parameters.AddWithValue("@p", json);
        cmd.Parameters.AddWithValue("@u", by);
        cmd.Parameters.AddWithValue("@ts", utc);
        cmd.ExecuteNonQuery();
        tx.Commit();
        return new BalanceOverrideEntry(tableName, canonical, clean, by, utc);
    }

    public bool Delete(string tableName, string rowKey)
    {
        var (canonical, _) = BalanceOverridePolicy.ParseRowKey(tableName, rowKey);
        using var c = source.OpenConnection();
        using var tx = c.BeginTransaction();
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM balance_overrides WHERE table_name = @t AND row_key = @k";
        cmd.Parameters.AddWithValue("@t", tableName);
        cmd.Parameters.AddWithValue("@k", canonical);
        int affected = cmd.ExecuteNonQuery();
        tx.Commit();
        return affected > 0;
    }
}

public sealed class SqliteBalanceOverrideStore(string databasePath) : IBalanceOverrideStore
{
    public void Initialize()
    {
        using var c = new SqliteConnection($"Data Source={databasePath}");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS balance_overrides(
                table_name TEXT NOT NULL,
                row_key TEXT NOT NULL,
                patch_json TEXT NOT NULL,
                updated_by TEXT NOT NULL DEFAULT 'admin',
                updated_utc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                PRIMARY KEY(table_name, row_key)
            );
            """;
        cmd.ExecuteNonQuery();
    }

    public IReadOnlyList<BalanceOverrideEntry> ListAll()
    {
        using var c = new SqliteConnection($"Data Source={databasePath}");
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT table_name, row_key, patch_json, updated_by, updated_utc FROM balance_overrides ORDER BY table_name, row_key";
        using var reader = cmd.ExecuteReader();
        var list = new List<BalanceOverrideEntry>();
        while (reader.Read())
        {
            var patch = JsonSerializer.Deserialize<Dictionary<string, string>>(reader.GetString(2)) ?? [];
            list.Add(new BalanceOverrideEntry(reader.GetString(0), reader.GetString(1), patch, reader.GetString(3), reader.GetString(4)));
        }
        return list;
    }

    public BalanceOverrideEntry Upsert(string tableName, string rowKey, IReadOnlyDictionary<string, string> patch, string updatedBy)
    {
        var (canonical, _) = BalanceOverridePolicy.ParseRowKey(tableName, rowKey);
        var clean = BalanceOverridePolicy.ValidatePatch(tableName, patch);
        string by = string.IsNullOrWhiteSpace(updatedBy) ? "admin" : updatedBy.Trim();
        string utc = DateTimeOffset.UtcNow.ToString("O");
        string json = JsonSerializer.Serialize(clean);

        using var c = new SqliteConnection($"Data Source={databasePath}");
        c.Open();
        using var tx = c.BeginTransaction();
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
            INSERT INTO balance_overrides(table_name, row_key, patch_json, updated_by, updated_utc)
            VALUES($t, $k, $p, $u, $ts)
            ON CONFLICT(table_name, row_key)
            DO UPDATE SET patch_json = excluded.patch_json, updated_by = excluded.updated_by, updated_utc = excluded.updated_utc
            """;
        cmd.Parameters.AddWithValue("$t", tableName);
        cmd.Parameters.AddWithValue("$k", canonical);
        cmd.Parameters.AddWithValue("$p", json);
        cmd.Parameters.AddWithValue("$u", by);
        cmd.Parameters.AddWithValue("$ts", utc);
        cmd.ExecuteNonQuery();
        tx.Commit();
        return new BalanceOverrideEntry(tableName, canonical, clean, by, utc);
    }

    public bool Delete(string tableName, string rowKey)
    {
        var (canonical, _) = BalanceOverridePolicy.ParseRowKey(tableName, rowKey);
        using var c = new SqliteConnection($"Data Source={databasePath}");
        c.Open();
        using var tx = c.BeginTransaction();
        using var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "DELETE FROM balance_overrides WHERE table_name = $t AND row_key = $k";
        cmd.Parameters.AddWithValue("$t", tableName);
        cmd.Parameters.AddWithValue("$k", canonical);
        int affected = cmd.ExecuteNonQuery();
        tx.Commit();
        return affected > 0;
    }
}
