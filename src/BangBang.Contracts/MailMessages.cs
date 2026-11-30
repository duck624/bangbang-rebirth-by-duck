using System.Text.Json.Serialization;

namespace BangBang.Contracts;

public sealed record MailRewardDto(
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("quantity")] int Quantity);

public sealed record AdminMailRewardInput(
    [property: JsonPropertyName("kind")] string? Kind,
    [property: JsonPropertyName("id")] string? Id,
    [property: JsonPropertyName("quantity")] int Quantity);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AdminSendMailRequest(
    [property: JsonPropertyName("requestId")] string? RequestId,
    [property: JsonPropertyName("username")] string? Username,
    [property: JsonPropertyName("sender")] string? Sender,
    [property: JsonPropertyName("subject")] string? Subject,
    [property: JsonPropertyName("body")] string? Body,
    [property: JsonPropertyName("rewards")] IReadOnlyList<AdminMailRewardInput>? Rewards);

public sealed record MailSummaryDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("sender")] string Sender,
    [property: JsonPropertyName("subject")] string Subject,
    [property: JsonPropertyName("created_at")] long CreatedAt,
    [property: JsonPropertyName("read")] bool Read,
    [property: JsonPropertyName("claimed")] bool Claimed,
    [property: JsonPropertyName("claimed_at")] long? ClaimedAt,
    [property: JsonPropertyName("expires_at")] long? ExpiresAt,
    [property: JsonPropertyName("has_rewards")] bool HasRewards);

public sealed record MailDetailDto(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("sender")] string Sender,
    [property: JsonPropertyName("subject")] string Subject,
    [property: JsonPropertyName("body")] string Body,
    [property: JsonPropertyName("rewards")] IReadOnlyList<MailRewardDto> Rewards,
    [property: JsonPropertyName("created_at")] long CreatedAt,
    [property: JsonPropertyName("read")] bool Read,
    [property: JsonPropertyName("claimed")] bool Claimed,
    [property: JsonPropertyName("claimed_at")] long? ClaimedAt,
    [property: JsonPropertyName("expires_at")] long? ExpiresAt);

public sealed record MailboxListResponse(
    [property: JsonPropertyName("rows")] IReadOnlyList<MailSummaryDto> Rows,
    [property: JsonPropertyName("offset")] int Offset,
    [property: JsonPropertyName("limit")] int Limit,
    [property: JsonPropertyName("total")] int Total,
    [property: JsonPropertyName("total_inbox")] int TotalInbox,
    [property: JsonPropertyName("unread")] int Unread,
    [property: JsonPropertyName("pending")] int Pending,
    [property: JsonPropertyName("server_time")] long ServerTime);

public sealed record MailDeleteReadResponse(
    [property: JsonPropertyName("deleted")] IReadOnlyList<string> Deleted,
    [property: JsonPropertyName("kept_unclaimed")] int KeptUnclaimed);
