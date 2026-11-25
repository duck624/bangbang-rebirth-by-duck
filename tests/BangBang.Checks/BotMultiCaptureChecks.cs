using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotMultiCaptureChecks
{
    private static bool Rejects<T>(Action action) where T : Exception
    {
        try
        {
            action();
            return false;
        }
        catch (T)
        {
            return true;
        }
    }

    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(
            Path.Combine(root, "content/templates"));
        var data = new SourceCombatData(tables);
        var maps = new SourceMaps(
            Path.Combine(
                root, "client/reference/battle-maps-source.json"),
            tables);

        // Map 101 (map thử backend) không thuộc 22 map PvP nên vẫn phải bị khóa.
        check(
            !SourcePvpBotMapScope.Supports(101) &&
            Rejects<NotSupportedException>(() =>
                SourcePvpBotMapScope.Require(new(maps.Get(101)))),
            "bot multi-capture: unaccepted map 101 remains closed");

        SourceBattleArena SyntheticWorld(
            SourceFlagDefinition[] flags,
            SourceActorInfo[] actors)
        {
            var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
            {
                [1] = new[] { new MapPoint(180, 600) },
                [2] = new[] { new MapPoint(2200, 600) }
            };

            var map = new SourceBattleMap(new(
                9, 2400, 1200, new(36, 36, 2364, 1164),
                [], [], [], spawns, spawns,
                new([], flags, [], [])));

            var world = new SourceBattleArena(
                map, data, actors, 1000,
                SourceKitRegistry.Create,
                () => .5,
                arena => new SourcePkController(arena, flags));

            world.Advance(4000);
            world.Drain();
            return world;
        }

        SourcePvpBotTargetObservation Seen(
            int id, MapPoint position, long observedAt) =>
            new(
                id, 0, position, new(0, 0), 1, 1000, observedAt,
                false, false, true, false, false, false);

        // 1. Hai bot chia nhau hai cờ chưa chiếm và giữ lệnh trong 2400 ms.
        {
            SourceFlagDefinition[] flags =
            [
                new(0, new(600, 600), 0, 0, 2000, 25),
                new(1, new(1600, 600), 0, 0, 2000, 25)
            ];

            SourceActorInfo[] actors =
            [
                new(1, 30000001, "Bot1", 10000077, 6, 1, new(500, 600), Human: false),
                new(2, 30000002, "Bot2", 10000064, 6, 1, new(1500, 600), Human: false),
                new(3, 30000003, "Enemy", 10000064, 6, 2, new(2100, 600))
            ];

            var world = SyntheticWorld(flags, actors);
            var orders = new SourcePvpBotCaptureOrders();

            var first = SourcePvpBotCaptureObjective.Assignments(
                world, world.Actor(1)!, [], orders);

            check(
                first[1] == 0 && first[2] == 1,
                "bot multi-capture: two bots split across separate unowned flags");

            // Trong vòng 2400 ms với cùng signature, lệnh cũ được giữ nguyên kể cả khi bot di chuyển.
            world.Actor(1)!.StopAt(new(1550, 600), world.Now);
            world.Advance(5500);
            world.Drain();

            var held = SourcePvpBotCaptureObjective.Assignments(
                world, world.Actor(1)!, [], orders);

            check(
                held[1] == 0 && held[2] == 1,
                "bot multi-capture: brief order holds within 2400ms");

            // Hết 2400 ms (4000 + 2400 = 6400), phân công được tính lại theo vị trí mới.
            world.Advance(6500);
            world.Drain();

            var refreshed = SourcePvpBotCaptureObjective.Assignments(
                world, world.Actor(1)!, [], orders);

            check(
                refreshed[1] == 1 && refreshed[2] == 0,
                "bot multi-capture: order refreshes after 2400ms");
        }

        // 2. Chỉ tính báo cáo địch đã lấy mẫu <= 700 ms; không đọc trực tiếp địch ẩn/chưa quan sát.
        {
            SourceFlagDefinition[] flags =
            [
                new(0, new(600, 600), 1, 0, 2000, 25),
                new(1, new(1600, 600), 1, 0, 2000, 25)
            ];

            SourceActorInfo[] actors =
            [
                new(1, 30000001, "Bot1", 10000077, 6, 1, new(1100, 600), Human: false),
                new(2, 30000002, "Bot2", 10000064, 6, 1, new(1120, 600), Human: false),
                new(3, 30000003, "HiddenEnemy", 10000064, 6, 2, new(1600, 600))
            ];

            var world = SyntheticWorld(flags, actors);

            // Địch thật đứng ngay cờ 1 nhưng chưa có báo cáo quan sát: không tự dồn cả hai bot về cờ 1.
            var blind = SourcePvpBotCaptureObjective.Assignments(
                world, world.Actor(1)!, [], new());

            check(
                blind[1] != blind[2],
                "bot multi-capture: unobserved enemy on flag does not leak into assignments");

            // Báo cáo quá hạn (> 700 ms) bị bỏ qua.
            var stale = SourcePvpBotCaptureObjective.Assignments(
                world, world.Actor(1)!, [Seen(3, new(1600, 600), 3000)], new());

            check(
                stale[1] != stale[2],
                "bot multi-capture: stale enemy report older than 700ms is ignored");

            // Báo cáo tươi (<= 700 ms) từ đồng đội kéo cả hai bot về phòng thủ cờ 1 (near=1 => count=2).
            SourcePvpBotCapturePeer[] peers =
            [
                new(1, false, []),
                new(2, false, [Seen(3, new(1600, 600), 3800)])
            ];

            var fresh = SourcePvpBotCaptureObjective.Assignments(
                world, world.Actor(1)!, [], new(), peers);

            check(
                fresh[1] == 1 && fresh[2] == 1,
                "bot multi-capture: fresh teammate report reinforces contested flag");
        }

        // 3. Người thật chỉ được tính là người giữ khi đứng trong bán kính <= 60;
        // cờ đã thuộc phe mình và không có địch gần chuyển sang flag_cover.
        {
            SourceFlagDefinition[] flags =
            [
                new(0, new(600, 600), 0, 0, 2000, 25),
                new(1, new(1400, 600), 0, 0, 2000, 25)
            ];

            SourceActorInfo[] actors =
            [
                new(1, 30000001, "Bot1", 10000077, 6, 1, new(550, 600), Human: false),
                new(2, 30000002, "HumanAlly", 10000064, 6, 1, new(200, 600), Human: true),
                new(3, 30000003, "Enemy", 10000064, 6, 2, new(2200, 600))
            ];

            var world = SyntheticWorld(flags, actors);

            // Người thật đứng xa cờ 0: không được tính là người giữ, bot vẫn nhận cờ 0 gần nhất.
            var distantHuman = SourcePvpBotCaptureObjective.Assignments(
                world, world.Actor(1)!, [], new());

            check(
                distantHuman[1] == 0,
                "bot multi-capture: distant human does not count as flag holder");

            // Người thật đứng ngay trên cờ 0 (<= 60): cờ 0 đã đủ người (count=0), bot chuyển sang cờ 1.
            world.Actor(2)!.StopAt(new(600, 600), world.Now);
            var presentHuman = SourcePvpBotCaptureObjective.Assignments(
                world, world.Actor(1)!, [], new());

            check(
                presentHuman[1] == 1,
                "bot multi-capture: human standing on flag frees bot to capture another flag");

            // Khi tất cả cờ đã thuộc phe mình và không có địch gần, Goal trả flag_cover (needed=0).
            SourceFlagDefinition[] ownedFlags =
            [
                new(0, new(600, 600), 1, 0, 2000, 25),
                new(1, new(1400, 600), 1, 0, 2000, 25)
            ];

            var ownedWorld = SyntheticWorld(ownedFlags, actors);
            var coverPlan = SourcePvpBotCaptureObjective.Goal(
                ownedWorld, ownedWorld.Actor(1)!, [], new());

            check(
                coverPlan?.Kind == "flag_cover",
                "bot multi-capture: owned flag without observed enemies switches to flag_cover");
        }

        // 4. Địa hình thật của map 9 và 10 với bot Zoro và Ichigo.
        foreach (int mapId in new[] { 9, 10 })
            foreach (int tank in new[] { 10000077, 10000064 })
            {
                var definition = maps.Get(mapId);
                SourcePvpBotMapScope.Require(new(definition));

                var owned = new OwnedTank
                {
                    Uuid = $"multi-{mapId}-{tank}",
                    TankId = 10000077,
                    Level = 6,
                    ExternalId = SourceRules.Require(
                        tables, "TankUpTemplate_table",
                        ("nTankId", 10000077), ("nLevel", 6)).Int("nExternal")
                };

                var botTank = new OwnedTank
                {
                    Uuid = $"multi-bot-{mapId}-{tank}",
                    TankId = tank,
                    Level = 6,
                    ExternalId = SourceRules.Require(
                        tables, "TankUpTemplate_table",
                        ("nTankId", tank), ("nLevel", 6)).Int("nExternal")
                };

                var room = new MatchRoom(
                    654390 + mapId, "Multi capture", mapId, 3, 2, 30000001);
                room.Add(new(30000001, "Host", 0, owned, 1), 1);
                room.Add(new(88900001, "Bot", 0, botTank, 2, Bot: true), 2);
                NativeBattleSession.Preflight(room);

                SourceActorInfo[] actors =
                [
                    new(
                        1, 30000001, "Bot", tank, 6, 1,
                        definition.Spawns[1][0], Human: false),
                    new(
                        2, 30000002, "Human", 10000064, 6, 2,
                        definition.Spawns[2][0])
                ];

                var arena = new SourceBattleArena(
                    new(definition), data, actors, 1000,
                    SourceKitRegistry.Create,
                    () => .5,
                    value => new SourcePkController(
                        value,
                        definition.Script!.Flags,
                        definition.Script.Portals,
                        installObjects: true));

                arena.Actor(2)!.Hidden = true;

                var navigation = new SourceNpcNavigation(arena.Map);
                var orders = new SourcePvpBotCaptureOrders();
                var strategy = new SourcePvpRoboStrategy(
                    arena, 1, navigation,
                    (lo, hi) => (lo + hi) / 2,
                    (mean, _) => mean,
                    captureOrders: orders);

                var runtime = new SourcePvpBotRuntime(
                    arena, 1, navigation, strategy,
                    (lo, hi) => (lo + hi) / 2);

                bool reached = false;

                for (long now = 1050; now <= 61000 && !reached; now += 50)
                {
                    arena.Advance(now);
                    runtime.Tick();

                    var pos = arena.Actor(1)!.PositionAt(now);
                    reached = definition.Script!.Flags.Any(flag =>
                        SourceBattleMap.Distance(pos, flag.Position) <= 60);

                    arena.Drain();
                }

                check(
                    reached,
                    $"bot multi-capture {mapId}/{tank}: authored navigation reaches assigned capture flag");

                runtime.Stop();
            }
    }
}