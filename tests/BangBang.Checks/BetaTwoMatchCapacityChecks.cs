using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

/// <summary>Runs real native room/loading paths with memory-only profiles; no server or player DB.</summary>
static class BetaTwoMatchCapacityChecks
{
    private sealed class MemoryProfiles(IReadOnlyDictionary<string, PlayerProfileSnapshot> rows) : IPlayerProfiles
    {
        public PlayerProfileSnapshot Get(string username) => rows[username];
        public IReadOnlyList<NativeNotification>? Receipt(string username, string operationId) => null;
        public ProfileCommandResult Execute(string username, ProfileCommand request, string fingerprint,
            Func<PlayerState, IReadOnlyList<NativeNotification>> mutate) =>
            throw new InvalidOperationException("Capacity checks must never write player profiles.");
    }

    public static void Run(string root, Action<bool, string> check)
    {
        // Read the actual deployment template, rather than testing unrelated local Options defaults.
        var env = File.ReadLines(Path.Combine(root, ".env.example"))
            .Select(line => line.Trim()).Where(line => line.Length > 0 && !line.StartsWith('#'))
            .Select(line => line.Split('=', 2)).ToDictionary(parts => parts[0], parts => parts[1]);
        int Limit(string name) => int.Parse(env["BangBang__Beta__" + name], System.Globalization.CultureInfo.InvariantCulture);
        var templateBeta = new BetaRuntimeOptions
        {
            MaxTotalRooms = Limit(nameof(BetaRuntimeOptions.MaxTotalRooms)),
            MaxActiveMatches = Limit(nameof(BetaRuntimeOptions.MaxActiveMatches)),
            MaxWaitingRooms = Limit(nameof(BetaRuntimeOptions.MaxWaitingRooms)),
            MaxConnectedPlayers = Limit(nameof(BetaRuntimeOptions.MaxConnectedPlayers)),
            MaxHumansPerRoom = Limit(nameof(BetaRuntimeOptions.MaxHumansPerRoom)),
            MaxHumansPerPvpRoom = Limit(nameof(BetaRuntimeOptions.MaxHumansPerPvpRoom)),
            MaxHumansPerBotRoom = Limit(nameof(BetaRuntimeOptions.MaxHumansPerBotRoom)),
            MaxActiveBots = Limit(nameof(BetaRuntimeOptions.MaxActiveBots))
        };
        templateBeta.Validate();
        check((templateBeta.MaxTotalRooms, templateBeta.MaxActiveMatches, templateBeta.MaxConnectedPlayers,
               templateBeta.MaxHumansPerPvpRoom, templateBeta.MaxHumansPerBotRoom, templateBeta.MaxActiveBots) == (10, 4, 20, 10, 5, 20),
            "beta capacity: deployment template selects 10 rooms / 4 matches / 20 humans / 10 PvP / 5 bot / 20 bots");
        string compose = File.ReadAllText(Path.Combine(root, "deploy/docker-compose.yml"));
        check(new[] { ("MaxTotalRooms", 10), ("MaxActiveMatches", 4), ("MaxWaitingRooms", 10), ("MaxConnectedPlayers", 20), ("MaxHumansPerRoom", 10), ("MaxHumansPerPvpRoom", 10), ("MaxHumansPerBotRoom", 5), ("MaxActiveBots", 20) }
                .All(pair => compose.Contains("${BangBang__Beta__" + pair.Item1 + ":-" + pair.Item2 + "}", StringComparison.Ordinal)),
            "beta capacity: Compose fallbacks agree with the deployment template");
        check(env["BangBang__Beta__AllowRegistration"] == "false" &&
              compose.Contains("${BangBang__Beta__AllowRegistration:-false}", StringComparison.Ordinal) &&
              compose.Contains("replicas: 1", StringComparison.Ordinal),
            "beta capacity: public registration stays off and backend stays single replica");

        // Keep exercising the strict 2-match / 1-waiting / 10-human / 5-per-room beta scenario as regression.
        var beta = new BetaRuntimeOptions
        {
            MaxTotalRooms = 3,
            MaxActiveMatches = 2,
            MaxWaitingRooms = 1,
            MaxConnectedPlayers = 10,
            MaxHumansPerRoom = 5,
            MaxHumansPerPvpRoom = 5,
            MaxHumansPerBotRoom = 5,
            MaxActiveBots = 20
        };
        beta.Validate();

        var tables = new SourceTables(Path.Combine(root, "content/templates"));
        var data = new SourceCombatData(tables);
        var catalog = new FileCatalog(Path.Combine(root, "content/catalog.json"));
        var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        var builds = new FrozenBuildRules(tables, new CrystalRules(tables), new HelperRules(tables));
        var profiles = new Dictionary<string, PlayerProfileSnapshot>();
        for (int i = 0; i < 12; i++)
        {
            var tank = new OwnedTank
            {
                Uuid = $"capacity-tank-{i}", TankId = 10000077, Level = 6,
                ExternalId = SourceRules.Require(tables, "TankUpTemplate_table", ("nTankId", 10000077), ("nLevel", 6)).Int("nExternal")
            };
            var state = new PlayerState
            {
                Name = $"Capacity{i}", SelectedTankId = tank.TankId, Tanks = [tank],
                BotSetup = new() { Mode = "pk_robo", Allies = [6, 6, 6, 6], Enemies = [6, 6, 6, 6, 6] }
            };
            state.Bag(10);
            string user = $"capacity_{i}";
            profiles.Add(user, new(81_000 + i, user, state));
        }

        // With only 10 total humans, two full 5-human matches leave nobody to host a waiting room.
        // Exercise both the mixed allocation (8 playing + 1 waiting + 1 lobby) and two full teams.
        RunScenario(secondTeamHumans: 3, verifyAdmission: true);
        RunScenario(secondTeamHumans: 5, verifyAdmission: false);

        void RunScenario(int secondTeamHumans, bool verifyAdmission)
        {
            var rooms = new NativeRooms(new MemoryProfiles(profiles), catalog, tables, maps, data, builds, beta: beta);
            long now = 10_000;
            var peers = Enumerable.Range(0, 10).Select(i => rooms.Connect($"capacity_{i}", now)).ToArray();
            DrainAll();
            check(rooms.MetricsSnapshot().ConnectedHumans == 10 && Rejected(() => rooms.Connect("capacity_10", now)),
                $"beta capacity {secondTeamHumans}: ten humans admitted in lobby; eleventh rejected");

            SixcubeFrame[] Send(int index, SixcubeFrame frame)
            {
                rooms.Handle(peers[index], frame, now);
                var result = Drain(peers[index]);
                foreach (var peer in peers.Where((_, i) => i != index)) Drain(peer);
                return result;
            }
            SixcubeFrame[][] DrainAll() => peers.Select(Drain).ToArray();
            int Create(int host, string name) => Room(Send(host, Frame(600,
                w => w.U8(2).U8(3).U32(19).U32(0).String(name).U32(0)))).GetProperty("room_id").GetInt32();
            SixcubeFrame Join(int scene) => Frame(601, w => w.U32(scene).U8(2).U8(3).U32(19).U32(0).U32(0));
            SixcubeFrame Begin() => Frame(610, w => w.U8(2));
            SixcubeFrame Lock(int scene) => Frame(614, w => w.U32(scene));
            SixcubeFrame Loaded(int index, int scene) => Frame(605, w => w.U32(scene).U32(peers[index].Id).U32(0).U32(100));
            SixcubeFrame Enter(int scene) => Frame(552, w => w.U32(scene));
            void Ready(int index) => Send(index, Frame(602, w => w.U8(2).U32(0)));

            int roomA = Create(0, "Capacity A");
            for (int i = 1; i < 5; i++) Send(i, Join(roomA));
            check(Error(Send(5, Join(roomA)), "số người chơi tối đa"),
                $"beta capacity {secondTeamHumans}: sixth human cannot enter a five-human room");
            for (int i = 1; i < 5; i++) Ready(i);
            check(!AnyError(Send(0, Begin())), $"beta capacity {secondTeamHumans}: first selection reserves one match slot");

            // MaxWaitingRooms=1 requires sequential room creation; selection releases that waiting slot.
            int roomB = Create(5, "Capacity B");
            for (int i = 6; i < 5 + secondTeamHumans; i++) Send(i, Join(roomB));
            if (verifyAdmission)
            {
                var left = Room(Send(6, Frame(602, w => w.U8(1).U32(0))));
                // The leaving peer is back in the lobby; query the host for the updated room roster.
                var roster = Status(5);
                check(left.ValueKind == JsonValueKind.Null && roster.GetProperty("human_count").GetInt32() == 2 &&
                      roster.GetProperty("bot_count").GetInt32() == 8,
                    "beta capacity: waiting-room departure refills the allied bot slot");
                var rejoined = Room(Send(6, Join(roomB)));
                check(rejoined.GetProperty("human_count").GetInt32() == 3 && rejoined.GetProperty("bot_count").GetInt32() == 7,
                    "beta capacity: joining friend replaces allied bot without changing ten-seat roster");
            }
            for (int i = 6; i < 5 + secondTeamHumans; i++) Ready(i);
            check(!AnyError(Send(5, Begin())) && rooms.MetricsSnapshot().SelectingRooms == 2,
                $"beta capacity {secondTeamHumans}: two selections hold exactly the two match slots");
            for (int i = 0; i < 4; i++) Send(i, Lock(roomA));
            for (int i = 5; i < 4 + secondTeamHumans; i++) Send(i, Lock(roomB));

            RunTogether(() => rooms.Handle(peers[4], Lock(roomA), now),
                () => rooms.Handle(peers[4 + secondTeamHumans], Lock(roomB), now));
            var started = DrainAll();
            check(Enumerable.Range(0, 5 + secondTeamHumans).All(i => !AnyError(started[i]) && started[i].Any(f => f.MessageId == 1705)),
                $"beta capacity {secondTeamHumans}: concurrent final locks start both native sessions");

            if (verifyAdmission)
            {
                int waiting = Create(8, "Capacity waiting");
                check(rooms.MetricsSnapshot().WaitingRooms == 1 && Error(Send(8, Begin()), "đủ trận hoạt động"),
                    "beta capacity: one extra waiting room allowed; its third match is rejected");
                check(Status(8).GetProperty("room_id").GetInt32() == waiting &&
                      Status(8).GetProperty("phase").GetString() == "waiting" &&
                      Error(Send(9, Frame(600, w => w.U8(2).U8(3).U32(19).U32(0).String("Extra waiting").U32(0))), "đủ phòng chờ"),
                    "beta capacity: third match stays waiting and a second waiting room is rejected");
            }

            for (int i = 0; i < 5 + secondTeamHumans; i++) Send(i, Loaded(i, i < 5 ? roomA : roomB));
            for (int i = 0; i < 4; i++) Send(i, Enter(roomA));
            for (int i = 5; i < 4 + secondTeamHumans; i++) Send(i, Enter(roomB));
            RunTogether(() => rooms.Handle(peers[4], Enter(roomA), now),
                () => rooms.Handle(peers[4 + secondTeamHumans], Enter(roomB), now));
            var entry = DrainAll();
            check(Enumerable.Range(0, 5 + secondTeamHumans).All(i => !AnyError(entry[i]) && entry[i].Any(f => f.MessageId == 1550)),
                $"beta capacity {secondTeamHumans}: both worlds load concurrently using human-only ACK barriers");
            uint originalActor = BinaryPrimitives.ReadUInt32LittleEndian(entry[0].Single(f => f.MessageId == 1550).Payload);
            now += 100;
            rooms.Tick(now);
            var tick = DrainAll();
            var running = rooms.MetricsSnapshot();
            check(running.ActiveMatches == 2 && running.SelectingRooms == 0 && running.ConnectedHumans == 10 &&
                  running.ActiveBots == 20 - (5 + secondTeamHumans) && tick.All(frames => !AnyError(frames)),
                $"beta capacity {secondTeamHumans}: two 5v5 worlds tick while bots do not consume human quota");

            if (!verifyAdmission) return;
            check(running.WaitingRooms == 1 && !rooms.Presence("capacity_9").InRoom &&
                  rooms.Presence("capacity_8").InRoom,
                "beta capacity: ten-person total includes eight playing, one waiting and one in lobby");
            check(Error(Send(8, Begin()), "đủ trận hoạt động") && rooms.MetricsSnapshot().ActiveMatches == 2 &&
                  rooms.MetricsSnapshot().WaitingRooms == 1,
                "beta capacity: third start stays rejected after both worlds are running");
            var oldPeer = peers[0];
            rooms.Disconnect(oldPeer, ++now);
            DrainAll();
            check(rooms.MetricsSnapshot().ConnectedHumans == 9 && rooms.MetricsSnapshot().ReservedHumanSlots == 10,
                "beta capacity: disconnected active player retains tenth reserved slot");
            NativePeer? reconnected = null;
            bool outsiderRejected = false;
            RunTogether(() => reconnected = rooms.Connect("capacity_0", now),
                () => outsiderRejected = Rejected(() => rooms.Connect("capacity_10", now)));
            check(reconnected is not null && outsiderRejected && rooms.MetricsSnapshot().ConnectedHumans == 10 &&
                  rooms.MetricsSnapshot().ReservedHumanSlots == 10,
                "beta capacity: concurrent reconnect wins its reservation; eleventh human cannot steal or exceed quota");
            peers[0] = reconnected ?? throw new Exception("Expected reconnect peer.");
            DrainAll();
            rooms.Disconnect(oldPeer, now); // Old socket teardown must not remove its replacement.
            Send(0, Loaded(0, roomA));
            var restored = Send(0, Enter(roomA));
            check(!AnyError(restored) && restored.Any(f => f.MessageId == 1550 &&
                      BinaryPrimitives.ReadUInt32LittleEndian(f.Payload) == originalActor) &&
                  Status(0).GetProperty("room_id").GetInt32() == roomA && rooms.MetricsSnapshot().ActiveMatches == 2,
                "beta capacity: reconnect restores same actor/room; stale disconnect leaves both matches alive");

            // A lobby departure actually frees capacity. Competing new humans may claim only one slot.
            rooms.Disconnect(peers[9], ++now);
            NativePeer? admissionA = null, admissionB = null;
            RunTogether(() => admissionA = TryConnect("capacity_10"), () => admissionB = TryConnect("capacity_11"));
            check((admissionA is null) != (admissionB is null) && rooms.MetricsSnapshot().ConnectedHumans == 10 &&
                  rooms.MetricsSnapshot().ReservedHumanSlots == 10,
                "beta capacity: two newcomers racing for last free lobby slot admit exactly one");

            NativePeer? TryConnect(string user)
            {
                try { return rooms.Connect(user, now); }
                catch (InvalidOperationException) { return null; }
            }
            JsonElement Status(int index) => Room(Send(index, Frame(60006, w => w.String(JsonSerializer.Serialize(new
            {
                v = 1, action = "status", request_id = Guid.NewGuid().ToString("N")
            })))));
        }
    }

