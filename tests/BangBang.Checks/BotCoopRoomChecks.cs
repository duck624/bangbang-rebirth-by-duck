using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotCoopRoomChecks
{
    private sealed class MemoryProfiles(
        IReadOnlyDictionary<string, PlayerProfileSnapshot> rows)
        : IPlayerProfiles
    {
        public PlayerProfileSnapshot Get(string username) => rows[username];
        public IReadOnlyList<NativeNotification>? Receipt(string username, string operationId) => null;
        public ProfileCommandResult Execute(
            string username, ProfileCommand request, string fingerprint,
            Func<PlayerState, IReadOnlyList<NativeNotification>> mutate) =>
            throw new InvalidOperationException("Không ghi tài khoản trong kiểm tra phòng 5v5.");
    }



    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates"));
        var data = new SourceCombatData(tables);
        var builds = new FrozenBuildRules(
            tables, new CrystalRules(tables), new HelperRules(tables));
        var maps = new SourceMaps(
            Path.Combine(root, "client/reference/battle-maps-source.json"),
            tables);

        OwnedTank Tank(int id, string tag = "c5") => new()
        {
            Uuid = $"{tag}-{id}",
            TankId = id,
            Level = 6,
            ExternalId = SourceRules.Require(
                tables, "TankUpTemplate_table",
                ("nTankId", id), ("nLevel", 6)).Int("nExternal")
        };

        // 1. BotSetup chấp nhận 5v5 cố định từ bất kỳ tank nào trong 91 tank.
        var fixed5v5 = new BotSetup
        {
            Mode = "pk_robo",
            Allies = [6, 6, 6, 6],
            Enemies = [6, 6, 6, 6, 6],
            AllyTankIds = [10000019, 10000038, 10000051, 10000094],
            EnemyTankIds = [10000055, 10000097, 10000113, 10000084, 10000077]
        };
        fixed5v5.Validate();
        check(fixed5v5.AllyTankIds.Length == 4 && fixed5v5.EnemyTankIds.Length == 5,
            "bot 5v5: BotSetup validates fixed 5v5 selections across all 91 tanks");

        // 2. Phòng 5v5 tự bù bot đồng minh khi thiếu người & thay bot khi bạn vào/rời phòng.
        var catalog = new FileCatalog(Path.Combine(root, "content/catalog.json"));

        var userRows = new Dictionary<string, PlayerProfileSnapshot>();
        var profileById = new Dictionary<long, PlayerProfileSnapshot>();
        int[] playerTanks = [10000077, 10000064, 10000019, 10000044, 10000093];

        for (int i = 0; i < 5; i++)
        {
            long id = 30000901 + i;
            var owned = Tank(playerTanks[i], $"p{i}");
            var st = new PlayerState
            {
                Name = $"Player{i + 1}",
                SelectedTankId = owned.TankId,
                Tanks = [owned],
                BotSetup = new()
                {
                    Mode = "pk_robo",
                    Allies = [6, 6, 6, 6],
                    Enemies = [6, 6, 6, 6, 6]
                }
            };
            st.Bag(10);
            var snap = new PlayerProfileSnapshot(id, $"coop_p{i + 1}", st);
            userRows[snap.Username] = snap;
            profileById[id] = snap;
        }

        var rooms = new NativeRooms(
            new MemoryProfiles(userRows), catalog, tables, maps, data, builds);

        var peers = Enumerable.Range(0, 5)
            .Select(i => rooms.Connect($"coop_p{i + 1}", 1000))
            .ToArray();

        // Host tạo phòng 5v5 đấu bot (C600).
        using (var w = new NativeWriter())
        {
            var payload = w.U8(2).U8(3).U32(19).U32(0).String("5v5 Bot").U32(0).Bytes();
            rooms.Handle(peers[0], new(600, payload), 1000);
        }

        // Lấy room_id từ frame 60007 mới nhất.
        int roomId = 0;
        while (peers[0].Output.Reader.TryRead(out var frame))
        {
            if (frame.MessageId == 60007)
            {
                var r = new NativeReader(frame.Payload);
                using var doc = System.Text.Json.JsonDocument.Parse(r.String(16384));
                var rm = doc.RootElement.GetProperty("room");
                if (rm.ValueKind == System.Text.Json.JsonValueKind.Object)
                    roomId = rm.GetProperty("room_id").GetInt32();
            }
        }

        check(roomId > 0, "bot 5v5: host creates 5v5 coop bot room");

        // 2 bạn vào phòng (C601) → thay 2 bot đồng minh ở Phe 1 (3 người + 2 bot vs 5 bot).
        for (int i = 1; i <= 2; i++)
        {
            using var w = new NativeWriter();
            var payload = w.U32(roomId).U8(2).U8(3).U32(0).U32(0).U32(0).Bytes();
            rooms.Handle(peers[i], new(601, payload), 1100 + i * 10);
        }

        // Bạn thứ 3 rời phòng (C602 op=1) → tự bù lại bot đồng minh cho đủ 5v5 (2 người + 3 bot vs 5 bot).
        using (var w = new NativeWriter())
        {
            var payload = w.U8(1).U32(peers[2].Id).Bytes();
            rooms.Handle(peers[2], new(602, payload), 1200);
        }

        int camp1Humans = 0, camp1Bots = 0, camp2Bots = 0;
        while (peers[0].Output.Reader.TryRead(out var frame))
        {
            if (frame.MessageId == 60007)
            {
                var r = new NativeReader(frame.Payload);
                using var doc = System.Text.Json.JsonDocument.Parse(r.String(16384));
                var rm = doc.RootElement.GetProperty("room");
                if (rm.ValueKind == System.Text.Json.JsonValueKind.Object)
                {
                    camp1Humans = 0; camp1Bots = 0; camp2Bots = 0;
                    foreach (var s in rm.GetProperty("seats").EnumerateArray())
                    {
                        int camp = s.GetProperty("camp").GetInt32();
                        string kind = s.GetProperty("kind").GetString() ?? "";
                        if (camp == 1 && kind == "human") camp1Humans++;
                        if (camp == 1 && kind == "bot") camp1Bots++;
                        if (camp == 2 && kind == "bot") camp2Bots++;
                    }
                }
            }
        }

        check(
            camp1Humans == 2 && camp1Bots == 3 && camp2Bots == 5,
            "bot 5v5: friends replace ally bots on Camp 1 and leaving refills ally bots to 5v5");

        // 3. Chạy thật trận 5v5 (1 người + 4 bot đồng minh vs 5 bot địch) qua NativeBattleSession.
        var solo5v5 = new MatchRoom(655701, "Solo 5v5", 19, 3, 2, peers[0].Id) { AutoFillAllyBots = true };
        solo5v5.Add(new(peers[0].Id, "Player1", 0, Tank(10000077, "h1"), 1), 1);
        int[] allyBotIds = [10000019, 10000029, 10000051, 10000084];
        int[] enemyBotIds = [10000064, 10000044, 10000093, 10000055, 10000113];
        for (int i = 0; i < 4; i++)
            solo5v5.Add(new(88901001 + i, $"ABot{i}", 0, Tank(allyBotIds[i], $"ab{i}"), 2 + i, Bot: true), 1);
        for (int i = 0; i < 5; i++)
            solo5v5.Add(new(88902001 + i, $"EBot{i}", 0, Tank(enemyBotIds[i], $"eb{i}"), 10 + i, Bot: true), 2);

        NativeBattleSession.Preflight(solo5v5);
        var session = new NativeBattleSession(solo5v5, profileById, maps, data, builds, 1000);
        session.Loaded(peers[0].Id, 0, 100);
        session.Enter(peers[0].Id, 1000);

        var world = session.World!;
        var botActors = world.Actors.Where(a => !a.Info.Human && a.Info.Summon is null).ToArray();
        var starts = botActors.ToDictionary(a => a.Id, a => a.PositionAt(world.Now));
        var acted = new HashSet<int>();

        for (long now = 1050; now <= 7000; now += 50)
        {
            session.Advance(now);
            foreach (var b in botActors)
                if (b.PositionAt(world.Now) != starts[b.Id])
                    acted.Add(b.Id);
            foreach (var env in world.Drain())
            {
                if (env.Fact is SkillFact sf && starts.ContainsKey(sf.Owner)) acted.Add(sf.Owner);
                if (env.Fact is ProjectileFact pf && starts.ContainsKey(pf.Owner)) acted.Add(pf.Owner);
            }
        }

        check(
            botActors.Length == 9 &&
            world.Actors.Count(a => a.Info.Summon is null) == 10 &&
            acted.Count == 9 &&
            world.Now == 7000,
            "bot 5v5: 1 human + 4 ally bots vs 5 enemy bots runs cleanly with all 9 bots active");

        session.Stop();

        // 4. Chạy thật trận 5 người thật vs 5 bot địch (đợi đủ 5 ACK người thật, không đợi bot).
        var fullCoop = new MatchRoom(655702, "5H vs 5B", 19, 3, 2, peers[0].Id) { AutoFillAllyBots = true };
        for (int i = 0; i < 5; i++)
            fullCoop.Add(new(peers[i].Id, $"Player{i + 1}", 0, Tank(playerTanks[i], $"fh{i}"), 1 + i), 1);
        for (int i = 0; i < 5; i++)
            fullCoop.Add(new(88903001 + i, $"EBot{i}", 0, Tank(enemyBotIds[i], $"fe{i}"), 10 + i, Bot: true), 2);

        NativeBattleSession.Preflight(fullCoop);
        var fullSession = new NativeBattleSession(fullCoop, profileById, maps, data, builds, 1000);
        for (int i = 0; i < 4; i++)
        {
            fullSession.Loaded(peers[i].Id, 0, 100);
            fullSession.Enter(peers[i].Id, 1000);
        }
        check(fullSession.World is null, "bot 5v5: 5-human coop waits for 5th human ACK before starting");

        fullSession.Loaded(peers[4].Id, 0, 100);
        fullSession.Enter(peers[4].Id, 1000);
        fullSession.Advance(4500);

        check(
            fullSession.World is not null &&
            fullSession.World.Actors.Count(a => a.Info.Human) == 5 &&
            fullSession.World.Actors.Count(a => !a.Info.Human && a.Info.Summon is null) == 5,
            "bot 5v5: 5 humans vs 5 bots starts once all 5 humans enter and ticks cleanly");

        fullSession.Stop();

        // 5. Kiểm độ khó (easy/normal/hard) và đội hình 2v2/3v3 tự bù bot đồng minh.
        var badDiff = new BotSetup { Mode = "pk_robo", Allies = [], Enemies = [6], Bot_difficulty = "cheat" };
        bool rejectedBadDiff = false;
        try { badDiff.Validate(); } catch (ArgumentException) { rejectedBadDiff = true; }
        check(rejectedBadDiff, "bot difficulty: rejects invalid difficulty string");

        var easyReaction = new SourcePvpBotLegacyReaction<int>(() => 0, SourcePvpBotDifficulty.Easy.ReactionScale);
        var normalReaction = new SourcePvpBotLegacyReaction<int>(() => 0, SourcePvpBotDifficulty.Normal.ReactionScale);
        var hardReaction = new SourcePvpBotLegacyReaction<int>(() => 0, SourcePvpBotDifficulty.Hard.ReactionScale);

        easyReaction.Tick(1, 1000, true, (_, _) => 200, _ => { }, () => 1);
        normalReaction.Tick(1, 1000, true, (_, _) => 200, _ => { }, () => 1);
        hardReaction.Tick(1, 1000, true, (_, _) => 200, _ => { }, () => 1);

        check(
            hardReaction.NextNoticeAt < normalReaction.NextNoticeAt &&
            normalReaction.NextNoticeAt == 1170 && hardReaction.NextNoticeAt == 1100 &&
            normalReaction.NextNoticeAt < easyReaction.NextNoticeAt,
            "bot difficulty: reaction cadence scales strictly Hard < tuned Normal < Easy");

        var stationary = new SourcePvpBotTargetObservation(2, 0, new(300, 300),
            new(0, 0), 1, 100, 1000, false, false, true, false, false, false);
        MapPoint Aim(double errorScale) => SourcePvpBotLegacyAim.Sample(new(0, 0, 1000, 1000),
            new(100, 300), stationary, (low, _) => low, (mean, sigma) => mean + sigma * errorScale);
        check(Math.Abs(Aim(SourcePvpBotDifficulty.Normal.AimErrorScale).Y - 300) < Math.Abs(Aim(1).Y - 300),
            "bot tuning: normal source aim has less perpendicular error than legacy");
        check(Math.Abs(Aim(SourcePvpBotDifficulty.Hard.AimErrorScale).Y - 300) < Math.Abs(Aim(.45).Y - 300),
            "bot tuning: hard source aim is more accurate than the former hard preset");
        check(SourcePvpBotDifficulty.Parse(null) == SourcePvpBotDifficulty.Normal &&
              SourcePvpBotDifficulty.Parse("normal") == SourcePvpBotDifficulty.Normal,
            "bot tuning: saved/default normal selects tuned preset without changing stored keys");

        var coop2v2 = new MatchRoom(655703, "2v2 Hard", 19, 3, 2, peers[0].Id)
        {
            AutoFillTeamSize = 2,
            BotDifficulty = "hard"
        };
        coop2v2.Add(new(peers[0].Id, "Player1", 0, Tank(10000077, "h2v2"), 1), 1);
        coop2v2.Add(new(88904001, "ABot", 0, Tank(10000019, "a2v2"), 2, Bot: true), 1);
        coop2v2.Add(new(88904002, "EBot1", 0, Tank(10000064, "e2v2a"), 3, Bot: true), 2);
        coop2v2.Add(new(88904003, "EBot2", 0, Tank(10000044, "e2v2b"), 4, Bot: true), 2);

        // Người thứ 2 vào không chỉ định phe → tự thay bot đồng minh ở Phe 1 (2v2: 2 người vs 2 bot).
        coop2v2.Add(new(peers[1].Id, "Player2", 0, Tank(10000064, "h2v2b"), 5), null);
        check(
            coop2v2.Humans.Count(s => s.Camp == 1) == 2 &&
            coop2v2.Occupied.Count(s => s.Camp == 1) == 2 &&
            coop2v2.Occupied.Count(s => s.Camp == 2) == 2,
            "bot 2v2: second human replaces ally bot on Camp 1 within 2v2 cap");

        NativeBattleSession.Preflight(coop2v2);
        var hardSession = new NativeBattleSession(coop2v2, profileById, maps, data, builds, 1000);
        hardSession.Loaded(peers[0].Id, 0, 100);
        hardSession.Loaded(peers[1].Id, 0, 100);
        hardSession.Enter(peers[0].Id, 1000);
        hardSession.Enter(peers[1].Id, 1000);
        hardSession.Advance(4500);

        check(
            hardSession.World is not null &&
            hardSession.World.Actors.Count(a => a.Info.Summon is null) == 4,
            "bot 2v2 hard: runs cleanly with 2 humans vs 2 hard bots");

        hardSession.Stop();

        // 6. Kiểm đủ 91/91 tank có ExternalId mặc định hợp lệ với manifest M6/M81319 (nativeSupport == "ready").
        var readyExternals = new Dictionary<int, HashSet<int>>();
        foreach (string manifestName in new[] { "m6_asset_catalog.json", "m81319_tanks_catalog.json" })
        {
            string manifestPath = Path.Combine(root, "client/www/html5", manifestName);
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(manifestPath));
            var tanksNode = doc.RootElement.GetProperty("dependencyManifests").GetProperty("tanks");
            foreach (var prop in tanksNode.EnumerateObject())
            {
                int tid = int.Parse(prop.Name, System.Globalization.CultureInfo.InvariantCulture);
                if (!readyExternals.TryGetValue(tid, out var set))
                    readyExternals[tid] = set = [];

                foreach (string bucket in new[] { "levelLooks", "baseByExternal", "skins" })
                {
                    if (!prop.Value.TryGetProperty(bucket, out var mapNode)) continue;
                    foreach (var entry in mapNode.EnumerateObject())
                    {
                        if (entry.Value.TryGetProperty("nativeSupport", out var sup) &&
                            sup.GetString() == "ready" &&
                            int.TryParse(entry.Name, System.Globalization.CultureInfo.InvariantCulture, out int ext))
                        {
                            set.Add(ext);
                        }
                    }
                }
            }
        }

        int m6ReadyCount = 0;
        foreach (var cap in SourceKitRegistry.Capabilities)
        {
            int rawLv6 = SourceRules.Require(
                tables, "TankUpTemplate_table",
                ("nTankId", cap.TankId), ("nLevel", 6)).Int("nExternal");
            int normalized = SourceKitRegistry.NormalizeDefaultExternalId(cap.TankId, rawLv6);
            if (readyExternals.TryGetValue(cap.TankId, out var set) && set.Contains(normalized))
                m6ReadyCount++;
        }

        check(
            m6ReadyCount == 91,
            "bot 5v5: all 91/91 default tank ExternalIds resolve to ready M6/M81319 manifests");
    }
}