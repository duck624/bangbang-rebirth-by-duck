using System.Text.Json.Serialization;

namespace BangBang.Contracts;

public sealed record MatchParticipantRecord(
    [property: JsonPropertyName("account_id")] long AccountId,
    [property: JsonPropertyName("username")] string Username,
    [property: JsonPropertyName("display_name")] string DisplayName,
    [property: JsonPropertyName("tank_id")] int TankId,
    [property: JsonPropertyName("camp")] int Camp,
    [property: JsonPropertyName("kills")] int Kills,
    [property: JsonPropertyName("deaths")] int Deaths,
    [property: JsonPropertyName("assists")] int Assists,
    [property: JsonPropertyName("result")] string Result);

public sealed record MatchHistoryRecord(
    [property: JsonPropertyName("match_id")] string MatchId,
    [property: JsonPropertyName("room_mode")] string RoomMode,
    [property: JsonPropertyName("team_size")] int TeamSize,
    [property: JsonPropertyName("map_id")] int MapId,
    [property: JsonPropertyName("winner_camp")] int WinnerCamp,
    [property: JsonPropertyName("duration_sec")] int DurationSec,
    [property: JsonPropertyName("finished_at")] long FinishedAt,
    [property: JsonPropertyName("participants")] IReadOnlyList<MatchParticipantRecord> Participants);

public sealed record PlayerMatchHistoryEntryDto(
    [property: JsonPropertyName("match_id")] string MatchId,
    [property: JsonPropertyName("room_mode")] string RoomMode,
    [property: JsonPropertyName("team_size")] int TeamSize,
    [property: JsonPropertyName("map_id")] int MapId,
    [property: JsonPropertyName("tank_id")] int TankId,
    [property: JsonPropertyName("camp")] int Camp,
    [property: JsonPropertyName("kills")] int Kills,
    [property: JsonPropertyName("deaths")] int Deaths,
    [property: JsonPropertyName("assists")] int Assists,
    [property: JsonPropertyName("result")] string Result,
    [property: JsonPropertyName("duration_sec")] int DurationSec,
    [property: JsonPropertyName("finished_at")] long FinishedAt);

public sealed record LeaderboardEntryDto(
    [property: JsonPropertyName("rank")] int Rank,
    [property: JsonPropertyName("account_id")] long AccountId,
    [property: JsonPropertyName("display_name")] string DisplayName,
    [property: JsonPropertyName("wins")] int Wins,
    [property: JsonPropertyName("losses")] int Losses,
    [property: JsonPropertyName("draws")] int Draws,
    [property: JsonPropertyName("matches")] int Matches,
    [property: JsonPropertyName("win_rate")] double WinRate,
    [property: JsonPropertyName("kills")] int Kills,
    [property: JsonPropertyName("deaths")] int Deaths,
    [property: JsonPropertyName("assists")] int Assists,
    [property: JsonPropertyName("kda")] double Kda,
    [property: JsonPropertyName("rating")] int Rating,
    [property: JsonPropertyName("updated_at")] long UpdatedAt);

public sealed record LeaderboardResponseDto(
    [property: JsonPropertyName("entries")] IReadOnlyList<LeaderboardEntryDto> Entries,
    [property: JsonPropertyName("self")] LeaderboardEntryDto? Self);

public sealed record MatchHistoryResponseDto(
    [property: JsonPropertyName("matches")] IReadOnlyList<PlayerMatchHistoryEntryDto> Matches);