    private static SixcubeFrame Frame(ushort id, Action<NativeWriter> write)
    {
        using var writer = new NativeWriter();
        write(writer);
        return new(id, writer.Bytes());
    }
    private static SixcubeFrame[] Drain(NativePeer peer)
    {
        var result = new List<SixcubeFrame>();
        while (peer.Output.Reader.TryRead(out var frame)) result.Add(frame);
        return result.ToArray();
    }
    private static JsonElement Room(SixcubeFrame[] frames)
    {
        var reader = new NativeReader(frames.Last(f => f.MessageId == 60007).Payload);
        using var json = JsonDocument.Parse(reader.String(65535));
        return json.RootElement.GetProperty("room").Clone();
    }
    private static bool AnyError(SixcubeFrame[] frames) => frames.Any(f => f.MessageId == 1501);
    private static bool Error(SixcubeFrame[] frames, string contains) => frames.Any(f =>
        f.MessageId == 1501 && Encoding.UTF8.GetString(f.Payload).Contains(contains, StringComparison.Ordinal));
    private static bool Rejected(Action action)
    {
        try { action(); return false; }
        catch (InvalidOperationException) { return true; }
    }
    private static void RunTogether(Action first, Action second)
    {
        using var start = new Barrier(2);
        Task Run(Action action) => Task.Run(() =>
        {
            if (!start.SignalAndWait(TimeSpan.FromSeconds(15))) throw new TimeoutException("Capacity test start barrier timed out.");
            action();
        });
        Task.WaitAll(Run(first), Run(second));
    }
}
