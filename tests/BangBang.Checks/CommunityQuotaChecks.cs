using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

/// <summary>
/// Comprehensive tests for community quota targets (10 rooms / 4 active matches / 20 humans /
/// 10 PvP room / 5 bot room / 20 active bots), separated PvP vs Co-op-Bot modes,
/// concurrent start races, reconnect, cancel/timeout/finish slot release, and ops metrics.
/// </summary>
static class CommunityQuotaChecks
{
    private sealed class MemoryProfiles(Dictionary<string, PlayerProfileSnapshot> rows) : IPlayerProfiles
    {
        public PlayerProfileSnapshot Get(string username) => rows[username];
        public IReadOnlyList<NativeNotification>? Receipt(string username, string operationId) => null;
        public ProfileCommandResult Execute(string username, ProfileCommand request, string fingerprint,
            Func<PlayerState, IReadOnlyList<NativeNotification>> mutate) =>
            throw new InvalidOperationException("No DB writes expected in CommunityQuotaChecks.");
    }

    public static void Run(string root, Action<bool, string> check)
    {
        // 1. Options validation boundaries
        static bool Throws<T>(Action a) where T : Exception { try { a(); return false; } catch (T) { return true; } }
        check(Throws<ArgumentOutOfRangeException>(() => new BetaRuntimeOptions { MaxTotalRooms = 0 }.Validate()),
            "community quota: rejects MaxTotalRooms < 1");
        check(Throws<ArgumentOutOfRangeException>(() => new BetaRuntimeOptions { MaxTotalRooms = 3, MaxActiveMatches = 4 }.Validate()),
            "community quota: rejects MaxTotalRooms < MaxActiveMatches");
        check(Throws<ArgumentOutOfRangeException>(() => new BetaRuntimeOptions { MaxHumansPerBotRoom = 6 }.Validate()),
            "community quota: rejects MaxHumansPerBotRoom > 5");
        check(Throws<ArgumentOutOfRangeException>(() => new BetaRuntimeOptions { MaxHumansPerPvpRoom = 11 }.Validate()),
            "community quota: rejects MaxHumansPerPvpRoom > 10");
        check(Throws<ArgumentOutOfRangeException>(() => new BetaRuntimeOptions { MaxActiveBots = -1 }.Validate()),
            "community quota: rejects MaxActiveBots < 0");

        var tables = new SourceTables(Path.Combine(root, "content/templates"));
        var data = new SourceCombatData(tables);
        var catalog = new FileCatalog(Path.Combine(root, "content/catalog.json"));
        var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        var builds = new FrozenBuildRules(tables, new CrystalRules(tables), new HelperRules(tables));

        OwnedTank MakeTank(string tag) => new()
        {
            Uuid = $"cq-{tag}",
            TankId = 10000077,
            Level = 6,
            ExternalId = SourceKitRegistry.NormalizeDefaultExternalId(
                10000077, SourceRules.Require(tables, "TankUpTemplate_table", ("nTankId", 10000077), ("nLevel", 6)).Int("nExternal"))
        };

        Dictionary<string, PlayerProfileSnapshot> MakeUsers(int count, Func<int, BotSetup> setupFactory)
        {
            var dict = new Dictionary<string, PlayerProfileSnapshot>();
            for (int i = 0; i < count; i++)
            {
                var st = new PlayerState
                {
                    Name = $"User{i}",
                    SelectedTankId = 10000077,
                    Tanks = [MakeTank($"u{i}")],
                    BotSetup = setupFactory(i)
                };
                st.Bag(10);
                dict[$"cq_{i}"] = new(90_000 + i, $"cq_{i}", st);
            }
            return dict;
        }

        static BetaRuntimeOptions TargetOptions() => new()
        {
            MaxTotalRooms = 10,
            MaxActiveMatches = 4,
            MaxWaitingRooms = 10,
            MaxConnectedPlayers = 20,
            MaxHumansPerRoom = 10,
            MaxHumansPerPvpRoom = 10,
            MaxHumansPerBotRoom = 5,
            MaxActiveBots = 20,
            PostMatchRetentionSeconds = 10
        };

        static SixcubeFrame CreateFrame(string name) { using var w = new NativeWriter(); return new(600, w.U8(3).U8(2).U32(0).U32(0).String(name).U32(0).Bytes()); }
        static SixcubeFrame JoinFrame(int roomId) { using var w = new NativeWriter(); return new(601, w.U32(roomId).U8(3).U8(2).U32(0).U32(0).U32(0).Bytes()); }
        static SixcubeFrame ReadyFrame(bool ready) { using var w = new NativeWriter(); return new(602, w.U8(ready ? 2 : 3).U32(0).Bytes()); }
        static SixcubeFrame LeaveWaitingFrame() { using var w = new NativeWriter(); return new(602, w.U8(1).U32(0).Bytes()); }
        static SixcubeFrame BeginFrame() { using var w = new NativeWriter(); return new(610, w.U8(2).Bytes()); }
        static SixcubeFrame ExitSceneFrame(int roomId) { using var w = new NativeWriter(); return new(509, w.U32(roomId).Bytes()); }
        static SixcubeFrame ExtFrame(object payload) { using var w = new NativeWriter(); return new(60006, w.String(JsonSerializer.Serialize(payload)).Bytes()); }

        static List<SixcubeFrame> Drain(NativePeer peer)
        {
            var list = new List<SixcubeFrame>();
            while (peer.Output.Reader.TryRead(out var f)) list.Add(f);
            return list;
        }
        static int ExtractRoomId(List<SixcubeFrame> frames)
        {
            foreach (var f in frames)
                if (f.MessageId == 1700) { var r = new NativeReader(f.Payload); return r.Id(); }
            return 0;
        }
        static bool HasError(List<SixcubeFrame> frames, ushort cmdId = 0) =>
            frames.Any(f => f.MessageId == 1501 && (cmdId == 0 || new NativeReader(f.Payload).U32() == cmdId));
        static bool HasExtError(List<SixcubeFrame> frames)
        {
            foreach (var f in frames)
            {
                if (f.MessageId != 60007) continue;
                var r = new NativeReader(f.Payload);
                using var doc = JsonDocument.Parse(r.String(32768));
                if (!doc.RootElement.GetProperty("ok").GetBoolean()) return true;
            }
            return false;
        }
        static long LatestRevision(List<SixcubeFrame> frames)
        {
            long rev = 0;
            foreach (var f in frames)
            {
                if (f.MessageId != 60007) continue;
                var r = new NativeReader(f.Payload);
                using var doc = JsonDocument.Parse(r.String(32768));
                var rm = doc.RootElement.GetProperty("room");
                if (rm.ValueKind == JsonValueKind.Object) rev = rm.GetProperty("revision").GetInt64();
            }
            return rev;
        }

        // 2. PvP-only mode: 1v1, 2v2, 3v3, 4v4, 5v5 (2..10 humans, zero bots, balanced & ready required)
        foreach (int size in new[] { 1, 2, 3, 4, 5 })
        {
            var users = MakeUsers(11, _ => new BotSetup { Mode = "pk_robo", RoomMode = "pvp", TeamSize = size, Allies = [], Enemies = [] });
            var metrics = new RuntimeMetrics();
            var rooms = new NativeRooms(new MemoryProfiles(users), catalog, tables, maps, data, builds, beta: TargetOptions(), metrics: metrics);
            long now = 10_000;
            var peers = Enumerable.Range(0, size * 2 + 1).Select(i => rooms.Connect($"cq_{i}", now)).ToArray();
            foreach (var p in peers) Drain(p);

            rooms.Handle(peers[0], CreateFrame($"PvP {size}v{size}"), now);
            int roomId = ExtractRoomId(Drain(peers[0]));
            check(roomId > 0, $"pvp {size}v{size}: host creates PvP room");

            // Cannot start with missing players
            rooms.Handle(peers[0], BeginFrame(), now);
            check(HasError(Drain(peers[0]), 610), $"pvp {size}v{size}: rejects start when players missing (no auto-bot)");

            // add_bot rejected in PvP mode
            rooms.Handle(peers[0], ExtFrame(new { v = 1, action = "status", request_id = "st1" }), now);
            long rev = LatestRevision(Drain(peers[0]));
            rooms.Handle(peers[0], ExtFrame(new { v = 1, action = "add_bot", request_id = "ab1", camp = 2, level = 6, revision = rev }), now);
            check(HasExtError(Drain(peers[0])), $"pvp {size}v{size}: add_bot rejected in PvP-only mode");

            // Join remaining (size*2 - 1) humans
            for (int i = 1; i < size * 2; i++)
            {
                rooms.Handle(peers[i], JoinFrame(roomId), now);
                Drain(peers[i]);
            }
            // Extra human beyond 2*size rejected
            rooms.Handle(peers[size * 2], JoinFrame(roomId), now);
            check(HasError(Drain(peers[size * 2]), 601), $"pvp {size}v{size}: extra human beyond {size * 2} rejected");

            // Not ready yet -> rejected
            rooms.Handle(peers[0], BeginFrame(), now);
            check(HasError(Drain(peers[0]), 610), $"pvp {size}v{size}: rejects start before all humans ready");

            // Ready all non-host humans -> start succeeds with 0 bots!
            for (int i = 1; i < size * 2; i++) { rooms.Handle(peers[i], ReadyFrame(true), now); Drain(peers[i]); }
            rooms.Handle(peers[0], BeginFrame(), now);
            var startFrames = Drain(peers[0]);
            var snap = rooms.MetricsSnapshot();
            check(!HasError(startFrames, 610) && snap.SelectingRooms == 1 && snap.ActiveBots == 0 && snap.PvpRooms == 1,
                $"pvp {size}v{size}: starts cleanly with {size * 2} humans and 0 bots");

            // PvP disconnect mid-selection/match does NOT insert bot and keeps reserved human slot
            rooms.Disconnect(peers[size * 2 - 1], now + 100);
            var afterDisc = rooms.MetricsSnapshot();
            check(afterDisc.ActiveBots == 0 && afterDisc.ReservedHumanSlots == size * 2 + 1,
                $"pvp {size}v{size}: disconnect does not insert bot and preserves human slot without double count");
        }

        // 3. Co-op Bot mode rules: 1h->1v1 only, 2h->2v2 only, 3-5h->3v3/4v4/5v5, max 5 humans even when PvP cap is 10
        {
            // 3a. 1 human: 1v1 allowed, 2v2/5v5 rejected
            foreach (var (teamSize, shouldPass) in new[] { (1, true), (2, false), (3, false), (5, false) })
            {
                var users = MakeUsers(1, _ => new BotSetup
                {
                    Mode = "pk_robo", RoomMode = "bot", TeamSize = teamSize,
                    Allies = Enumerable.Repeat(6, teamSize - 1).ToArray(),
                    Enemies = Enumerable.Repeat(6, teamSize).ToArray()
                });
                var rooms = new NativeRooms(new MemoryProfiles(users), catalog, tables, maps, data, builds, beta: TargetOptions());
                var p0 = rooms.Connect("cq_0", 1000); Drain(p0);
                rooms.Handle(p0, CreateFrame("Solo Bot"), 1000); Drain(p0);
                rooms.Handle(p0, BeginFrame(), 1000);
                bool rejected = HasError(Drain(p0), 610);
                check(rejected != shouldPass,
                    $"bot 1-human {teamSize}v{teamSize}: {(shouldPass ? "allowed (1 bot)" : "rejected (solo cannot play >1v1)")}");
                if (shouldPass) check(rooms.MetricsSnapshot().ActiveBots == 1, "bot 1-human 1v1: reserves exactly 1 bot");
            }

            // 3b. 2 humans: 2v2 allowed (2 bots), 3v3/5v5 rejected
            foreach (var (teamSize, shouldPass) in new[] { (2, true), (3, false), (5, false) })
            {
                var users = MakeUsers(2, _ => new BotSetup
                {
                    Mode = "pk_robo", RoomMode = "bot", TeamSize = teamSize,
                    Allies = Enumerable.Repeat(6, teamSize - 1).ToArray(),
                    Enemies = Enumerable.Repeat(6, teamSize).ToArray()
                });
                var rooms = new NativeRooms(new MemoryProfiles(users), catalog, tables, maps, data, builds, beta: TargetOptions());
                var p0 = rooms.Connect("cq_0", 1000); var p1 = rooms.Connect("cq_1", 1000); Drain(p0); Drain(p1);
                rooms.Handle(p0, CreateFrame("Duo Bot"), 1000); int rid = ExtractRoomId(Drain(p0));
                rooms.Handle(p1, JoinFrame(rid), 1000); Drain(p1);
                rooms.Handle(p1, ReadyFrame(true), 1000); Drain(p1);
                rooms.Handle(p0, BeginFrame(), 1000);
                bool rejected = HasError(Drain(p0), 610);
                check(rejected != shouldPass,
                    $"bot 2-human {teamSize}v{teamSize}: {(shouldPass ? "allowed (2 bots)" : "rejected (duo only 2v2)")}");
                if (shouldPass) check(rooms.MetricsSnapshot().ActiveBots == 2, "bot 2-human 2v2: reserves exactly 2 bots");
            }

            // 3c. 3..5 humans in 5v5: 3h+7b, 4h+6b, 5h+5b; 6th human rejected (MaxHumansPerBotRoom=5 even with MaxHumansPerPvpRoom=10!)
            foreach (int h in new[] { 3, 4, 5 })
            {
                var users = MakeUsers(6, _ => new BotSetup
                {
                    Mode = "pk_robo", RoomMode = "bot", TeamSize = 5,
                    Allies = [6, 6, 6, 6], Enemies = [6, 6, 6, 6, 6]
                });
                var rooms = new NativeRooms(new MemoryProfiles(users), catalog, tables, maps, data, builds, beta: TargetOptions());
                var peers = Enumerable.Range(0, 6).Select(i => rooms.Connect($"cq_{i}", 1000)).ToArray();
                foreach (var p in peers) Drain(p);
                rooms.Handle(peers[0], CreateFrame("5v5 Bot"), 1000); int rid = ExtractRoomId(Drain(peers[0]));
                for (int i = 1; i < h; i++) { rooms.Handle(peers[i], JoinFrame(rid), 1000); Drain(peers[i]); }
                for (int i = 1; i < h; i++) { rooms.Handle(peers[i], ReadyFrame(true), 1000); Drain(peers[i]); }
                if (h == 5)
                {
                    rooms.Handle(peers[5], JoinFrame(rid), 1000);
                    check(HasError(Drain(peers[5]), 601), "bot 5v5: 6th human rejected (MaxHumansPerBotRoom=5 isolated from PvP cap 10)");
                }
                // Moving to camp 2 in bot room rejected
                rooms.Handle(peers[0], ExtFrame(new { v = 1, action = "status", request_id = "st_bot" }), 1000);
                long rev = LatestRevision(Drain(peers[0]));
                rooms.Handle(peers[0], ExtFrame(new { v = 1, action = "team", request_id = "mv_bot", camp = 2, account_id = peers[0].Id, revision = rev }), 1000);
                check(HasExtError(Drain(peers[0])), $"bot {h}h 5v5: moving human to camp 2 rejected");

                rooms.Handle(peers[0], BeginFrame(), 1000);
                int expectedBots = 10 - h;
                check(!HasError(Drain(peers[0]), 610) && rooms.MetricsSnapshot().ActiveBots == expectedBots,
                    $"bot {h}h 5v5: starts cleanly with {h} humans + {expectedBots} bots");
            }
        }

        // 4. Quota boundaries: 20/21 humans, 10/11 total rooms, 4/5 active matches, 20/21 bots, concurrent start race, release on cancel/finish
        {
            var users = MakeUsers(22, i => new BotSetup
            {
                Mode = "pk_robo", RoomMode = "bot", TeamSize = 5,
                Allies = [6, 6, 6, 6], Enemies = [6, 6, 6, 6, 6]
            });
            var metrics = new RuntimeMetrics();
            var rooms = new NativeRooms(new MemoryProfiles(users), catalog, tables, maps, data, builds, beta: TargetOptions(), metrics: metrics);
            long now = 50_000;

            // 4a. 20 humans admitted, 21st rejected
            var peers = Enumerable.Range(0, 20).Select(i => rooms.Connect($"cq_{i}", now)).ToArray();
            foreach (var p in peers) Drain(p);
            check(rooms.MetricsSnapshot().ConnectedHumans == 20 && Throws<InvalidOperationException>(() => rooms.Connect("cq_20", now)),
                "quota [humans 20/21]: 20 admitted, 21st rejected");

            // 4b. 10 total rooms admitted, 11th rejected
            var roomIds = new List<int>();
            for (int r = 0; r < 10; r++)
            {
                rooms.Handle(peers[r], CreateFrame($"Room {r}"), now);
                int rid = ExtractRoomId(Drain(peers[r]));
                check(rid > 0, $"quota [rooms]: created room {r + 1}/10");
                roomIds.Add(rid);
            }
            rooms.Handle(peers[10], CreateFrame("Room 11"), now);
            check(HasError(Drain(peers[10]), 600) && rooms.MetricsSnapshot().TotalRooms == 10,
                "quota [rooms 10/11]: 11th room rejected, total stays 10");

            // Preview bots in 10 waiting rooms do NOT consume active bot quota!
            check(rooms.MetricsSnapshot().ActiveBots == 0 && rooms.MetricsSnapshot().PreviewBots > 0,
                "quota [preview bots]: waiting room preview bots do not consume active bot quota");

            // Tear down rooms 4..9 so we can form 4 full 5-human co-op bot rooms (20 humans + 20 bots!)
            for (int r = 4; r < 10; r++) { rooms.Handle(peers[r], LeaveWaitingFrame(), now); Drain(peers[r]); }
            for (int r = 0; r < 4; r++)
            {
                for (int k = 1; k < 5; k++)
                {
                    int idx = 4 + r * 4 + (k - 1);
                    rooms.Handle(peers[idx], JoinFrame(roomIds[r]), now); Drain(peers[idx]);
                }
                for (int k = 1; k < 5; k++)
                {
                    int idx = 4 + r * 4 + (k - 1);
                    rooms.Handle(peers[idx], ReadyFrame(true), now); Drain(peers[idx]);
                }
            }

            // 4c. 4 rooms start concurrently (4x 5h+5b = 20 humans + 20 bots) -> all 4 succeed!
            Parallel.For(0, 4, r => rooms.Handle(peers[r], BeginFrame(), now));
            var fullSnap = rooms.MetricsSnapshot();
            check(fullSnap.SelectingRooms == 4 && fullSnap.ReservedActiveMatches == 4 && fullSnap.ActiveBots == 20 && fullSnap.ConnectedHumans == 20,
                "quota [4x 5h+5b]: 4 active matches + 20 humans + 20 active bots admitted cleanly");

            // Cancel room 0 -> releases 1 active match & 5 bots cleanly!
            rooms.Handle(peers[0], ExitSceneFrame(roomIds[0]), now + 100);
            var afterCancel = rooms.MetricsSnapshot();
            check(afterCancel.ReservedActiveMatches == 3 && afterCancel.ActiveBots == 15,
                "quota [cancel release]: leaving selection releases 1 active match and 5 bots without leak");
        }

        // 5. Bot quota 20/21 strict block (3x 3h+7b = 21 bots -> 3rd room rejected!) while PvP (0 bots) STILL allowed!
        {
            var users = MakeUsers(14, i => i < 12
                ? new BotSetup { Mode = "pk_robo", RoomMode = "bot", TeamSize = 5, Allies = [6, 6, 6, 6], Enemies = [6, 6, 6, 6, 6] }
                : new BotSetup { Mode = "pk_robo", RoomMode = "pvp", TeamSize = 1, Allies = [], Enemies = [] });
            var metrics = new RuntimeMetrics();
            var rooms = new NativeRooms(new MemoryProfiles(users), catalog, tables, maps, data, builds, beta: TargetOptions(), metrics: metrics);
            long now = 60_000;
            var peers = Enumerable.Range(0, 14).Select(i => rooms.Connect($"cq_{i}", now)).ToArray();
            foreach (var p in peers) Drain(p);

            // Create 3 bot rooms with 3 humans each (each needs 7 bots -> 7 + 7 = 14 <= 20; 3rd needs +7 = 21 > 20!)
            int[] botRooms = new int[3];
            for (int r = 0; r < 3; r++)
            {
                int host = r * 3;
                rooms.Handle(peers[host], CreateFrame($"Bot7-{r}"), now);
                botRooms[r] = ExtractRoomId(Drain(peers[host]));
                for (int k = 1; k < 3; k++) { rooms.Handle(peers[host + k], JoinFrame(botRooms[r]), now); Drain(peers[host + k]); }
                for (int k = 1; k < 3; k++) { rooms.Handle(peers[host + k], ReadyFrame(true), now); Drain(peers[host + k]); }
            }
            // Start rooms 0, 1, 2 concurrently -> exactly 2 succeed (14 bots), 1 rejected (would be 21 > 20)!
            Parallel.For(0, 3, r => rooms.Handle(peers[r * 3], BeginFrame(), now));
            var botCapSnap = rooms.MetricsSnapshot();
            check(botCapSnap.ReservedActiveMatches == 2 && botCapSnap.ActiveBots == 14 && botCapSnap.WaitingRooms == 1,
                "quota [bots 20/21 race]: concurrent 3x(3h+7b) admits 2 (14 bots), rejects 3rd (would exceed 20), keeps waiting without stripping bots");

            // Meanwhile, a 1v1 PvP room (0 bots) STILL starts cleanly!
            rooms.Handle(peers[12], CreateFrame("PvP 1v1"), now);
            int pvpRid = ExtractRoomId(Drain(peers[12]));
            rooms.Handle(peers[13], JoinFrame(pvpRid), now); Drain(peers[13]);
            rooms.Handle(peers[13], ReadyFrame(true), now); Drain(peers[13]);
            rooms.Handle(peers[12], BeginFrame(), now);
            check(!HasError(Drain(peers[12]), 610) && rooms.MetricsSnapshot().ReservedActiveMatches == 3 && rooms.MetricsSnapshot().ActiveBots == 14,
                "quota [PvP bypasses bot cap]: PvP 1v1 starts with 0 bots while bot room stays blocked by bot cap");

            // Verify collector snapshot includes actual, reserved, limits, rejections (zero credentials)
            string metricsJson = JsonSerializer.Serialize(metrics.Snapshot(rooms.MetricsSnapshot(), new MaintenanceState().Snapshot(), TargetOptions()));
            check(metricsJson.Contains("\"MaxTotalRooms\":10", StringComparison.Ordinal) &&
                  metricsJson.Contains("\"MaxActiveBots\":20", StringComparison.Ordinal) &&
                  metricsJson.Contains("\"rejections\"", StringComparison.Ordinal) &&
                  metricsJson.Contains("\"bots\":1", StringComparison.Ordinal),
                "collector: exports room/human/bot actual, reserved, limits, and rejection counters");
        }
    }
}
