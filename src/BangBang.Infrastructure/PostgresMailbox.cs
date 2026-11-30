using System.Globalization;
using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using Npgsql;

namespace BangBang.Infrastructure;

public sealed class PostgresMailbox(NpgsqlDataSource source) : IMailboxRepository
{
    public void Initialize() => PostgresDatabase.Initialize(source);

    public async Task<int> CleanupExpiredAsync(long nowSeconds, CancellationToken ct)
    {
        long cutoff = nowSeconds - MailRules.ClaimRetentionSeconds;
        await using var c = await source.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand("DELETE FROM player_mails WHERE claimed_at IS NOT NULL AND claimed_at <= @cutoff", c);
        cmd.Parameters.AddWithValue("cutoff", cutoff);
        return await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<SendMailResult> SendAsync(
        string requestId, string payloadHash, string username, string sender, string subject, string body,
        IReadOnlyList<MailRewardDto> rewards, long nowSeconds, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var tx = await c.BeginTransactionAsync(ct);

        // Lock recipient profile row so concurrent sends for the same user serialize cleanly.
        await using (var lockCmd = new NpgsqlCommand("SELECT 1 FROM profiles WHERE username=@u FOR UPDATE", c, tx))
        {
            lockCmd.Parameters.AddWithValue("u", username);
            if (await lockCmd.ExecuteScalarAsync(ct) is null)
                throw new KeyNotFoundException($"Không tìm thấy tài khoản '{username}'.");
        }

        // Check send idempotency receipt first (persists even after mail auto-cleanup).
        SendMailResult? replayed = null;
        await using (var recCmd = new NpgsqlCommand("SELECT payload_hash, mail_id, created_at FROM player_mail_sends WHERE request_id=@r", c, tx))
        {
            recCmd.Parameters.AddWithValue("r", requestId);
            await using var rdr = await recCmd.ExecuteReaderAsync(ct);
            if (await rdr.ReadAsync(ct))
            {
                string existingHash = rdr.GetString(0);
                string existingMailId = rdr.GetString(1);
                long existingCreatedAt = rdr.GetInt64(2);
                if (!string.Equals(existingHash, payloadHash, StringComparison.Ordinal))
                    throw new MailConflictException("requestId đã được dùng cho nội dung thư khác.");
                replayed = new(existingMailId, Replayed: true, existingCreatedAt);
            }
        }
        if (replayed is not null)
        {
            await tx.CommitAsync(ct);
            return replayed;
        }

        // Purge expired claimed mails for this user before checking 30-mail cap.
        long cutoff = nowSeconds - MailRules.ClaimRetentionSeconds;
        await using (var cleanCmd = new NpgsqlCommand("DELETE FROM player_mails WHERE username=@u AND claimed_at IS NOT NULL AND claimed_at <= @cutoff", c, tx))
        {
            cleanCmd.Parameters.AddWithValue("u", username);
            cleanCmd.Parameters.AddWithValue("cutoff", cutoff);
            await cleanCmd.ExecuteNonQueryAsync(ct);
        }

        await using (var cntCmd = new NpgsqlCommand("SELECT COUNT(*) FROM player_mails WHERE username=@u", c, tx))
        {
            cntCmd.Parameters.AddWithValue("u", username);
            long count = Convert.ToInt64(await cntCmd.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
            if (count >= MailRules.MailCapacity)
                throw new MailConflictException($"Hòm thư của '{username}' đã đầy ({MailRules.MailCapacity}/{MailRules.MailCapacity} thư).");
        }

        string mailId = "mail-" + Guid.NewGuid().ToString("N");
        string rewardsJson = JsonSerializer.Serialize(rewards, CatalogJson.Options);
        long? initialClaimed = rewards.Count == 0 ? null : (long?)null;

        await using (var insMail = new NpgsqlCommand(
            "INSERT INTO player_mails(id, username, sender, subject, body, rewards_json, created_at, read_at, claimed_at, claim_receipt) " +
            "VALUES(@id, @u, @s, @sub, @b, @rw, @ca, NULL, @cl, NULL)", c, tx))
        {
            insMail.Parameters.AddWithValue("id", mailId);
            insMail.Parameters.AddWithValue("u", username);
            insMail.Parameters.AddWithValue("s", sender);
            insMail.Parameters.AddWithValue("sub", subject);
            insMail.Parameters.AddWithValue("b", body);
            insMail.Parameters.AddWithValue("rw", rewardsJson);
            insMail.Parameters.AddWithValue("ca", nowSeconds);
            insMail.Parameters.AddWithValue("cl", (object?)initialClaimed ?? DBNull.Value);
            await insMail.ExecuteNonQueryAsync(ct);
        }

        await using (var insRec = new NpgsqlCommand(
            "INSERT INTO player_mail_sends(request_id, payload_hash, username, mail_id, created_at) VALUES(@r, @h, @u, @m, @ca)", c, tx))
        {
            insRec.Parameters.AddWithValue("r", requestId);
            insRec.Parameters.AddWithValue("h", payloadHash);
            insRec.Parameters.AddWithValue("u", username);
            insRec.Parameters.AddWithValue("m", mailId);
            insRec.Parameters.AddWithValue("ca", nowSeconds);
            await insRec.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
        return new(mailId, Replayed: false, nowSeconds);
    }

    public async Task<MailboxListResponse> ListAsync(string username, int offset, int limit, string filter, long nowSeconds, CancellationToken ct)
    {
        long cutoff = nowSeconds - MailRules.ClaimRetentionSeconds;
        await using var c = await source.OpenConnectionAsync(ct);
        await using (var clean = new NpgsqlCommand("DELETE FROM player_mails WHERE username=@u AND claimed_at IS NOT NULL AND claimed_at <= @cutoff", c))
        {
            clean.Parameters.AddWithValue("u", username);
            clean.Parameters.AddWithValue("cutoff", cutoff);
            await clean.ExecuteNonQueryAsync(ct);
        }

        var all = new List<StoredMail>();
        await using (var cmd = new NpgsqlCommand(
            "SELECT id, username, sender, subject, body, rewards_json, created_at, read_at, claimed_at, claim_receipt " +
            "FROM player_mails WHERE username=@u ORDER BY created_at DESC, id DESC", c))
        {
            cmd.Parameters.AddWithValue("u", username);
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
        await using var c = await source.OpenConnectionAsync(ct);
        await using (var upd = new NpgsqlCommand("UPDATE player_mails SET read_at=COALESCE(read_at, @now) WHERE id=@id AND username=@u", c))
        {
            upd.Parameters.AddWithValue("now", nowSeconds);
            upd.Parameters.AddWithValue("id", mailId);
            upd.Parameters.AddWithValue("u", username);
            await upd.ExecuteNonQueryAsync(ct);
        }

        var mail = await GetAsync(username, mailId, ct) ?? throw new KeyNotFoundException("Không tìm thấy thư.");
        await using var cntCmd = new NpgsqlCommand("SELECT COUNT(*) FROM player_mails WHERE username=@u AND read_at IS NULL", c);
        cntCmd.Parameters.AddWithValue("u", username);
        int unread = Convert.ToInt32(await cntCmd.ExecuteScalarAsync(ct), CultureInfo.InvariantCulture);
        return (MailboxService.ToDetail(mail), unread);
    }

    public async Task<StoredMail?> GetAsync(string username, string mailId, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(
            "SELECT id, username, sender, subject, body, rewards_json, created_at, read_at, claimed_at, claim_receipt " +
            "FROM player_mails WHERE id=@id AND username=@u", c);
        cmd.Parameters.AddWithValue("id", mailId);
        cmd.Parameters.AddWithValue("u", username);
        await using var rdr = await cmd.ExecuteReaderAsync(ct);
        return await rdr.ReadAsync(ct) ? ReadRow(rdr) : null;
    }

    public async Task<StoredMail> MarkClaimedAsync(string username, string mailId, string receiptId, long nowSeconds, CancellationToken ct)
    {
        await using var c = await source.OpenConnectionAsync(ct);
        await using (var upd = new NpgsqlCommand(
            "UPDATE player_mails SET read_at=COALESCE(read_at, @now), claimed_at=COALESCE(claimed_at, @now), claim_receipt=COALESCE(claim_receipt, @rec) " +
            "WHERE id=@id AND username=@u", c))
        {
            upd.Parameters.AddWithValue("now", nowSeconds);
            upd.Parameters.AddWithValue("rec", receiptId);
            upd.Parameters.AddWithValue("id", mailId);
            upd.Parameters.AddWithValue("u", username);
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

        await using var c = await source.OpenConnectionAsync(ct);
        await using var del = new NpgsqlCommand("DELETE FROM player_mails WHERE id=@id AND username=@u", c);
        del.Parameters.AddWithValue("id", mailId);
        del.Parameters.AddWithValue("u", username);
        return await del.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task<MailDeleteReadResponse> DeleteReadAsync(string username, long nowSeconds, CancellationToken ct)
    {
        await CleanupExpiredAsync(nowSeconds, ct);
        await using var c = await source.OpenConnectionAsync(ct);
        await using var tx = await c.BeginTransactionAsync(ct);

        var all = new List<StoredMail>();
        await using (var sel = new NpgsqlCommand(
            "SELECT id, username, sender, subject, body, rewards_json, created_at, read_at, claimed_at, claim_receipt " +
            "FROM player_mails WHERE username=@u FOR UPDATE", c, tx))
        {
            sel.Parameters.AddWithValue("u", username);
            await using var rdr = await sel.ExecuteReaderAsync(ct);
            while (await rdr.ReadAsync(ct)) all.Add(ReadRow(rdr));
        }

        var deletable = all.Where(m => m.ReadAt is not null && (m.Rewards.Count == 0 || m.ClaimedAt is not null)).Select(m => m.Id).ToList();
        int keptUnclaimed = all.Count(m => m.ReadAt is not null && m.Rewards.Count > 0 && m.ClaimedAt is null);

        foreach (string id in deletable)
        {
            await using var del = new NpgsqlCommand("DELETE FROM player_mails WHERE id=@id AND username=@u", c, tx);
            del.Parameters.AddWithValue("id", id);
            del.Parameters.AddWithValue("u", username);
            await del.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
        return new(deletable, keptUnclaimed);
    }

    private static StoredMail ReadRow(NpgsqlDataReader r)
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
