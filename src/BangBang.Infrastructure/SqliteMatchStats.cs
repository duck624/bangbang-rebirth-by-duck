using System.Globalization;
using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using Microsoft.Data.Sqlite;

namespace BangBang.Infrastructure;

public sealed class SqliteMatchStats(string path) : IMatchStatsRepository
{
    private readonly string _cs = new SqliteConnectionStringBuilder { DataSource = path }.ToString();

    public void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var c = new SqliteConnection(_cs);
        c.Open();
        using var cmd = c.CreateCommand();
        cmd.CommandText = """
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS match_history(
                match_id TEXT PRIMARY KEY,
                room_mode TEXT NOT NULL,
                team_size INTEGER NOT NULL,
                map_id INTEGER NOT NULL,
                winner_camp INTEGER NOT NULL,
                duration_sec INTEGER NOT NULL,
                finished_at INTEGER NOT NULL,
                participant_ids TEXT NOT NULL,
                participants_json TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS match_history_finished_idx ON match_history(finished_at DESC, match_id DESC);
            CREATE TABLE IF NOT EXISTS player_pvp_stats(
                account_id INTEGER PRIMARY KEY,
                username TEXT NOT NULL,
                display_name TEXT NOT NULL,
                wins INTEGER NOT NULL DEFAULT 0,
                losses INTEGER NOT NULL DEFAULT 0,
                draws INTEGER NOT NULL DEFAULT 0,
                kills INTEGER NOT NULL DEFAULT 0,
                deaths INTEGER NOT NULL DEFAULT 0,
                assists INTEGER NOT NULL DEFAULT 0,
                rating INTEGER NOT NULL DEFAULT 1000,
                updated_at INTEGER NOT NULL);
            CREATE INDEX IF NOT EXISTS player_pvp_stats_rank_idx ON player_pvp_stats(wins DESC, updated_at ASC);
            """;
        cmd.ExecuteNonQuery();
    }

    public async Task<bool> RecordMatchAsync(MatchHistoryRecord record, CancellationToken ct)
    {
        string participantIds = MatchStatsRules.FormatParticipantIds(record.Participants);
        string participantsJson = JsonSerializer.Serialize(record.Participants, CatalogJson.Options);

        await using var c = new SqliteConnection(_cs);
        await c.OpenAsync(ct);
        await using var tx = c.BeginTransaction(deferred: false);

        int inserted;
        await using (var ins = c.CreateCommand())
        {
            ins.Transaction = tx;
            ins.CommandText =
                "INSERT OR IGNORE INTO match_history(match_id, room_mode, team_size, map_id, winner_camp, duration_sec, finished_at, participant_ids, participants_json) " +
                "VALUES(@mid, @mode, @ts, @map, @win, @dur, @fin, @pids, @pjson)";
            ins.Parameters.AddWithValue("@mid", record.MatchId);
            ins.Parameters.AddWithValue("@mode", record.RoomMode);
            ins.Parameters.AddWithValue("@ts", record.TeamSize);
            ins.Parameters.AddWithValue("@map", record.MapId);
            ins.Parameters.AddWithValue("@win", record.WinnerCamp);
            ins.Parameters.AddWithValue("@dur", record.DurationSec);
            ins.Parameters.AddWithValue("@fin", record.FinishedAt);
            ins.Parameters.AddWithValue("@pids", participantIds);
            ins.Parameters.AddWithValue("@pjson", participantsJson);
            inserted = await ins.ExecuteNonQueryAsync(ct);
        }

        if (inserted == 0)
        {
            await tx.CommitAsync(ct);
            return false;
        }

        if (string.Equals(record.RoomMode, "pvp", StringComparison.Ordinal))
        {
            foreach (var p in record.Participants)
            {
                int w = p.Result == "win" ? 1 : 0;
                int l = p.Result == "loss" ? 1 : 0;
                int d = p.Result == "draw" ? 1 : 0;
                await using var up = c.CreateCommand();
                up.Transaction = tx;
                up.CommandText =
                    "INSERT INTO player_pvp_stats(account_id, username, display_name, wins, losses, draws, kills, deaths, assists, rating, updated_at) " +
                    "VALUES(@aid, @u, @dn, @w, @l, @d, @k, @dt, @a, @rat, @upd) " +
                    "ON CONFLICT(account_id) DO UPDATE SET " +
                    "username=excluded.username, display_name=excluded.display_name, " +
                    "wins=player_pvp_stats.wins+excluded.wins, losses=player_pvp_stats.losses+excluded.losses, " +
                    "draws=player_pvp_stats.draws+excluded.draws, kills=player_pvp_stats.kills+excluded.kills, " +
                    "deaths=player_pvp_stats.deaths+excluded.deaths, assists=player_pvp_stats.assists+excluded.assists, " +
                    "updated_at=MAX(player_pvp_stats.updated_at, excluded.updated_at)";
                up.Parameters.AddWithValue("@aid", p.AccountId);
                up.Parameters.AddWithValue("@u", p.Username);
                up.Parameters.AddWithValue("@dn", p.DisplayName);
                up.Parameters.AddWithValue("@w", w);
                up.Parameters.AddWithValue("@l", l);
                up.Parameters.AddWithValue("@d", d);
                up.Parameters.AddWithValue("@k", p.Kills);
                up.Parameters.AddWithValue("@dt", p.Deaths);
                up.Parameters.AddWithValue("@a", p.Assists);
                up.Parameters.AddWithValue("@rat", MatchStatsRules.DefaultRating);
                up.Parameters.AddWithValue("@upd", record.FinishedAt);
                await up.ExecuteNonQueryAsync(ct);
            }
        }

        await tx.CommitAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<PlayerMatchHistoryEntryDto>> GetHistoryAsync(long accountId, int limit, string filter, CancellationToken ct)
    {
        string needle = $"%,{accountId.ToString(CultureInfo.InvariantCulture)},%";
        string sql = filter is "pvp" or "bot"
            ? "SELECT match_id, room_mode, team_size, map_id, duration_sec, finished_at, participants_json " +
              "FROM match_history WHERE participant_ids LIKE @needle AND room_mode=@mode ORDER BY finished_at DESC, match_id DESC LIMIT @lim"
            : "SELECT match_id, room_mode, team_size, map_id, duration_sec, finished_at, participants_json " +
              "FROM match_history WHERE participant_ids LIKE @needle ORDER BY finished_at DESC, match_id DESC LIMIT @lim";

        var list = new List<PlayerMatchHistoryEntryDto>();
        await using var c = new SqliteConnection(_cs);
        await c.OpenAsync(ct);
        await using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        cmd.Parameters.AddWithValue("@needle", needle);
        if (filter is "pvp" or "bot") cmd.Parameters.AddWithValue("@mode", filter);
        cmd.Parameters.AddWithValue("@lim", limit);

        await using var rdr = await cmd.ExecuteReaderAsync(ct);
        while (await rdr.ReadAsync(ct))
        {
            var parts = JsonSerializer.Deserialize<List<MatchParticipantRecord>>(rdr.GetString(6), CatalogJson.Options) ?? [];
            var self = parts.FirstOrDefault(p => p.AccountId == accountId);
            if (self is null) continue;
            list.Add(new(
                rdr.GetString(0),
                rdr.GetString(1),
                rdr.GetInt32(2),
                rdr.GetInt32(3),
                self.TankId,
                self.Camp,
                self.Kills,
                self.Deaths,
                self.Assists,
                self.Result,
                rdr.GetInt32(4),
                rdr.GetInt64(5)));
        }
        return list;
    }

    public async Task<LeaderboardResponseDto> GetLeaderboardAsync(long selfAccountId, int limit, CancellationToken ct)
    {
        var rows = new List<StoredPvpStatRow>();
        await using var c = new SqliteConnection(_cs);
        await c.OpenAsync(ct);
        await using var cmd = c.CreateCommand();
        cmd.CommandText =
            "SELECT account_id, display_name, wins, losses, draws, kills, deaths, assists, rating, updated_at " +
            "FROM player_pvp_stats WHERE (wins + losses + draws) >= 1";
        await using var rdr = await cmd.ExecuteReaderAsync(ct);
        while (await rdr.ReadAsync(ct))
        {
            rows.Add(new(
                rdr.GetInt64(0),
                rdr.GetString(1),
                rdr.GetInt32(2),
                rdr.GetInt32(3),
                rdr.GetInt32(4),
                rdr.GetInt32(5),
                rdr.GetInt32(6),
                rdr.GetInt32(7),
                rdr.GetInt32(8),
                rdr.GetInt64(9)));
        }
        return MatchStatsRules.BuildLeaderboard(rows, selfAccountId, limit);
    }
}
