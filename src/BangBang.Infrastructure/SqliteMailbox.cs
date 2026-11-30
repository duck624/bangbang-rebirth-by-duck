using System.Globalization;
using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using Microsoft.Data.Sqlite;

namespace BangBang.Infrastructure;

public sealed class SqliteMailbox(string dbPath) : IMailboxRepository
{
    private readonly string _cs = new SqliteConnectionStringBuilder { DataSource = dbPath, ForeignKeys = true }.ToString();

    public void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(dbPath))!);
        using var c = new SqliteConnection(_cs);
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS player_mails(
                id TEXT PRIMARY KEY,
                username TEXT NOT NULL REFERENCES users(username),
                sender TEXT NOT NULL,
                subject TEXT NOT NULL,
                body TEXT NOT NULL,
                rewards_json TEXT NOT NULL,
                created_at INTEGER NOT NULL,
                read_at INTEGER NULL,
                claimed_at INTEGER NULL,
                claim_receipt TEXT NULL);
            CREATE INDEX IF NOT EXISTS player_mails_user_idx ON player_mails(username, created_at DESC, id DESC);
            CREATE INDEX IF NOT EXISTS player_mails_claimed_idx ON player_mails(claimed_at);
            CREATE TABLE IF NOT EXISTS player_mail_sends(
                request_id TEXT PRIMARY KEY,
                payload_hash TEXT NOT NULL,
                username TEXT NOT NULL,
                mail_id TEXT NOT NULL UNIQUE,
                created_at INTEGER NOT NULL);
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task<int> CleanupExpiredAsync(long nowSeconds, CancellationToken ct)
    {
        long cutoff = nowSeconds - MailRules.ClaimRetentionSeconds;
        await using var c = new SqliteConnection(_cs);
        await c.OpenAsync(ct);
        await using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM player_mails WHERE claimed_at IS NOT NULL AND claimed_at <= @cutoff";
        cmd.Parameters.AddWithValue("@cutoff", cutoff);
        return await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<SendMailResult> SendAsync(
        string requestId, string payloadHash, string username, string sender, string subject, string body,
        IReadOnlyList<MailRewardDto> rewards, long nowSeconds, CancellationToken ct)
    {
        await using var c = new SqliteConnection(_cs);
        await c.OpenAsync(ct);
        await using var tx = c.BeginTransaction(deferred: false);

        await using (var recCmd = c.CreateCommand())
        {
            recCmd.Transaction = tx;
            recCmd.CommandText = "SELECT payload_hash, mail_id, created_at FROM player_mail_sends WHERE request_id=@r";
            recCmd.Parameters.AddWithValue("@r", requestId);
            await using var rdr = await recCmd.ExecuteReaderAsync(ct);
            if (await rdr.ReadAsync(ct))
            {
                string existingHash = rdr.GetString(0);
                string existingMailId = rdr.GetString(1);
                long existingCreatedAt = rdr.GetInt64(2);
                if (!string.Equals(existingHash, payloadHash, StringComparison.Ordinal))
                    throw new MailConflictException("requestId đã được dùng cho nội dung thư khác.");
                await tx.CommitAsync(ct);
                return new(existingMailId, Replayed: true, existingCreatedAt);
            }
        }

        long cutoff = nowSeconds - MailRules.ClaimRetentionSeconds;
        await using (var cleanCmd = c.CreateCommand())
        {
            cleanCmd.Transaction = tx;
            cleanCmd.CommandText = "DELETE FROM player_mails WHERE username=@u AND claimed_at IS NOT NULL AND claimed_at <= @cutoff";
            cleanCmd.Parameters.AddWithValue("@u", username);
            cleanCmd.Parameters.AddWithValue("@cutoff", cutoff);
            await cleanCmd.ExecuteNonQueryAsync(ct);
        }

        await using (var cntCmd = c.CreateCommand())
        {
            cntCmd.Transaction = tx;
            cntCmd.CommandText = "SELECT COUNT(*) FROM player_mails WHERE username=@u";
            cntCmd.Parameters.AddWithValue("@u", username);
            long count = Convert.ToInt64(await cntCmd.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
            if (count >= MailRules.MailCapacity)
                throw new MailConflictException($"Hòm thư của '{username}' đã đầy ({MailRules.MailCapacity}/{MailRules.MailCapacity} thư).");
        }

        string mailId = "mail-" + Guid.NewGuid().ToString("N");
        string rewardsJson = JsonSerializer.Serialize(rewards, CatalogJson.Options);

        await using (var insMail = c.CreateCommand())
        {
            insMail.Transaction = tx;
            insMail.CommandText =
                "INSERT INTO player_mails(id, username, sender, subject, body, rewards_json, created_at, read_at, claimed_at, claim_receipt) " +
                "VALUES(@id, @u, @s, @sub, @b, @rw, @ca, NULL, NULL, NULL)";
            insMail.Parameters.AddWithValue("@id", mailId);
            insMail.Parameters.AddWithValue("@u", username);
            insMail.Parameters.AddWithValue("@s", sender);
            insMail.Parameters.AddWithValue("@sub", subject);
            insMail.Parameters.AddWithValue("@b", body);
            insMail.Parameters.AddWithValue("@rw", rewardsJson);
            insMail.Parameters.AddWithValue("@ca", nowSeconds);
            await insMail.ExecuteNonQueryAsync(ct);
        }

        await using (var insRec = c.CreateCommand())
        {
            insRec.Transaction = tx;
            insRec.CommandText = "INSERT INTO player_mail_sends(request_id, payload_hash, username, mail_id, created_at) VALUES(@r, @h, @u, @m, @ca)";
            insRec.Parameters.AddWithValue("@r", requestId);
            insRec.Parameters.AddWithValue("@h", payloadHash);
            insRec.Parameters.AddWithValue("@u", username);
            insRec.Parameters.AddWithValue("@m", mailId);
            insRec.Parameters.AddWithValue("@ca", nowSeconds);
            await insRec.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
        return new(mailId, Replayed: false, nowSeconds);
    }

    public async Task<MailboxListResponse> ListAsync(string username, int offset, int limit, string filter, long nowSeconds, CancellationToken ct)
    {
        await CleanupExpiredAsync(nowSeconds, ct);
        await using var c = new SqliteConnection(_cs);
        await c.OpenAsync(ct);

        var all = new List<StoredMail>();
        await using (var cmd = c.CreateCommand())
        {
            cmd.CommandText =
                "SELECT id, username, sender, subject, body, rewards_json, created_at, read_at, claimed_at, claim_receipt " +
                "FROM player_mails WHERE username=@u ORDER BY created_at DESC, id DESC";
            cmd.Parameters.AddWithValue("@u", username);
            await using var rdr = await cmd.ExecuteReaderAsync(ct);
            while (await rdr.ReadAsync(ct)) all.Add(ReadRow(rdr));
        }

        int unread = all.Count(m => m.ReadAt is null);
        int pending = all.Count(m => m.Rewards.Count > 0 && m.ClaimedAt is null);
        var filtered = filter == "unread" ? all.Where(m => m.ReadAt is null).ToList() : all;
        var page = filtered.Skip(offset).Take(limit).Select(MailboxService.ToSummary).ToArray();
        return new(page, offset, limit, filtered.Count, all.Count, unread, pending, nowSeconds);
    }

    public async Task<(MailDetailDto Mail, int Unread)> ReadAsync(string username, string mailId, long nowSeconds, CancellationToken ct)
    {
        await CleanupExpiredAsync(nowSeconds, ct);
        await using var c = new SqliteConnection(_cs);
        await c.OpenAsync(ct);
        await using (var upd = c.CreateCommand())
        {
            upd.CommandText = "UPDATE player_mails SET read_at=COALESCE(read_at, @now) WHERE id=@id AND username=@u";
            upd.Parameters.AddWithValue("@now", nowSeconds);
            upd.Parameters.AddWithValue("@id", mailId);
            upd.Parameters.AddWithValue("@u", username);
            await upd.ExecuteNonQueryAsync(ct);
        }

        var mail = await GetAsync(username, mailId, ct) ?? throw new KeyNotFoundException("Không tìm thấy thư.");
        await using var cntCmd = c.CreateCommand();
        cntCmd.CommandText = "SELECT COUNT(*) FROM player_mails WHERE username=@u AND read_at IS NULL";
        cntCmd.Parameters.AddWithValue("@u", username);
        int unread = Convert.ToInt32(await cntCmd.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
        return (MailboxService.ToDetail(mail), unread);
    }

    public async Task<StoredMail?> GetAsync(string username, string mailId, CancellationToken ct)
    {
        await using var c = new SqliteConnection(_cs);
        await c.OpenAsync(ct);
        await using var cmd = c.CreateCommand();
        cmd.CommandText =
            "SELECT id, username, sender, subject, body, rewards_json, created_at, read_at, claimed_at, claim_receipt " +
            "FROM player_mails WHERE id=@id AND username=@u";
        cmd.Parameters.AddWithValue("@id", mailId);
        cmd.Parameters.AddWithValue("@u", username);
        await using var rdr = await cmd.ExecuteReaderAsync(ct);
        return await rdr.ReadAsync(ct) ? ReadRow(rdr) : null;
    }

    public async Task<StoredMail> MarkClaimedAsync(string username, string mailId, string receiptId, long nowSeconds, CancellationToken ct)
    {
        await using var c = new SqliteConnection(_cs);
        await c.OpenAsync(ct);
        await using (var upd = c.CreateCommand())
        {
            upd.CommandText =
                "UPDATE player_mails SET read_at=COALESCE(read_at, @now), claimed_at=COALESCE(claimed_at, @now), claim_receipt=COALESCE(claim_receipt, @rec) " +
                "WHERE id=@id AND username=@u";
            upd.Parameters.AddWithValue("@now", nowSeconds);
            upd.Parameters.AddWithValue("@rec", receiptId);
            upd.Parameters.AddWithValue("@id", mailId);
            upd.Parameters.AddWithValue("@u", username);
            await upd.ExecuteNonQueryAsync(ct);
        }
        return await GetAsync(username, mailId, ct) ?? throw new KeyNotFoundException("Không tìm thấy thư.");
    }

    public async Task<bool> DeleteAsync(string username, string mailId, long nowSeconds, CancellationToken ct)
    {
        await CleanupExpiredAsync(nowSeconds, ct);
        var mail = await GetAsync(username, mailId, ct);
        if (mail is null) return false;
        if (mail.Rewards.Count > 0 && mail.ClaimedAt is null)
            throw new InvalidOperationException("Thư còn quà chưa nhận. Hãy nhận hết quà trước khi xóa.");

        await using var c = new SqliteConnection(_cs);
        await c.OpenAsync(ct);
        await using var del = c.CreateCommand();
        del.CommandText = "DELETE FROM player_mails WHERE id=@id AND username=@u";
        del.Parameters.AddWithValue("@id", mailId);
        del.Parameters.AddWithValue("@u", username);
        return await del.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<MailDeleteReadResponse> DeleteReadAsync(string username, long nowSeconds, CancellationToken ct)
    {
        await CleanupExpiredAsync(nowSeconds, ct);
        await using var c = new SqliteConnection(_cs);
        await c.OpenAsync(ct);
        await using var tx = c.BeginTransaction(deferred: false);

        var all = new List<StoredMail>();
        await using (var sel = c.CreateCommand())
        {
            sel.Transaction = tx;
            sel.CommandText =
                "SELECT id, username, sender, subject, body, rewards_json, created_at, read_at, claimed_at, claim_receipt " +
                "FROM player_mails WHERE username=@u";
            sel.Parameters.AddWithValue("@u", username);
            await using var rdr = await sel.ExecuteReaderAsync(ct);
            while (await rdr.ReadAsync(ct)) all.Add(ReadRow(rdr));
        }

        var deletable = all.Where(m => m.ReadAt is not null && (m.Rewards.Count == 0 || m.ClaimedAt is not null)).Select(m => m.Id).ToList();
        int keptUnclaimed = all.Count(m => m.ReadAt is not null && m.Rewards.Count > 0 && m.ClaimedAt is null);

        foreach (string id in deletable)
        {
            await using var del = c.CreateCommand();
            del.Transaction = tx;
            del.CommandText = "DELETE FROM player_mails WHERE id=@id AND username=@u";
            del.Parameters.AddWithValue("@id", id);
            del.Parameters.AddWithValue("@u", username);
            await del.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
        return new(deletable, keptUnclaimed);
    }

    private static StoredMail ReadRow(SqliteDataReader r)
    {
        var rewards = JsonSerializer.Deserialize<List<MailRewardDto>>(r.GetString(5), CatalogJson.Options) ?? [];
        return new(
            r.GetString(0),
            r.GetString(1),
            r.GetString(2),
            r.GetString(3),
            r.GetString(4),
            rewards,
            r.GetInt64(6),
            r.IsDBNull(7) ? null : r.GetInt64(7),
            r.IsDBNull(8) ? null : r.GetInt64(8),
            r.IsDBNull(9) ? null : r.GetString(9));
    }
}
