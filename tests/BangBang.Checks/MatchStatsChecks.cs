using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;
using Microsoft.Data.Sqlite;

static class MatchStatsChecks
{
    public static void Run(string repoRoot, Action<bool, string> check) =>
        RunAsync(repoRoot, check).GetAwaiter().GetResult();

    private static async Task RunAsync(string repoRoot, Action<bool, string> check)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "bb-stats-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "stats.sqlite3");

        try
        {
            var statsRepo = new SqliteMatchStats(dbPath);
            statsRepo.Initialize();

            // TC-ST-03: Short match (<60s), map 101, and PvE map (>=200) must be skipped completely
            var p1 = new MatchParticipantRecord(101, "st_u1", "Xa Thu 1", 10000077, 1, 5, 1, 2, "win");
            var p2 = new MatchParticipantRecord(102, "st_u2", "Xa Thu 2", 10000077, 2, 1, 5, 0, "loss");
            check(MatchStatsRules.TryBuildRecord("m-short", 19, 1, 1, 59, 1_700_000_000, [p1, p2], 0) is null,
                "TC-ST-03: match under 60 seconds (59s) skipped completely");
            check(MatchStatsRules.TryBuildRecord("m-101", 101, 1, 1, 120, 1_700_000_000, [p1, p2], 0) is null,
                "TC-ST-03: test map 101 skipped from stats/leaderboard");
            check(MatchStatsRules.TryBuildRecord("m-pve", 201, 1, 1, 120, 1_700_000_000, [p1], 5) is null,
                "TC-ST-03: PvE map 201 skipped from stats/leaderboard");

            // TC-ST-01: Valid PvP match (>=60s, 0 bots) records history + updates leaderboard
            var pvp1 = MatchStatsRules.TryBuildRecord("match-pvp-1", 19, 1, 1, 125, 1_700_000_100, [p1, p2], 0)!;
            check(pvp1.RoomMode == "pvp", "TC-ST-01: pure human match classified as room_mode=pvp");
            bool ins1 = await statsRepo.RecordMatchAsync(pvp1, default);
            check(ins1, "TC-ST-01: valid PvP match persisted");

            var lb1 = await statsRepo.GetLeaderboardAsync(101, 20, default);
            check(lb1.Entries.Count == 2
                && lb1.Entries[0].AccountId == 101 && lb1.Entries[0].Wins == 1 && lb1.Entries[0].WinRate == 100.0
                && lb1.Entries[1].AccountId == 102 && lb1.Entries[1].Wins == 0 && lb1.Entries[1].WinRate == 0.0
                && lb1.Self?.Rank == 1,
                "TC-ST-01: winner ranks #1 (wins=1, 100%) above loser (wins=0, 0%) with accurate Self rank");

            // TC-ST-06: Idempotency by match_id -> second call is a no-op and does not double-count
            bool insDup = await statsRepo.RecordMatchAsync(pvp1, default);
            var lbAfterDup = await statsRepo.GetLeaderboardAsync(101, 20, default);
            check(!insDup && lbAfterDup.Entries[0].Wins == 1 && lbAfterDup.Entries[0].Kills == 5,
                "TC-ST-06: duplicate match_id ignored without double-counting player_pvp_stats");

            // TC-ST-02: Co-op Bot match (>=60s) appears in personal history as "bot", NEVER updates leaderboard
            var botP1 = new MatchParticipantRecord(101, "st_u1", "Xa Thu 1", 10000077, 1, 12, 0, 4, "win");
            var botRec = MatchStatsRules.TryBuildRecord("match-bot-1", 19, 5, 1, 180, 1_700_000_200, [botP1], 9)!;
            check(botRec.RoomMode == "bot", "TC-ST-02: match with bots classified as room_mode=bot");
            await statsRepo.RecordMatchAsync(botRec, default);
            var lbAfterBot = await statsRepo.GetLeaderboardAsync(101, 20, default);
            var histBot = await statsRepo.GetHistoryAsync(101, 20, "bot", default);
            check(lbAfterBot.Entries[0].Wins == 1 && lbAfterBot.Entries[0].Kills == 5
                && histBot.Count == 1 && histBot[0].MatchId == "match-bot-1",
                "TC-ST-02: Co-op Bot match recorded in personal history without affecting PvP leaderboard");

            // TC-ST-04: Draw PvP match (>=60s) increments draws without changing wins or losses
            var d1 = new MatchParticipantRecord(101, "st_u1", "Xa Thu 1", 10000077, 1, 2, 2, 1, "draw");
            var d2 = new MatchParticipantRecord(102, "st_u2", "Xa Thu 2", 10000077, 2, 2, 2, 1, "draw");
            var drawRec = MatchStatsRules.TryBuildRecord("match-draw-1", 20, 1, 0, 180, 1_700_000_300, [d1, d2], 0)!;
            await statsRepo.RecordMatchAsync(drawRec, default);
            var lbAfterDraw = await statsRepo.GetLeaderboardAsync(101, 20, default);
            var u1Row = lbAfterDraw.Entries.Single(e => e.AccountId == 101);
            check(u1Row.Wins == 1 && u1Row.Losses == 0 && u1Row.Draws == 1 && u1Row.Matches == 2,
                "TC-ST-04: PvP draw >=60s increments draws without incrementing wins or losses");

            // TC-ST-05: Tie-breaker order: wins DESC -> win_rate DESC -> kda DESC -> updated_at ASC; 0-match excluded
            var tieRows = new StoredPvpStatRow[]
            {
                new(1, "ZeroMatch", 0, 0, 0, 0, 0, 0, 1000, 10),
                new(2, "TwoWinsLowWR", 2, 2, 0, 10, 2, 2, 1000, 100),   // wins=2, WR=50%
                new(3, "TwoWinsHighWR_LowKda", 2, 0, 0, 2, 2, 0, 1000, 100), // wins=2, WR=100%, KDA=1.0
                new(4, "TwoWinsHighWR_HighKda_Later", 2, 0, 0, 6, 1, 0, 1000, 200), // wins=2, WR=100%, KDA=6.0, t=200
                new(5, "TwoWinsHighWR_HighKda_Earlier", 2, 0, 0, 6, 1, 0, 1000, 150), // wins=2, WR=100%, KDA=6.0, t=150
                new(6, "ThreeWins", 3, 5, 0, 3, 10, 0, 1000, 300) // wins=3 -> #1
            };
            var ranked = MatchStatsRules.BuildLeaderboard(tieRows, 1, 20);
            var order = ranked.Entries.Select(e => e.AccountId).ToArray();
            check(order.SequenceEqual([6L, 5L, 4L, 3L, 2L]) && ranked.Self is null,
                "TC-ST-05: tie-breakers (wins -> win_rate -> kda -> updated_at) exact and 0-match player excluded");

            // TC-ST-07: 25 matches -> GetHistoryAsync(limit=20) returns strictly latest 20 descending + filters work
            for (int i = 0; i < 25; i++)
            {
                bool isBot = i % 2 == 0;
                var part = new MatchParticipantRecord(201, "st_u25", "Tester 25", 10000077, 1, i, 1, 0, "win");
                var opp = new MatchParticipantRecord(202, "st_opp", "Opp", 10000077, 2, 0, i, 0, "loss");
                var rec = MatchStatsRules.TryBuildRecord(
                    $"bulk-{i:D2}", 19, 1, 1, 90, 1_700_001_000 + i * 10,
                    isBot ? [part] : [part, opp],
                    isBot ? 1 : 0)!;
                await statsRepo.RecordMatchAsync(rec, default);
            }
            var hAll = await statsRepo.GetHistoryAsync(201, 20, "all", default);
            var hPvp = await statsRepo.GetHistoryAsync(201, 20, "pvp", default);
            var hBot = await statsRepo.GetHistoryAsync(201, 20, "bot", default);
            check(hAll.Count == 20 && hAll[0].MatchId == "bulk-24" && hAll[19].MatchId == "bulk-05"
                && hPvp.All(m => m.RoomMode == "pvp") && hPvp.Count == 12
                && hBot.All(m => m.RoomMode == "bot") && hBot.Count == 13,
                "TC-ST-07: 25 matches capped to latest 20 descending and pvp/bot filters exact");

            // BR-ST-05: DB failure inside RecordMatchSafeAsync never throws or blocks battle worker
            bool logged = false;
            var failingService = new MatchStatsService(new FailingStatsRepo(), new DummyProfiles(), (_, _) => logged = true);
            bool safeResult = await failingService.RecordMatchSafeAsync(pvp1, default);
            check(!safeResult && logged, "BR-ST-05: DB write error caught & logged safely without throwing");

            // Maintenance / graceful shutdown flush (Case A: completes within budget)
            var shutdownService = new MatchStatsService(statsRepo, new DummyProfiles());
            var shutRec = MatchStatsRules.TryBuildRecord("match-shutdown-flush", 17, 1, 1, 130, 1_700_009_000, [
                new(301, "sh_w", "Shutdown Winner", 10000077, 1, 6, 1, 1, "win"),
                new(302, "sh_l", "Shutdown Loser", 10000077, 2, 1, 6, 0, "loss")
            ], 0)!;
            using (var drainCts = new CancellationTokenSource())
            {
                shutdownService.EnqueueMatch(shutRec);
                check(shutdownService.PendingWrites == 1,
                    "BR-ST-05 [maintenance]: PendingWrites=1 while match result is queued (blocks safeToStop)");
                var drainTask = Task.Run(() => shutdownService.DrainQueueAsync(drainCts.Token));
                await shutdownService.ShutdownAndFlushAsync(drainTask, drainCts, TimeSpan.FromSeconds(5));
            }
            var shutHist = await statsRepo.GetHistoryAsync(301, 20, "pvp", default);
            var shutLb = await statsRepo.GetLeaderboardAsync(301, 20, default);
            check(shutdownService.PendingWrites == 0 && shutHist.Any(m => m.MatchId == "match-shutdown-flush") && shutLb.Self?.Wins == 1,
                "BR-ST-05 [shutdown flush]: queued match flushed to DB before app exit without data loss");

            // Case B: Slow in-flight DB write + queued 2nd match bounded by single shutdown deadline (never hangs!)
            var slowLogs = new List<string>();
            var startedInFlight = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var slowRepo = new SlowStatsRepo(startedInFlight);
            var slowService = new MatchStatsService(slowRepo, new DummyProfiles(), (_, msg) => { lock (slowLogs) slowLogs.Add(msg); });
            using (var slowCts = new CancellationTokenSource())
            {
                var slowDrain = Task.Run(() => slowService.DrainQueueAsync(slowCts.Token));
                slowService.EnqueueMatch(shutRec with { MatchId = "slow-1" });
                slowService.EnqueueMatch(shutRec with { MatchId = "slow-2" });
                await startedInFlight.Task.WaitAsync(TimeSpan.FromSeconds(3));
                var sw = System.Diagnostics.Stopwatch.StartNew();
                await slowService.ShutdownAndFlushAsync(slowDrain, slowCts, TimeSpan.FromMilliseconds(250));
                sw.Stop();
                check(sw.ElapsedMilliseconds < 1500 && slowLogs.Count > 0,
                    $"BR-ST-05 [shutdown timeout]: single deadline bounded in-flight + queued DB writes ({sw.ElapsedMilliseconds}ms) and logged unpersisted records");
            }

            // Flexible PvP room (TeamSize=0, 1 human Camp 1 vs 1 human Camp 2, 0 bots) must record team_size=1 (PvP 1v1), NOT 5!
            {
                var tables = new SourceTables(Path.Combine(repoRoot, "content", "templates"));
                tables.Reload();
                var combatData = new SourceCombatData(tables);
                var builds = new FrozenBuildRules(tables, new CrystalRules(tables), new HelperRules(tables));
                var maps = new SourceMaps(Path.Combine(repoRoot, "client", "reference", "battle-maps-source.json"), tables);

                var flexProfiles = new Dictionary<string, PlayerProfileSnapshot>();
                for (int i = 1; i <= 2; i++)
                {
                    var st = new PlayerState
                    {
                        Name = $"Flex{i}",
                        SelectedTankId = 10000077,
                        Tanks = [new OwnedTank { Uuid = $"flex-t-{i}", TankId = 10000077, Level = 6, ExternalId = 463 }],
                        BotSetup = new BotSetup { Mode = "pk_robo", RoomMode = "pvp", TeamSize = 0, Allies = [], Enemies = [] }
                    };
                    st.Bag(10);
                    flexProfiles[$"flex_{i}"] = new(97_000 + i, $"flex_{i}", st);
                }
                var flexRoom = new MatchRoom(999111, "Flex PvP", 19, 3, 2, 97_001) { RoomMode = "pvp", TeamSize = 0 };
                flexRoom.Add(new(97_001, "Flex1", 0, flexProfiles["flex_1"].State.Tanks[0], 1), 1);
                flexRoom.Add(new(97_002, "Flex2", 0, flexProfiles["flex_2"].State.Tanks[0], 2), 2);
                flexRoom.Ready(97_002, true);
                flexRoom.Begin(97_001, 1_000);
                flexRoom.Lock(97_001);
                flexRoom.Lock(97_002);
                var session = new NativeBattleSession(flexRoom, flexProfiles.Values.ToDictionary(p => p.AccountId), maps, combatData, builds, 1_000);
                flexRoom.Start(1_000);
                session.Loaded(97_001, 0, 100);
                session.Loaded(97_002, 0, 100);
                session.Enter(97_001, 1_000);
                session.Enter(97_002, 1_000);
                ((SourcePkController)session.World!.Match!).Finish(1_000 + 210_000); // 210s (>=60s) draw
                var flexRec = session.BuildHistoryRecord(flexRoom, 1_000 + 210_000);
                check(flexRec is not null && flexRec.RoomMode == "pvp" && flexRec.TeamSize == 1 && flexRec.WinnerCamp == 0,
                    "TC-ST-01 [flexible PvP 1v1]: TeamSize=0 room with 1v1 humans records room_mode=pvp and team_size=1 (not 5)");
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            try { Directory.Delete(tempDir, true); } catch { }
        }
    }

