using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotMayaTotemChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(
            Path.Combine(root, "content/templates"));
        var data = new SourceCombatData(tables);
        var maps = new SourceMaps(
            Path.Combine(
                root, "client/reference/battle-maps-source.json"),
            tables);

        // 1. Kiểm tầm nhìn bụi cỏ trên map 1 và luật maya_map.goal (không lộ Tù Trưởng địch chưa quan sát).
        {
            const int width = 1800;
            int Cell(int x, int y) => y / 24 * (width / 24) + x / 24;

            var bushes = new Dictionary<int, int>
            {
                [Cell(600, 600)] = 1,
                [Cell(624, 600)] = 1
            };

            var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
            {
                [1] = new[] { new MapPoint(200, 600), new MapPoint(260, 600) },
                [2] = new[] { new MapPoint(1600, 600), new MapPoint(1540, 600) }
            };

            SourceRobotDefinition[] chiefs =
            [
                new(20020, 1, new(300, 600), 1, [], [], Role: SourceRobotRole.Chief),
                new(20020, 2, new(1400, 600), 1, [], [], Role: SourceRobotRole.Chief)
            ];

            var map = new SourceBattleMap(new(
                1, width, 1200, new(36, 36, 1764, 1164),
                [], [], [], spawns, spawns,
                new([], [], [], [], Robots: chiefs, Bushes: bushes)));

            SourceActorInfo[] actors =
            [
                new(2, 30000001, "BotNoQuest", 10000077, 6, 1, new(500, 600), Human: false),
                new(3, 30000002, "BotHunter", 10000077, 6, 1, new(500, 600), Human: false),
                new(6, 30000003, "BotDefender", 10000064, 6, 2, new(1500, 600), Human: false),
                new(4, 30000004, "EnemyInBush", 10000064, 6, 2, new(600, 600))
            ];

            // Random = 0.25 (< 0.5) => Hunter là phe 1.
            var world = new SourceBattleArena(
                map, data, actors, 1000,
                SourceKitRegistry.Create,
                () => .25,
                arena => new SourcePkController(arena, installObjects: true));

            world.Advance(4100);
            world.Drain();

            // Bot 3 ở ngoài bụi (500, 600) không thấy địch 4 ở trong bụi (600, 600) dù cách chỉ 100px.
            var perception = new SourcePvpBotPerception(world, 3);
            var outsideBush = perception.Capture();

            check(
                outsideBush.Targets.All(row => row.Id != 4),
                "bot maya: enemy inside bush is hidden from bot outside bush");

            // Bot 3 bước vào cùng bụi (624, 600) => thấy địch 4.
            world.Actor(3)!.StopAt(new(624, 600), world.Now);
            var insideBush = perception.Capture();

            check(
                insideBush.Targets.Any(row => row.Id == 4),
                "bot maya: enemy inside bush becomes visible when scout enters same bush");

            // Actor có Id % 3 != 0 không nhận mục tiêu maya_quest.
            check(
                SourcePvpBotMapObjectives.MayaGoal(world, world.Actor(2)!, []) is null,
                "bot maya: non-multiple-of-3 actor receives no maya_quest goal");

            // Di chuyển Tù Trưởng địch ra xa điểm xuất phát gốc (1400, 600) -> (1100, 600).
            var enemyChief = world.Actors.Single(a =>
                a.Info.Robot?.Role == SourceRobotRole.Chief && a.Camp == 2);
            enemyChief.StopAt(new(1100, 600), world.Now);

            // Phe săn (bot 3) chưa thấy Tù Trưởng địch => phải dùng Spawn gốc (1400, 600), không lộ (1100, 600).
            var blindHunt = SourcePvpBotMapObjectives.MayaGoal(
                world, world.Actor(3)!, []);

            check(
                blindHunt == new SourcePvpBotCapturePlan("maya_quest", new(1400, 600)),
                "bot maya: hunter uses enemy chief spawn when unobserved (no live position leak)");

            // Khi có báo cáo quan sát Tù Trưởng địch tại (1150, 600) => đi tới điểm quan sát.
            var chiefSeen = new SourcePvpBotTargetObservation(
                enemyChief.Id, enemyChief.Generation, new(1150, 600), new(0, 0),
                1, 1000, world.Now, true, true, false, false, false, false);

            var sightedHunt = SourcePvpBotMapObjectives.MayaGoal(
                world, world.Actor(3)!, [chiefSeen]);

            check(
                sightedHunt == new SourcePvpBotCapturePlan("maya_quest", new(1150, 600)),
                "bot maya: hunter tracks observed enemy chief position");

            // Phe bảo vệ (bot 6) biết vị trí thật (1100, 600) của Tù Trưởng phe mình.
            var defend = SourcePvpBotMapObjectives.MayaGoal(
                world, world.Actor(6)!, []);

            check(
                defend == new SourcePvpBotCapturePlan("maya_quest", new(1100, 600)),
                "bot maya: defender tracks live friendly chief position");

            // Sau 90s thử thách kết thúc => không còn mục tiêu maya_quest.
            world.Advance(95000);
            world.Drain();

            check(
                SourcePvpBotMapObjectives.MayaGoal(world, world.Actor(3)!, []) is null,
                "bot maya: quest goal stops once 90s challenge finishes");
        }

        // 2. Kiểm Vật Tổ (map 18): TotemGoal, ưu tiên tank địch trước vật tổ, và bot tự đi đánh vật tổ thật.
        {
            var def18 = maps.Get(18);
            SourcePvpBotMapScope.Require(new(def18));

            SourceActorInfo[] actors =
            [
                new(1, 30000001, "Bot", 10000077, 6, 1, def18.Spawns[1][0], Human: false),
                new(2, 30000002, "Human", 10000064, 6, 2, def18.Spawns[2][0])
            ];

            var arena = new SourceBattleArena(
                new(def18), data, actors, 1000,
                SourceKitRegistry.Create,
                () => .5,
                value => new SourcePkController(
                    value,
                    def18.Script!.Flags,
                    def18.Script.Portals,
                    installObjects: true));

            var enemyTotem = arena.Actors.Single(a =>
                a.Info.Objective?.Kind == SourceObjectiveKind.Totem && a.Camp == 2);

            check(
                SourcePvpBotMapObjectives.TotemGoal(arena, arena.Actor(1)!) ==
                new SourcePvpBotCapturePlan("totem", enemyTotem.Info.Spawn),
                "bot totem: returns enemy totem spawn while alive");

            // Tank địch (Objective=false) vẫn được ưu tiên hơn Vật Tổ (Objective=true) khi cùng nhìn thấy.
            var totemObs = new SourcePvpBotTargetObservation(
                enemyTotem.Id, 0, new(300, 500), new(0, 0), 1, 1000, 4000,
                false, true, false, false, false, false);
            var tankObs = new SourcePvpBotTargetObservation(
                2, 0, new(500, 500), new(0, 0), 1, 1000, 4000,
                false, false, true, false, false, false);

            check(
                SourcePvpBotTargeting.SelectRobo(
                    new(200, 500), [totemObs, tankObs],
                    objective: enemyTotem.Info.Spawn).Target?.Id == 2,
                "bot totem: enemy tank still takes priority over totem");

            // Ẩn người chơi địch để kiểm bot tự đi qua địa hình map 18 thật và đánh vào Vật Tổ địch.
            arena.Actor(2)!.Hidden = true;

            var nav = new SourceNpcNavigation(arena.Map);
            var strategy = new SourcePvpRoboStrategy(
                arena, 1, nav,
                (lo, hi) => (lo + hi) / 2,
                (mean, _) => mean);
            var runtime = new SourcePvpBotRuntime(
                arena, 1, nav, strategy,
                (lo, hi) => (lo + hi) / 2);

            bool damagedTotem = false;

            for (long now = 1050; now <= 61000 && !damagedTotem; now += 50)
            {
                arena.Advance(now);
                runtime.Tick();
                damagedTotem = enemyTotem.Hp < enemyTotem.MaxHp;
                arena.Drain();
            }

            check(
                damagedTotem,
                "bot totem 18/Zoro: authored navigation reaches and damages enemy totem");

            runtime.Stop();
        }

        // 3. Kiểm Preflight và chạy thực địa hình map 1 & 18 cho cả Zoro và Ichigo.
        foreach (int mapId in new[] { 1, 18 })
            foreach (int tank in new[] { 10000077, 10000064 })
            {
                var definition = maps.Get(mapId);
                SourcePvpBotMapScope.Require(new(definition));

                var owned = new OwnedTank
                {
                    Uuid = $"mt-host-{mapId}-{tank}",
                    TankId = 10000077,
                    Level = 6,
                    ExternalId = SourceRules.Require(
                        tables, "TankUpTemplate_table",
                        ("nTankId", 10000077), ("nLevel", 6)).Int("nExternal")
                };

                var botTank = new OwnedTank
                {
                    Uuid = $"mt-bot-{mapId}-{tank}",
                    TankId = tank,
                    Level = 6,
                    ExternalId = SourceRules.Require(
                        tables, "TankUpTemplate_table",
                        ("nTankId", tank), ("nLevel", 6)).Int("nExternal")
                };

                var room = new MatchRoom(
                    654600 + mapId, "Maya Totem", mapId, 3, 2, 30000001);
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
                var strategy = new SourcePvpRoboStrategy(
                    arena, 1, navigation,
                    (lo, hi) => (lo + hi) / 2,
                    (mean, _) => mean);
                var runtime = new SourcePvpBotRuntime(
                    arena, 1, navigation, strategy,
                    (lo, hi) => (lo + hi) / 2);

                var start = arena.Actor(1)!.PositionAt(arena.Now);
                bool moved = false;

                for (long now = 1050; now <= 21000; now += 50)
                {
                    arena.Advance(now);
                    runtime.Tick();
                    moved |= arena.Actor(1)!.PositionAt(now) != start;
                    arena.Drain();
                }

                check(
                    moved && arena.Now == 21000,
                    $"bot maya/totem {mapId}/{tank}: authored map navigates cleanly");

                runtime.Stop();
            }
    }
}