using System.Globalization;
using BangBang.Application;
using BangBang.Contracts;
using Npgsql;

namespace BangBang.Infrastructure;

public sealed class PostgresAccounts(NpgsqlDataSource source) : IAccountRepository
{
    public async Task<UserAccount?> FindAsync(string username, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("SELECT username,password_hash,session_version FROM users WHERE username=@u",c);
        command.Parameters.AddWithValue("u",username);
        await using var row = await command.ExecuteReaderAsync(ct);
        return await row.ReadAsync(ct) ? new(row.GetString(0),row.GetString(1),row.GetInt64(2)) : null;
    }
    public async Task<long?> GetSessionVersionAsync(string username, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("SELECT session_version FROM users WHERE username=@u", c);
        command.Parameters.AddWithValue("u", username);
        var value = await command.ExecuteScalarAsync(ct);
        return value is null or DBNull ? null : Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }
    public async Task<PasswordChangeResult> ChangePasswordAsync(string username, string currentPassword, string newPasswordHash, IPasswordService passwords, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var tx = await c.BeginTransactionAsync(ct);
        string? storedHash = null;
        await using (var select = new NpgsqlCommand("SELECT password_hash FROM users WHERE username=@u FOR UPDATE", c, tx))
        {
            select.Parameters.AddWithValue("u", username);
            var value = await select.ExecuteScalarAsync(ct);
            if (value is null or DBNull) return new(PasswordChangeOutcome.NotFound);
            storedHash = (string)value;
        }
        if (!passwords.Verify(currentPassword, storedHash))
            return new(PasswordChangeOutcome.InvalidCurrentPassword);
        await using var update = new NpgsqlCommand("UPDATE users SET password_hash=@h, session_version=session_version+1 WHERE username=@u RETURNING session_version", c, tx);
        update.Parameters.AddWithValue("h", newPasswordHash);
        update.Parameters.AddWithValue("u", username);
        long newVersion = Convert.ToInt64(await update.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
        await tx.CommitAsync(ct);
        return new(PasswordChangeOutcome.Changed, newVersion);
    }
    public async Task<bool> CreateAsync(UserAccount account, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct); await using var tx = await c.BeginTransactionAsync(ct);
        await using var command = new NpgsqlCommand("INSERT INTO users(username,password_hash,created_utc) VALUES(@u,@h,@d) ON CONFLICT(username) DO NOTHING",c,tx);
        command.Parameters.AddWithValue("u",account.Username); command.Parameters.AddWithValue("h",account.PasswordHash);
        command.Parameters.AddWithValue("d",DateTimeOffset.UtcNow.ToString("O",CultureInfo.InvariantCulture));
        if(await command.ExecuteNonQueryAsync(ct)!=1) return false;
        command.Parameters.Clear(); command.CommandText="INSERT INTO player_ids(username) VALUES(@u); INSERT INTO profiles(username) VALUES(@u)";
        command.Parameters.AddWithValue("u",account.Username); await command.ExecuteNonQueryAsync(ct); await tx.CommitAsync(ct); return true;
    }
    public async Task<PlayerProfile> GetProfileAsync(string username, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("SELECT p.selected_tank,p.completed_matches,i.id FROM profiles p JOIN player_ids i ON i.username=p.username WHERE p.username=@u",c);
        command.Parameters.AddWithValue("u",username); await using var row = await command.ExecuteReaderAsync(ct);
        if(!await row.ReadAsync(ct)) throw new KeyNotFoundException("Không tìm thấy tài khoản C#.");
        return new(username,row.GetInt32(0),row.GetInt32(1),row.GetInt64(2));
    }
    public async Task SetSelectionAsync(string username, int tankId, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var command = new NpgsqlCommand("UPDATE profiles SET selected_tank=@t WHERE username=@u",c);
        command.Parameters.AddWithValue("t",tankId); command.Parameters.AddWithValue("u",username);
        if(await command.ExecuteNonQueryAsync(ct)!=1) throw new KeyNotFoundException("Không tìm thấy tài khoản C#.");
    }
}
