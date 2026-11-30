using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using BangBang.Domain;

[assembly: InternalsVisibleTo("BangBang.Checks")]

namespace BangBang.Application;

public sealed class ChatValidationException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public sealed record ChatInviteCard(
    [property: JsonPropertyName("room_id")] int RoomId,
    [property: JsonPropertyName("room_name")] string RoomName,
    [property: JsonPropertyName("map_id")] int MapId,
    [property: JsonPropertyName("map_name")] string MapName,
    [property: JsonPropertyName("mode_label")] string ModeLabel,
    [property: JsonPropertyName("room_mode")] string RoomMode,
    [property: JsonPropertyName("team_size")] int TeamSize,
    [property: JsonPropertyName("humans")] int Humans,
    [property: JsonPropertyName("capacity")] int Capacity);

public sealed record ChatMessageItem(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("channel")] string Channel,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("room_id")] int? RoomId,
    [property: JsonPropertyName("sender_account_id")] long SenderAccountId,
    [property: JsonPropertyName("sender_name")] string SenderName,
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("created_at")] long CreatedAtMs,
    [property: JsonPropertyName("invite")] ChatInviteCard? Invite = null);

public sealed class ChatRingBuffer(int capacity = NativeChatRules.HistoryCapacity)
{
    private readonly Queue<ChatMessageItem> _items = new(capacity);

    public int Count => _items.Count;

    public void Add(ChatMessageItem item)
    {
        if (_items.Count >= capacity) _items.Dequeue();
        _items.Enqueue(item);
    }

    public ChatMessageItem[] Snapshot() => [.. _items];
}

public static class NativeChatRules
{
    public const int HistoryCapacity = 50;
    public const int MaxMessageLength = 200;
    public const long ChatCooldownMs = 2_000;
    public const long InviteCooldownMs = 10_000;
    public const int ChatPushMessageId = 60010;

    /// <summary>
    /// Normalizes and validates chat text per BA-003 BR-CH-02:
    /// strips control characters (\r, \n, \t, \0, etc.), trims outer whitespace,
    /// rejects empty (CH-01) and >200 characters (CH-02).
    /// </summary>
    public static string NormalizeAndValidateText(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            throw new ChatValidationException("CH-01", "Nội dung tin nhắn không được để trống.");

        var sb = new StringBuilder(raw.Length);
        foreach (char c in raw)
        {
            if (char.IsControl(c))
            {
                if (c is '\r' or '\n' or '\t') sb.Append(' ');
                continue;
            }
            sb.Append(c);
        }

        string normalized = sb.ToString().Trim();
        if (normalized.Length == 0)
            throw new ChatValidationException("CH-01", "Nội dung tin nhắn không được để trống.");
        if (normalized.Length > MaxMessageLength)
            throw new ChatValidationException("CH-02", "Tin nhắn tối đa 200 ký tự.");
        return normalized;
    }

    public static string SenderDisplayName(PlayerProfileSnapshot profile) =>
        !string.IsNullOrWhiteSpace(profile.State.Name) ? profile.State.Name.Trim() : profile.Username;

    public static string DifficultyLabel(string? difficulty) => difficulty switch
    {
        "easy" => "Dễ",
        "hard" => "Khó",
        _ => "Thường"
    };

    public static string ModeLabel(MatchRoom room)
    {
        int size = room.TeamSize is >= 1 and <= 5 ? room.TeamSize : room.MaxSlotsPerCamp;
        return room.IsBotMode
            ? $"{size}v{size} Bot · {DifficultyLabel(room.BotDifficulty)}"
            : $"PvP {size}v{size}";
    }
}
