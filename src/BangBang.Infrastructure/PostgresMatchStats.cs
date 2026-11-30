using System.Globalization;
using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using Npgsql;

namespace BangBang.Infrastructure;

public sealed class PostgresMatchStats(NpgsqlDataSource source) : IMatchStatsRepository
{
    public void Initialize() => PostgresDatabase.Initialize(source);

    public async Task<bool> RecordMatchAsync(MatchHistoryRecord record, CancellationToken ct)
    {
        string participantIds = MatchStatsRules.FormatParticipantIds(record.Participants);
        string participantsJson = JsonSerializer.Serialize(record.Participants, CatalogJson.Options);

        await using var c = await source.OpenConnectionAsync(ct);
        await using var tx = await c.BeginTransactionAsync(ct);

        int inserted;
        await using (var ins = new NpgsqlCommand(
            "INSERT INTO match_history(match_id, room_mode, team_size, map_id, winner_camp, duration_sec, finished_at, participant_ids, participants_json) " +
            "VALUES(@mid, @mode, @ts, @map, @win, @dur, @fin, @pids, @pjson) ON CONFLICT (match_id) DO NOTHING", c, tx))
        {
            ins.Parameters.AddWithValue("mid", record.MatchId);
            ins.Parameters.AddWithValue("mode", record.RoomMode);
            ins.Parameters.AddWithValue("ts", record.TeamSize);
            ins.Parameters.AddWithValue("map", record.MapId);
            ins.Parameters.AddWithValue("win", record.WinnerCamp);
            ins.Parameters.AddWithValue("dur", record.DurationSec);
            ins.Parameters.AddWithValue("fin", record.FinishedAt);
            ins.Parameters.AddWithValue("pids", participantIds);
            ins.Parameters.AddWithValue("pjson", participantsJson);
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
                await using var up = new NpgsqlCommand(
                    "INSERT INTO player_pvp_stats(account_id, username, display_name, wins, losses, draws, kills, deaths, assists, rating, updated_at) " +
                    "VALUES(@aid, @u, @dn, @w, @l, @d, @k, @dt, @a, @rat, @upd) " +
                    "ON CONFLICT (account_id) DO UPDATE SET " +
                    "username=EXCLUDED.username, display_name=EXCLUDED.display_name, " +
                    "wins=player_pvp_stats.wins+EXCLUDED.wins, losses=player_pvp_stats.losses+EXCLUDED.losses, " +
                    "draws=player_pvp_stats.draws+EXCLUDED.draws, kills=player_pvp_stats.kills+EXCLUDED.kills, " +
                    "deaths=player_pvp_stats.deaths+EXCLUDED.deaths, assists=player_pvp_stats.assists+EXCLUDED.assists, " +
                    "updated_at=GREATEST(player_pvp_stats.updated_at, EXCLUDED.updated_at)", c, tx);
                up.Parameters.AddWithValue("aid", p.AccountId);
                up.Parameters.AddWithValue("u", p.Username);
                up.Parameters.AddWithValue("dn", p.DisplayName);
                up.Parameters.AddWithValue("w", w);
                up.Parameters.AddWithValue("l", l);
                up.Parameters.AddWithValue("d", d);
                up.Parameters.AddWithValue("k", p.Kills);
                up.Parameters.AddWithValue("dt", p.Deaths);
                up.Parameters.AddWithValue("a", p.Assists);
                up.Parameters.AddWithValue("rat", MatchStatsRules.DefaultRating);
                up.Parameters.AddWithValue("upd", record.FinishedAt);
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
        await using var c = await source.OpenConnectionAsync(ct);
        await using var cmd = new NpgsqlCommand(sql, c);
        cmd.Parameters.AddWithValue("needle", needle);
        if (filter is "pvp" or "bot") cmd.Parameters.AddWithValue("mode", filter);
        cmd.Parameters.AddWithValue("lim", limit);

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
        await using var c = await source.OpenConnectionAsync(ct);
        await using (var cmd = new NpgsqlCommand(
            "SELECT account_id, display_name, wins, losses, draws, kills, deaths, assists, rating, updated_at " +
            "FROM player_pvp_stats WHERE (wins + losses + draws) >= 1", c))
        {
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
        }
        return MatchStatsRules.BuildLeaderboard(rows, selfAccountId, limit);
    }
}