    private sealed class SlowStatsRepo(TaskCompletionSource started) : IMatchStatsRepository
    {
        public void Initialize() { }
        public async Task<bool> RecordMatchAsync(MatchHistoryRecord record, CancellationToken ct)
        {
            started.TrySetResult();
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return true;
        }
        public Task<IReadOnlyList<PlayerMatchHistoryEntryDto>> GetHistoryAsync(long accountId, int limit, string filter, CancellationToken ct) => throw new NotImplementedException();
        public Task<LeaderboardResponseDto> GetLeaderboardAsync(long selfAccountId, int limit, CancellationToken ct) => throw new NotImplementedException();
    }

    private sealed class FailingStatsRepo : IMatchStatsRepository
    {
        public void Initialize() { }
        public Task<bool> RecordMatchAsync(MatchHistoryRecord record, CancellationToken ct) => throw new IOException("Simulated DB outage");
        public Task<IReadOnlyList<PlayerMatchHistoryEntryDto>> GetHistoryAsync(long accountId, int limit, string filter, CancellationToken ct) => throw new NotImplementedException();
        public Task<LeaderboardResponseDto> GetLeaderboardAsync(long selfAccountId, int limit, CancellationToken ct) => throw new NotImplementedException();
    }

    private sealed class DummyProfiles : IPlayerProfiles
    {
        public PlayerProfileSnapshot Get(string username) => throw new NotImplementedException();
        public IReadOnlyList<NativeNotification>? Receipt(string username, string operationId) => null;
        public ProfileCommandResult Execute(string username, ProfileCommand command, string fingerprint, Func<PlayerState, IReadOnlyList<NativeNotification>> mutate) => throw new NotImplementedException();
    }
}
