using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

public sealed class MailConflictException(string message) : Exception(message);

public sealed record StoredMail(
    string Id,
    string Username,
    string Sender,
    string Subject,
    string Body,
    IReadOnlyList<MailRewardDto> Rewards,
    long CreatedAt,
    long? ReadAt,
    long? ClaimedAt,
    string? ClaimReceipt);

public sealed record SendMailResult(string MailId, bool Replayed, long CreatedAt);
public sealed record ClaimMailResult(MailDetailDto Mail, bool AlreadyClaimed, bool Removed, PlayerProfileSnapshot Profile);

public interface IMailboxRepository
{
    void Initialize();
    Task<int> CleanupExpiredAsync(long nowSeconds, CancellationToken ct);
    Task<SendMailResult> SendAsync(string requestId, string payloadHash, string username, string sender, string subject, string body, IReadOnlyList<MailRewardDto> rewards, long nowSeconds, CancellationToken ct);
    Task<MailboxListResponse> ListAsync(string username, int offset, int limit, string filter, long nowSeconds, CancellationToken ct);
    Task<(MailDetailDto Mail, int Unread)> ReadAsync(string username, string mailId, long nowSeconds, CancellationToken ct);
    Task<StoredMail?> GetAsync(string username, string mailId, CancellationToken ct);
    Task<StoredMail> MarkClaimedAsync(string username, string mailId, string receiptId, long nowSeconds, CancellationToken ct);
    Task<bool> DeleteAsync(string username, string mailId, long nowSeconds, CancellationToken ct);
    Task<MailDeleteReadResponse> DeleteReadAsync(string username, long nowSeconds, CancellationToken ct);
}

public sealed class MailboxService(
    IMailboxRepository repository,
    IAccountRepository accounts,
    IPlayerProfiles profiles,
    ISourceTables tables)
{
    private const string DefaultSender = "Quản trị hệ thống";

    public async Task<SendMailResult> AdminSendAsync(AdminSendMailRequest request, CancellationToken ct)
    {
        string requestId = (request.RequestId ?? "").Trim();
        if (requestId.Length is < 1 or > 64 || requestId.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')))
            throw new ArgumentException("requestId phải dài 1–64 ký tự (a-z, A-Z, 0-9, -, _).");

        string username = (request.Username ?? "").Trim();
        if (username.Length is < 3 or > 32)
            throw new ArgumentException("Tên tài khoản người nhận không hợp lệ.");

        if (await accounts.FindAsync(username, ct) is null)
            throw new KeyNotFoundException($"Không tìm thấy tài khoản '{username}'.");

        string sender = string.IsNullOrWhiteSpace(request.Sender) ? DefaultSender : request.Sender.Trim();
        if (sender.Length > 60) throw new ArgumentException("Tên người gửi tối đa 60 ký tự.");

        string subject = (request.Subject ?? "").Trim();
        if (subject.Length is < 1 or > 120) throw new ArgumentException("Tiêu đề thư phải từ 1 đến 120 ký tự.");

        string body = (request.Body ?? "").Trim();
        if (body.Length > 1000) throw new ArgumentException("Nội dung thư tối đa 1000 ký tự.");

        var rewards = MailRules.ValidateAndNormalizeRewards(request.Rewards, tables);
        string canonical = JsonSerializer.Serialize(new { username, sender, subject, body, rewards }, CatalogJson.Options);
        string payloadHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return await repository.SendAsync(requestId, payloadHash, username, sender, subject, body, rewards, now, ct);
    }

    public Task<MailboxListResponse> ListAsync(string username, int offset, int limit, string filter, CancellationToken ct)
    {
        int safeOffset = Math.Max(0, offset);
        int safeLimit = Math.Clamp(limit, 1, 30);
        string safeFilter = string.Equals(filter, "unread", StringComparison.OrdinalIgnoreCase) ? "unread" : "all";
        return repository.ListAsync(username, safeOffset, safeLimit, safeFilter, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), ct);
    }

    public Task<(MailDetailDto Mail, int Unread)> ReadAsync(string username, string mailId, CancellationToken ct)
    {
        ValidateMailId(mailId);
        return repository.ReadAsync(username, mailId, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), ct);
    }

    public async Task<ClaimMailResult> ClaimAsync(string username, string mailId, CancellationToken ct)
    {
        ValidateMailId(mailId);
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        await repository.CleanupExpiredAsync(now, ct);

        var mail = await repository.GetAsync(username, mailId, ct)
            ?? throw new KeyNotFoundException("Không tìm thấy thư hoặc thư đã hết hạn.");

        if (mail.Rewards.Count == 0 || mail.ClaimedAt is not null)
        {
            var currentProfile = profiles.Get(username);
            return new(ToDetail(mail), AlreadyClaimed: true, Removed: false, currentProfile);
        }

        string operationId = "mail-claim-" + mail.Id;
        string fingerprint = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
            JsonSerializer.Serialize(new { mail.Id, mail.Rewards }, CatalogJson.Options))));

        // Execute reward grant atomically inside player profile transaction with durable game_receipts idempotency.
        var snapshot = profiles.Get(username);
        var execResult = profiles.Execute(username, new ProfileCommand(snapshot.State.Revision, operationId, 60001, ""), fingerprint, state =>
        {
            MailRules.ApplyRewardsAtomic(state, mail.Rewards, tables);
            return [];
        });

        var updated = await repository.MarkClaimedAsync(username, mail.Id, operationId, now, ct);
        return new(ToDetail(updated), AlreadyClaimed: execResult.Replayed, Removed: false, execResult.Profile);
    }

    public async Task DeleteAsync(string username, string mailId, CancellationToken ct)
    {
        ValidateMailId(mailId);
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        if (!await repository.DeleteAsync(username, mailId, now, ct))
            throw new KeyNotFoundException("Không tìm thấy thư.");
    }

    public Task<MailDeleteReadResponse> DeleteReadAsync(string username, CancellationToken ct) =>
        repository.DeleteReadAsync(username, DateTimeOffset.UtcNow.ToUnixTimeSeconds(), ct);

    public static void ValidateMailId(string mailId)
    {
        if (string.IsNullOrEmpty(mailId) || mailId.Length > 64 || mailId.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')))
            throw new ArgumentException("Mã thư không hợp lệ.");
    }

    public static MailSummaryDto ToSummary(StoredMail m)
    {
        bool hasRewards = m.Rewards.Count > 0;
        bool claimed = !hasRewards || m.ClaimedAt is not null;
        long? expiresAt = m.ClaimedAt is { } ca ? ca + MailRules.ClaimRetentionSeconds : null;
        return new(m.Id, m.Sender, m.Subject, m.CreatedAt, m.ReadAt is not null, claimed, m.ClaimedAt, expiresAt, hasRewards);
    }

    public static MailDetailDto ToDetail(StoredMail m)
    {
        bool hasRewards = m.Rewards.Count > 0;
        bool claimed = !hasRewards || m.ClaimedAt is not null;
        long? expiresAt = m.ClaimedAt is { } ca ? ca + MailRules.ClaimRetentionSeconds : null;
        return new(m.Id, m.Sender, m.Subject, m.Body, m.Rewards, m.CreatedAt, m.ReadAt is not null, claimed, m.ClaimedAt, expiresAt);
    }
}
