using BangBang.Application;
using BangBang.Contracts;
using Microsoft.Data.Sqlite;
using System.Globalization;
using System.Security.Cryptography;

namespace BangBang.Infrastructure;

public sealed class PasswordService : IPasswordService
{
    private const int Iterations = 210_000;
    public string Hash(string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA512, 32);
        return $"pbkdf2-sha512:{Iterations}:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }
    public bool Verify(string password, string encoded)
    {
        byte[] salt = new byte[16], expected = new byte[32];
        int count = Iterations;
        bool valid = false;
        try
        {
            string[] fields = encoded.Split(':');
            if (fields.Length == 4 && fields[0] == "pbkdf2-sha512" &&
                int.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) &&
                parsed is >= 100_000 and <= 1_000_000)
            {
                var s = Convert.FromBase64String(fields[2]); var h = Convert.FromBase64String(fields[3]);
                if (s.Length == 16 && h.Length == 32) { salt = s; expected = h; count = parsed; valid = true; }
            }
        }
        catch (FormatException) { }
        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, count, HashAlgorithmName.SHA512, 32);
        return CryptographicOperations.FixedTimeEquals(actual, expected) && valid;
    }
}

public sealed class SqliteAccounts
    : IAccountRepository
{
    private readonly string _connectionString;
    public SqliteAccounts(string databaseFile)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databaseFile))!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databaseFile,
            Mode = SqliteOpenMode.ReadWriteCreate,
            ForeignKeys = true,
            DefaultTimeout = 5,
            Pooling = true
        }.ToString();
    }
    private SqliteConnection Open()
    { var c = new SqliteConnection(_connectionString); c.Open(); return c; }
    public void Initialize()
    {
        using var c = Open(); using var version = c.CreateCommand(); version.CommandText = "PRAGMA user_version";
        long current = (long)version.ExecuteScalar()!;
        if (current is not (0 or 1 or 2)) throw new InvalidDataException("Unsupported account schema; explicit migration required.");
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS users(username TEXT PRIMARY KEY COLLATE BINARY, password_hash TEXT NOT NULL, created_utc TEXT NOT NULL, session_version INTEGER NOT NULL DEFAULT 1);
            CREATE TABLE IF NOT EXISTS profiles(username TEXT PRIMARY KEY REFERENCES users(username), selected_tank INTEGER NOT NULL DEFAULT 10000077,
                completed_matches INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE IF NOT EXISTS player_ids(id INTEGER PRIMARY KEY AUTOINCREMENT, username TEXT NOT NULL UNIQUE REFERENCES users(username));
            INSERT OR IGNORE INTO player_ids(username) SELECT username FROM users ORDER BY rowid;
            PRAGMA user_version=2;
            """; cmd.ExecuteNonQuery();
        bool hasSessionVersion = false;
        using (var pragma = c.CreateCommand())
        {
            pragma.CommandText = "PRAGMA table_info(users)";
            using var reader = pragma.ExecuteReader();
            while (reader.Read())
                if (string.Equals(reader.GetString(1), "session_version", StringComparison.OrdinalIgnoreCase))
                    hasSessionVersion = true;
        }
        if (!hasSessionVersion)
        {
            using var alter = c.CreateCommand();
            alter.CommandText = "ALTER TABLE users ADD COLUMN session_version INTEGER NOT NULL DEFAULT 1;";
            alter.ExecuteNonQuery();
        }
    }
    public async Task<UserAccount?> FindAsync(string username, CancellationToken ct)
    {
        using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT username,password_hash,session_version FROM users WHERE username=$name";
        cmd.Parameters.AddWithValue("$name", username);
        using var r = await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? new(r.GetString(0), r.GetString(1), r.GetInt64(2)) : null;
    }
    public async Task<long?> GetSessionVersionAsync(string username, CancellationToken ct)
    {
        using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT session_version FROM users WHERE username=$name";
        cmd.Parameters.AddWithValue("$name", username);
        var value = await cmd.ExecuteScalarAsync(ct);
        return value is null or DBNull ? null : Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }
    public async Task<PasswordChangeResult> ChangePasswordAsync(string username, string currentPassword, string newPasswordHash, IPasswordService passwords, CancellationToken ct)
    {
        using var c = Open();
        using var begin = c.CreateCommand();
        begin.CommandText = "BEGIN IMMEDIATE;";
        await begin.ExecuteNonQueryAsync(ct);
        try
        {
            string? storedHash = null;
            long currentVersion = 1;
            using (var select = c.CreateCommand())
            {
                select.CommandText = "SELECT password_hash, session_version FROM users WHERE username=$name";
                select.Parameters.AddWithValue("$name", username);
                using var r = await select.ExecuteReaderAsync(ct);
                if (!await r.ReadAsync(ct))
                {
                    using var rb = c.CreateCommand(); rb.CommandText = "ROLLBACK;"; await rb.ExecuteNonQueryAsync(ct);
                    return new(PasswordChangeOutcome.NotFound);
                }
                storedHash = r.GetString(0);
                currentVersion = r.GetInt64(1);
            }
            if (!passwords.Verify(currentPassword, storedHash))
            {
                using var rb = c.CreateCommand(); rb.CommandText = "ROLLBACK;"; await rb.ExecuteNonQueryAsync(ct);
                return new(PasswordChangeOutcome.InvalidCurrentPassword);
            }
            long nextVersion = currentVersion + 1;
            using (var update = c.CreateCommand())
            {
                update.CommandText = "UPDATE users SET password_hash=$hash, session_version=$ver WHERE username=$name";
                update.Parameters.AddWithValue("$hash", newPasswordHash);
                update.Parameters.AddWithValue("$ver", nextVersion);
                update.Parameters.AddWithValue("$name", username);
                await update.ExecuteNonQueryAsync(ct);
            }
            using (var commit = c.CreateCommand()) { commit.CommandText = "COMMIT;"; await commit.ExecuteNonQueryAsync(ct); }
            return new(PasswordChangeOutcome.Changed, nextVersion);
        }
        catch
        {
            try { using var rb = c.CreateCommand(); rb.CommandText = "ROLLBACK;"; rb.ExecuteNonQuery(); } catch { }
            throw;
        }
    }
    public async Task<bool> CreateAsync(UserAccount account, CancellationToken ct)
    {
        using var c = Open(); using var tx = c.BeginTransaction(); using var cmd = c.CreateCommand(); cmd.Transaction = tx;
        cmd.CommandText = "INSERT OR IGNORE INTO users(username,password_hash,created_utc) VALUES($name,$hash,$date)";
        cmd.Parameters.AddWithValue("$name", account.Username); cmd.Parameters.AddWithValue("$hash", account.PasswordHash);
        cmd.Parameters.AddWithValue("$date", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        if (await cmd.ExecuteNonQueryAsync(ct) != 1) return false;
        cmd.Parameters.Clear(); cmd.CommandText = "INSERT INTO player_ids(username) VALUES($name)"; cmd.Parameters.AddWithValue("$name", account.Username);
        await cmd.ExecuteNonQueryAsync(ct);
        cmd.Parameters.Clear(); cmd.CommandText = "INSERT INTO profiles(username) VALUES($name)"; cmd.Parameters.AddWithValue("$name", account.Username);
        await cmd.ExecuteNonQueryAsync(ct); await tx.CommitAsync(ct); return true;
    }
    public async Task<PlayerProfile> GetProfileAsync(string username, CancellationToken ct)
    {
        using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT p.selected_tank,p.completed_matches,i.id FROM profiles p JOIN player_ids i ON i.username=p.username WHERE p.username=$name";
        cmd.Parameters.AddWithValue("$name", username); using var r = await cmd.ExecuteReaderAsync(ct);
        if (!await r.ReadAsync(ct)) throw new KeyNotFoundException("Profile not found.");
        return new(username, r.GetInt32(0), r.GetInt32(1), r.GetInt64(2));
    }
    public async Task SetSelectionAsync(string username, int tankId, CancellationToken ct)
    {
        using var c = Open(); using var cmd = c.CreateCommand(); cmd.CommandText = "UPDATE profiles SET selected_tank=$tank WHERE username=$name";
        cmd.Parameters.AddWithValue("$tank", tankId); cmd.Parameters.AddWithValue("$name", username);
        if (await cmd.ExecuteNonQueryAsync(ct) != 1) throw new KeyNotFoundException("Profile not found.");
    }
}
