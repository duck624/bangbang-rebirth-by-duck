using System.Diagnostics;
using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotPerfBenchmark
{
    public static void Run(string root)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates"));
        var data = new SourceCombatData(tables);
        var builds = new FrozenBuildRules(
            tables, new CrystalRules(tables), new HelperRules(tables));
        var maps = new SourceMaps(
            Path.Combine(root, "client/reference/battle-maps-source.json"),
            tables);

        OwnedTank Tank(int id, string tag) => new()
        {
            Uuid = $"perf-{tag}-{id}",
            TankId = id,
            Level = 6,
            ExternalId = SourceKitRegistry.NormalizeDefaultExternalId(
                id,
                SourceRules.Require(
                    tables, "TankUpTemplate_table",
                    ("nTankId", id), ("nLevel", 6)).Int("nExternal"))
        };

        Console.WriteLine("=== BangBang C# 5v5 Bot Server Benchmark (20ms tick budget = 50 Hz) ===");
        Console.WriteLine($"Build: {(IsDebug() ? "Debug" : "Release")}, CPU cores: {Environment.ProcessorCount}");
        Console.WriteLine();

        RunScenario("1 room 5v5 (Map 19 Robo, Hard)", 1, 19, "hard", 1000, tables, data, builds, maps, Tank);
        RunScenario("1 room 5v5 (Map 70 Escort, Hard)", 1, 70, "hard", 1000, tables, data, builds, maps, Tank);
        RunScenario("1 room 5v5 (Map 170 Quicksand, Hard)", 1, 170, "hard", 1000, tables, data, builds, maps, Tank);
        RunScenario("5 rooms 5v5 parallel (Map 19 Robo, 45 bots)", 5, 19, "hard", 1000, tables, data, builds, maps, Tank);
        RunScenario("10 rooms 5v5 parallel (Map 19 Robo, 90 bots)", 10, 19, "hard", 1000, tables, data, builds, maps, Tank);
    }

    private static bool IsDebug()
    {
#if DEBUG
        return true;
#else
        return false;
#endif
    }

    private static void RunScenario(
        string label,
        int roomCount,
        int mapId,
        string difficulty,
        int measuredTicks,
        SourceTables tables,
        SourceCombatData data,
        FrozenBuildRules builds,
        SourceMaps maps,
        Func<int, string, OwnedTank> tankFactory)
    {
        int[] allyPool = [10000019, 10000096, 10000098, 10000103];
        int[] enemyPool = [10000064, 10000044, 10000093, 10000055, 10000113];
        var sessions = new List<(NativeBattleSession Session, long HostId, int RoomId)>(roomCount);

        for (int r = 0; r < roomCount; r++)
        {
            long hostId = 31000001 + r;
            var owned = tankFactory(10000077, $"h{r}");
            var st = new PlayerState
            {
                Name = $"PerfHost{r}",
                SelectedTankId = owned.TankId,
                Tanks = [owned]
            };
            st.Bag(10);
            var profiles = new Dictionary<long, PlayerProfileSnapshot>
            {
                [hostId] = new(hostId, $"perf_host_{r}", st)
            };

            int roomId = 700000 + r;
            var room = new MatchRoom(roomId, $"Perf {r}", mapId, 3, 2, hostId)
            {
                AutoFillTeamSize = 5,
                BotDifficulty = difficulty
            };
            room.Add(new(hostId, st.Name, 0, owned, 1), 1);
            for (int i = 0; i < 4; i++)
                room.Add(new(88910000 + r * 20 + i, $"AB{i}", 0, tankFactory(allyPool[i], $"a{r}_{i}"), 2 + i, Bot: true), 1);
            for (int i = 0; i < 5; i++)
                room.Add(new(88920000 + r * 20 + i, $"EB{i}", 0, tankFactory(enemyPool[i], $"e{r}_{i}"), 10 + i, Bot: true), 2);

            var session = new NativeBattleSession(room, profiles, maps, data, builds, 1000);
            session.Loaded(hostId, 0, 100);
            session.Enter(hostId, 1000);
            sessions.Add((session, hostId, roomId));
        }

        // Warmup 150 ticks (3.0s) so intro/freeze ends and bots are actively moving & fighting.
        long now = 1000;
        for (int t = 0; t < 150; t++)
        {
            now += 20;
            foreach (var (s, hostId, roomId) in sessions)
            {
                s.Advance(now);
                var facts = s.World!.Drain();
                if (facts.Count > 0)
                    _ = NativeBattlePresentation.ForViewer(s.World, s.ActorId(hostId), roomId, facts);
            }
        }

        var advMs = new double[measuredTicks];
        var presMs = new double[measuredTicks];
        var totMs = new double[measuredTicks];
        long totalPackets = 0;
        long totalBytes = 0;
        long allocBefore = GC.GetAllocatedBytesForCurrentThread();

        for (int t = 0; t < measuredTicks; t++)
        {
            now += 20;
            long t0 = Stopwatch.GetTimestamp();
            long advTicks = 0;
            long presTicks = 0;

            foreach (var (s, hostId, roomId) in sessions)
            {
                long a0 = Stopwatch.GetTimestamp();
                s.Advance(now);
                long a1 = Stopwatch.GetTimestamp();
                advTicks += a1 - a0;

                var facts = s.World!.Drain();
                if (facts.Count > 0)
                {
                    var frames = NativeBattlePresentation.ForViewer(s.World, s.ActorId(hostId), roomId, facts);
                    long p1 = Stopwatch.GetTimestamp();
                    presTicks += p1 - a1;
                    totalPackets += frames.Count;
                    for (int f = 0; f < frames.Count; f++)
                        totalBytes += frames[f].Payload.Length + 16;
                }
            }

            long t1 = Stopwatch.GetTimestamp();
            advMs[t] = advTicks * 1000.0 / Stopwatch.Frequency;
            presMs[t] = presTicks * 1000.0 / Stopwatch.Frequency;
            totMs[t] = (t1 - t0) * 1000.0 / Stopwatch.Frequency;
        }

        long allocAfter = GC.GetAllocatedBytesForCurrentThread();
        foreach (var (s, _, _) in sessions) s.Stop();

        Array.Sort(advMs);
        Array.Sort(presMs);
        Array.Sort(totMs);

        int over20 = totMs.Count(x => x > 20.0);
        double kbPerTick = (allocAfter - allocBefore) / 1024.0 / measuredTicks;

        Console.WriteLine($"[{label}] ({measuredTicks} ticks = {measuredTicks * 20 / 1000}s sim)");
        Console.WriteLine($"  Advance (Sim+AI) : avg={advMs.Average():F3} ms | p95={P(advMs, .95):F3} ms | p99={P(advMs, .99):F3} ms | max={advMs[^1]:F3} ms");
        Console.WriteLine($"  Present (Wire)   : avg={presMs.Average():F3} ms | p95={P(presMs, .95):F3} ms | p99={P(presMs, .99):F3} ms | max={presMs[^1]:F3} ms");
        Console.WriteLine($"  Total / 20ms tick: avg={totMs.Average():F3} ms | p95={P(totMs, .95):F3} ms | p99={P(totMs, .99):F3} ms | max={totMs[^1]:F3} ms | >20ms: {over20}/{measuredTicks}");
        Console.WriteLine($"  Wire & GC        : {totalPackets / (double)measuredTicks:F1} pkt/tick ({totalBytes / 1024.0 / (measuredTicks * 0.02):F1} KB/s), alloc={kbPerTick:F1} KB/tick");
        Console.WriteLine();
    }

    private static double P(double[] sorted, double q) =>
        sorted[Math.Min(sorted.Length - 1, (int)Math.Floor(sorted.Length * q))];
}
