using System.Data.Common;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using Microsoft.Data.Sqlite;

namespace BangBang.Infrastructure;

/// <summary>Owner-scoped snapshots, revision checks and retry receipts committed together with selection/wallet/items.</summary>
public sealed class SqlitePlayerProfiles : TransactionalPlayerProfiles
{
    private readonly string _connection;
    public SqlitePlayerProfiles(string database, IContentRepository catalog, ISourceTables tables) : base(catalog, tables)
    {
        _connection = new SqliteConnectionStringBuilder { DataSource = database, Mode = SqliteOpenMode.ReadWrite, ForeignKeys = true, DefaultTimeout = 5 }.ToString();
    }
    protected override DbConnection Open() { var c = new SqliteConnection(_connection); c.Open(); return c; }
    public void Initialize()
    {
        using var c = Open(); using var command = c.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS game_profiles(username TEXT PRIMARY KEY REFERENCES users(username), state_json TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS game_receipts(username TEXT NOT NULL REFERENCES users(username), operation_id TEXT NOT NULL,
                fingerprint TEXT NOT NULL, notifications TEXT NOT NULL, created_utc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                PRIMARY KEY(username,operation_id));
            CREATE TABLE IF NOT EXISTS game_grants(username TEXT NOT NULL REFERENCES users(username), grant_id TEXT NOT NULL,
                cash INTEGER NOT NULL, golden INTEGER NOT NULL, gift INTEGER NOT NULL, created_utc TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                PRIMARY KEY(username,grant_id));
            """;
        command.ExecuteNonQuery();
    }
    protected override DbTransaction BeginWrite(DbConnection c) => ((SqliteConnection)c).BeginTransaction(deferred: false);
}
