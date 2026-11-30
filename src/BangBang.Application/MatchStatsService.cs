using System.Globalization;
using System.Threading.Channels;
using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

public sealed record StoredPvpStatRow(
    long AccountId,
    string DisplayName,
    int Wins,
    int Losses,
    int Draws,
    int Kills,
    int Deaths,
    int Assists,
    int Rating,
    long UpdatedAt);

public interface IMatchStatsRepository
{
    void Initialize();
    Task<bool> RecordMatchAsync(MatchHistoryRecord record, CancellationToken ct);
    Task<IReadOnlyList<PlayerMatchHistoryEntryDto>> GetHistoryAsync(long accountId, int limit, string filter, CancellationToken ct);
    Task<LeaderboardResponseDto> GetLeaderboardAsync(long selfAccountId, int limit, CancellationToken ct);
}

public static class MatchStatsRules
{
    public const int MinDurationSeconds = 60;
    public const int MaxHistoryLimit = 20;
    public const int MaxLeaderboardLimit = 20;
    public const int DefaultRating = 1000;

    public static bool IsOfficialPvpMap(int mapId) =>
        mapId != 101 && mapId < 200 && NativeBattleSession.MapIds.Contains(mapId);

    public static int ClampLimit(int? raw, int max = MaxHistoryLimit) =>
        Math.Clamp(raw ?? max, 1, max);

    public static string NormalizeFilter(string? raw) => (raw ?? "all").Trim().ToLowerInvariant() switch
    {
        "pvp" => "pvp",
        "bot" => "bot",
        _ => "all"
    };

    public static string FormatParticipantIds(IReadOnlyList<MatchParticipantRecord> participants) =>
        participants.Count == 0
            ? ","
            : "," + string.Join(',', participants.Select(p => p.AccountId.ToString(CultureInfo.InvariantCulture)).Distinct()) + ",";

    public static double ComputeWinRate(int wins, int matches) =>
        matches <= 0 ? 0.0 : Math.Round(wins * 100.0 / matches, 2, MidpointRounding.AwayFromZero);

