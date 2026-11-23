using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using Microsoft.Data.Sqlite;

namespace BangBang.Infrastructure;

/// <summary>Owner-scoped snapshots, revision checks and retry receipts committed together with selection/wallet/items.</summary>
public sealed class SqlitePlayerProfiles : IPlayerProfiles
{
    private readonly string _connection;
    private readonly IContentRepository _catalog;
    private readonly ISourceTables _tables;
    public SqlitePlayerProfiles(string database, IContentRepository catalog, ISourceTables tables)
    {
        _connection = new SqliteConnectionStringBuilder { DataSource = database, Mode = SqliteOpenMode.ReadWrite, ForeignKeys = true, DefaultTimeout = 5 }.ToString();
        _catalog = catalog; _tables = tables;
    }
    private SqliteConnection Open() { var c = new SqliteConnection(_connection); c.Open(); return c; }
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
    private static SqliteCommand Command(SqliteConnection c, SqliteTransaction tx, string sql, params (string, object)[] args)
    {
        var command = c.CreateCommand(); command.Transaction = tx; command.CommandText = sql;
        foreach (var (key, value) in args) command.Parameters.AddWithValue(key, value); return command;
    }
    private PlayerProfileSnapshot Load(SqliteConnection c, SqliteTransaction tx, string username)
    {
        long id; int selected;
        using (var command = Command(c, tx, "SELECT i.id,p.selected_tank FROM profiles p JOIN player_ids i ON i.username=p.username WHERE p.username=$u", ("$u", username)))
        using (var row = command.ExecuteReader())
        {
            if (!row.Read()) throw new KeyNotFoundException("Không tìm thấy tài khoản C#."); id = row.GetInt64(0); selected = row.GetInt32(1);
        }
        using var query = Command(c, tx, "SELECT state_json FROM game_profiles WHERE username=$u", ("$u", username));
        string? json = query.ExecuteScalar() as string;
        PlayerState state;
        if (json is not null) state = JsonSerializer.Deserialize<PlayerState>(json, CatalogJson.Options) ?? throw new InvalidDataException("Invalid player state.");
        else
        {
            // Explicit C# test starter: catalogue tanks at lv6, ZERO wallet and empty inventory.
            // Never copy the captured original player's seed, credentials or purchases.
            state = new() { Name = username, SelectedTankId = selected };
            foreach (var t in _catalog.Catalog.Tanks)
            {
                var row = SourceRules.Require(_tables, "TankUpTemplate_table", ("nTankId", t.Id), ("nLevel", t.Level));
                state.Tanks.Add(new() { Uuid = $"char-{id}-tank-{t.Id}", TankId = t.Id, Level = t.Level, ExternalId = row.Int("nExternal") });
            }
            foreach (int bag in new[] { 2, 3, 4, 5, 6, 7, 9, 10 }) state.Bags[bag] = [];
            Save(c, tx, username, state);
        }
        state.SelectedTankId = selected; // Preserve selections made through the existing API before any migration save.
        if (!state.HelperStarterReceived)
        {
            new HelperRules(_tables).InitializeStarter(state, () => "booster-" + Guid.NewGuid().ToString("N"), checked((uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
            state.Revision = checked(state.Revision + 1); Save(c, tx, username, state);
        }
        state.SelectedTankId = selected; // Legacy JSON lab selection remains compatible.
        return new(id, username, state);
    }
    private static void Save(SqliteConnection c, SqliteTransaction tx, string username, PlayerState state)
    {
        using var command = Command(c, tx, "INSERT INTO game_profiles VALUES($u,$json) ON CONFLICT(username) DO UPDATE SET state_json=excluded.state_json",
            ("$u", username), ("$json", JsonSerializer.Serialize(state, CatalogJson.Options))); command.ExecuteNonQuery();
        using var select = Command(c, tx, "UPDATE profiles SET selected_tank=$tank WHERE username=$u", ("$tank", state.SelectedTankId), ("$u", username)); select.ExecuteNonQuery();
    }
    public PlayerProfileSnapshot Get(string username)
    {
        using var c = Open(); using var tx = c.BeginTransaction(deferred: false);
        var value = Load(c, tx, username); tx.Commit(); return value;
    }
    public IReadOnlyList<NativeNotification>? Receipt(string username, string operationId)
    {
        using var c = Open(); using var command = c.CreateCommand();
        command.CommandText = "SELECT notifications FROM game_receipts WHERE username=$u AND operation_id=$id";
        command.Parameters.AddWithValue("$u", username); command.Parameters.AddWithValue("$id", operationId);
        string? json = command.ExecuteScalar() as string;
        return json is null ? null : JsonSerializer.Deserialize<NativeNotification[]>(json, CatalogJson.Options);
    }
    public ProfileCommandResult Execute(string username, ProfileCommand request, string fingerprint,
        Func<PlayerState, IReadOnlyList<NativeNotification>> mutate)
    {
        using var c = Open(); using var tx = c.BeginTransaction(deferred: false);
        var snapshot = Load(c, tx, username);
        using (var receipt = Command(c, tx, "SELECT fingerprint,notifications FROM game_receipts WHERE username=$u AND operation_id=$id", ("$u", username), ("$id", request.OperationId)))
        using (var row = receipt.ExecuteReader())
        {
            if (row.Read())
            {
                if (row.GetString(0) != fingerprint) throw new ArgumentException("Mã thao tác đã được dùng cho nội dung khác.");
                // Return current authoritative state, NOT old item deltas/awards that could be applied twice.
                tx.Commit(); return new(snapshot, [], true);
            }
        }
        if (snapshot.State.Revision != request.ExpectedRevision) throw new StaleProfileException();
        string previousName = snapshot.State.Name;
        var result = mutate(snapshot.State);
        // Duplicate display names are checked in the same SQLite write transaction as card consumption.
        if (previousName != snapshot.State.Name)
            using (var names = Command(c, tx, "SELECT state_json FROM game_profiles WHERE username<>$u", ("$u", username)))
            using (var rows = names.ExecuteReader())
                while (rows.Read())
                {
                    var other = JsonSerializer.Deserialize<PlayerState>(rows.GetString(0), CatalogJson.Options)!;
                    if (other.Name.Normalize().Equals(snapshot.State.Name.Normalize(), StringComparison.OrdinalIgnoreCase))
                        throw new ArgumentException("Tên này đã có nhân vật khác sử dụng.");
                }
        snapshot.State.Revision = checked(snapshot.State.Revision + 1);
        Save(c, tx, username, snapshot.State);
        using var save = Command(c, tx, "INSERT INTO game_receipts(username,operation_id,fingerprint,notifications) VALUES($u,$id,$fp,$n)",
            ("$u", username), ("$id", request.OperationId), ("$fp", fingerprint), ("$n", JsonSerializer.Serialize(result.Where(n => n.MessageId == 60009).ToArray(), CatalogJson.Options)));
        save.ExecuteNonQuery();
        tx.Commit(); return new(snapshot, result, false);
    }
    // Local management operation only. No public grant endpoint. Receipt prevents duplicate grants on retry.
    public PlayerProfileSnapshot GrantTestCurrency(string username, string grantId, int cash, int golden, int gift)
    {
        if (cash < 0 || golden < 0 || gift < 0 || grantId.Length is < 1 or > 100) throw new ArgumentException("Invalid grant.");
        using var c = Open(); using var tx = c.BeginTransaction(deferred: false); var snapshot = Load(c, tx, username);
        using var check = Command(c, tx, "SELECT cash,golden,gift FROM game_grants WHERE username=$u AND grant_id=$id", ("$u", username), ("$id", grantId));
        using (var row = check.ExecuteReader())
        {
            if (row.Read())
            {
                if (row.GetInt32(0) != cash || row.GetInt32(1) != golden || row.GetInt32(2) != gift) throw new ArgumentException("Grant ID already used for different amounts.");
                tx.Commit(); return snapshot;
            }
        }
        snapshot.State.Currency[0] = checked(snapshot.State.Currency[0] + cash);
        snapshot.State.Currency[1] = checked(snapshot.State.Currency[1] + golden);
        snapshot.State.Currency[2] = checked(snapshot.State.Currency[2] + gift);
        snapshot.State.Revision = checked(snapshot.State.Revision + 1); Save(c, tx, username, snapshot.State);
        using var insert = Command(c, tx, "INSERT INTO game_grants(username,grant_id,cash,golden,gift) VALUES($u,$id,$c,$g,$f)",
            ("$u", username), ("$id", grantId), ("$c", cash), ("$g", golden), ("$f", gift)); insert.ExecuteNonQuery();
        tx.Commit(); return snapshot;
    }
}
