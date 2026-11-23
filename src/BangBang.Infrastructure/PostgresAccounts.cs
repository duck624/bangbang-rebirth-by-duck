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
        await using var command = new NpgsqlCommand("SELECT username,password_hash FROM users WHERE username=@u",c);
        command.Parameters.AddWithValue("u",username);
        await using var row = await command.ExecuteReaderAsync(ct);
        return await row.ReadAsync(ct) ? new(row.GetString(0),row.GetString(1)) : null;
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