    public static double ComputeKda(int kills, int deaths, int assists) =>
        Math.Round((kills + assists) / (double)Math.Max(1, deaths), 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Builds an authoritative MatchHistoryRecord when a match finishes per BA-004 BR-ST-02 & BR-ST-03.
    /// Returns null if duration &lt; 60s, map is not one of the 22 official PvP maps, or no human played.
    /// </summary>
    public static MatchHistoryRecord? TryBuildRecord(
        string matchId,
        int mapId,
        int teamSize,
        int winnerCamp,
        int durationSec,
        long finishedAtSeconds,
        IReadOnlyList<MatchParticipantRecord> humanParticipants,
        int botCount)
    {
        if (string.IsNullOrWhiteSpace(matchId)) return null;
        if (durationSec < MinDurationSeconds) return null;
        if (!IsOfficialPvpMap(mapId)) return null;
        if (humanParticipants.Count == 0) return null;

        bool hasCamp1 = humanParticipants.Any(p => p.Camp == 1);
        bool hasCamp2 = humanParticipants.Any(p => p.Camp == 2);
        string roomMode = botCount == 0 && hasCamp1 && hasCamp2 ? "pvp" : "bot";
        int normalizedTeamSize = Math.Clamp(teamSize > 0 ? teamSize : Math.Max(1, humanParticipants.Count), 1, 5);

        return new(
            matchId.Trim(),
            roomMode,
            normalizedTeamSize,
            mapId,
            winnerCamp is 1 or 2 ? winnerCamp : 0,
            durationSec,
            finishedAtSeconds,
            humanParticipants);
    }

    public static string ResultForCamp(int camp, int winnerCamp) =>
        winnerCamp is 1 or 2 ? (camp == winnerCamp ? "win" : "loss") : "draw";

    /// <summary>
    /// Canonical BA-004 TC-ST-05 ranking:
    /// wins DESC -> win_rate DESC -> kda DESC -> updated_at ASC -> account_id ASC.
    /// Only players with >= 1 valid PvP match are ranked.
    /// </summary>
    public static LeaderboardResponseDto BuildLeaderboard(
        IEnumerable<StoredPvpStatRow> rows,
        long selfAccountId,
        int limit)
    {
        int capped = ClampLimit(limit, MaxLeaderboardLimit);
        var ordered = rows
            .Where(r => r.Wins + r.Losses + r.Draws >= 1)
            .OrderByDescending(r => r.Wins)
            .ThenByDescending(r => (double)r.Wins / Math.Max(1, r.Wins + r.Losses + r.Draws))
            .ThenByDescending(r => (r.Kills + r.Assists) / (double)Math.Max(1, r.Deaths))
            .ThenBy(r => r.UpdatedAt)
            .ThenBy(r => r.AccountId)
            .Select((r, idx) =>
            {
                int matches = r.Wins + r.Losses + r.Draws;
                return new LeaderboardEntryDto(
                    Rank: idx + 1,
                    AccountId: r.AccountId,
                    DisplayName: r.DisplayName,
                    Wins: r.Wins,
                    Losses: r.Losses,
                    Draws: r.Draws,
                    Matches: matches,
                    WinRate: ComputeWinRate(r.Wins, matches),
                    Kills: r.Kills,
                    Deaths: r.Deaths,
                    Assists: r.Assists,
                    Kda: ComputeKda(r.Kills, r.Deaths, r.Assists),
                    Rating: r.Rating,
                    UpdatedAt: r.UpdatedAt);
            })
            .ToList();

        var top = ordered.Take(capped).ToArray();
        var self = ordered.FirstOrDefault(e => e.AccountId == selfAccountId);
        return new(top, self);
    }
}

public sealed class MatchStatsService(
    IMatchStatsRepository repo,
    IPlayerProfiles profiles,
    Action<Exception?, string>? onError = null)
{
    private readonly Channel<MatchHistoryRecord> _queue = Channel.CreateBounded<MatchHistoryRecord>(
        new BoundedChannelOptions(256) { FullMode = BoundedChannelFullMode.Wait, SingleReader = true });
    private int _pendingWrites;

    public int PendingWrites => Math.Max(0, Volatile.Read(ref _pendingWrites));

    public void EnqueueMatch(MatchHistoryRecord record)
    {
        Interlocked.Increment(ref _pendingWrites);
        if (!_queue.Writer.TryWrite(record))
        {
            Interlocked.Decrement(ref _pendingWrites);
            onError?.Invoke(null, $"Match stats queue full or closed; dropped record {record.MatchId}.");
        }
    }

    public void CompleteAdding() => _queue.Writer.TryComplete();

    /// <summary>
    /// Continuously drains queued match results until the channel is completed (via CompleteAdding)
    /// or <paramref name="flushCt"/> expires. Passes <paramref name="flushCt"/> into DB writes so
    /// a single shutdown deadline bounds BOTH any in-flight DB write AND remaining queued items.
    /// </summary>
    public async Task DrainQueueAsync(CancellationToken flushCt)
    {
        try
        {
            await foreach (var record in _queue.Reader.ReadAllAsync(flushCt))
            {
                await ProcessQueuedRecordAsync(record, flushCt);
            }
        }
        catch (OperationCanceledException)
        {
            // Shutdown deadline expired: log how many queued records remain unpersisted.
            int remaining = PendingWrites;
            if (remaining > 0)
                onError?.Invoke(null, $"Match stats shutdown flush timed out with {remaining} unpersisted match record(s) remaining.");
        }
    }

    /// <summary>
    /// Closes the queue and applies a single total <paramref name="timeout"/> covering both
    /// any currently in-flight DB write and all remaining queued items before app shutdown.
    /// </summary>
    public async Task ShutdownAndFlushAsync(Task drainTask, CancellationTokenSource drainCts, TimeSpan timeout)
    {
        CompleteAdding();
        drainCts.CancelAfter(timeout);
        var completed = await Task.WhenAny(drainTask, Task.Delay(timeout + TimeSpan.FromMilliseconds(250)));
        if (completed == drainTask)
        {
            try { await drainTask; } catch (OperationCanceledException) { }
        }
        else
        {
            onError?.Invoke(null, $"Match stats shutdown flush exceeded hard cap ({timeout.TotalSeconds:0.#}s) with {PendingWrites} pending record(s).");
        }
    }

    private async Task ProcessQueuedRecordAsync(MatchHistoryRecord record, CancellationToken ct)
    {
        try
        {
            await RecordMatchSafeAsync(record, ct);
        }
        finally
        {
            Interlocked.Decrement(ref _pendingWrites);
        }
    }

    public async Task<bool> RecordMatchSafeAsync(MatchHistoryRecord record, CancellationToken ct)
    {
        try
        {
            return await repo.RecordMatchAsync(record, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            onError?.Invoke(null, $"Match stats write cancelled by shutdown deadline for {record.MatchId}; record not persisted.");
            return false;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            onError?.Invoke(ex, $"Failed to persist match stats for {record.MatchId}; battle session unaffected.");
            return false;
        }
    }

    public async Task<MatchHistoryResponseDto> GetHistoryAsync(string username, int? limit, string? filter, CancellationToken ct)
    {
        var profile = profiles.Get(username);
        var items = await repo.GetHistoryAsync(
            profile.AccountId,
            MatchStatsRules.ClampLimit(limit, MatchStatsRules.MaxHistoryLimit),
            MatchStatsRules.NormalizeFilter(filter),
            ct);
        return new(items);
    }

    public async Task<LeaderboardResponseDto> GetLeaderboardAsync(string username, int? limit, CancellationToken ct)
    {
        var profile = profiles.Get(username);
        return await repo.GetLeaderboardAsync(
            profile.AccountId,
            MatchStatsRules.ClampLimit(limit, MatchStatsRules.MaxLeaderboardLimit),
            ct);
    }
}
