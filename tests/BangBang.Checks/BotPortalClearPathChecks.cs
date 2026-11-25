using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotPortalClearPathChecks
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

        // 1. Kiểm clear_path: chọn vật cản nằm trên đoạn thẳng tới objective mà chưa cần kẹt trước.
        {
            var onLine = new SourcePvpBotTargetObservation(
                10, 0, new(300, 500), new(0, 0), 1, 500, 4000,
                false, true, false, false, false, false,
                Barrier: true,
                Rectangle: new(270, 470, 330, 530));

            var offLine = new SourcePvpBotTargetObservation(
                11, 0, new(300, 750), new(0, 0), 1, 500, 4000,
                false, true, false, false, false, false,
                Barrier: true,
                Rectangle: new(270, 720, 330, 780));

            var normal = SourcePvpBotTargeting.SelectRobo(
                new(100, 500), [onLine, offLine],
                objective: new(600, 500),
                clearPath: false);

            var cleared = SourcePvpBotTargeting.SelectRobo(
                new(100, 500), [onLine, offLine],
                objective: new(600, 500),
                clearPath: true);

            check(
                normal.Target is null && cleared.Target?.Id == 10,
                "bot clear_path: selects barrier intersecting line to objective only when clearPath is active");
        }

        // 2. Kiểm map_portals.approach và route (trạng thái mở/hồi, tránh cổng ra có địch tươi, reset path sau nhảy cổng).
        {
            var wall = new MapRectangle(900, 36, 960, 1164);
            var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
            {
                [1] = new[] { new MapPoint(200, 600) },
                [2] = new[] { new MapPoint(1600, 600) }
            };

            SourcePortalDefinition[] portals =
            [
                new(1, new(400, 600), 60, 1, 10000, [2]),
                new(2, new(1200, 600), 60, 1, 10000, [])
            ];

            var map = new SourceBattleMap(new(
                35, 1800, 1200, new(36, 36, 1764, 1164),
                [wall], [], [], spawns, spawns,
                new([], [], portals, [])));

            SourceActorInfo[] actors =
            [
                new(1, 30000001, "Bot", 10000077, 6, 1, spawns[1][0], Human: false),
                new(2, 30000002, "Human", 10000064, 6, 2, spawns[2][0])
            ];

            var world = new SourceBattleArena(
                map, data, actors, 1000,
                SourceKitRegistry.Create,
                () => .5,
                arena => new SourcePkController(arena, portals: portals));

            world.Advance(4000);
            world.Drain();

            var bot = world.Actor(1)!;
            var goal = new MapPoint(1500, 600);

            // Cổng đang mở ngắn hơn đường thẳng (200->400 + 1200->1500 + 96 = 596 < 1300).
            var viaPortal = SourcePvpBotPortalRouting.Approach(
                world, bot, goal, [], world.Now);

            check(
                viaPortal == new MapPoint(400, 600),
                "bot portal: approach chooses open portal shortcut");

            // Có 2 địch tươi (<= 2000ms) phục sẵn ngay cổng ra (danger = 960): tránh cổng, giữ mục tiêu gốc.
            SourcePvpBotTargetObservation[] campers =
            [
                new(2, 0, new(1200, 600), new(0, 0), 1, 1000, 3500, false, false, true, false, false, false),
                new(3, 0, new(1200, 610), new(0, 0), 1, 1000, 3500, false, false, true, false, false, false)
            ];

            var avoided = SourcePvpBotPortalRouting.Approach(
                world, bot, goal, campers, world.Now);

            check(
                avoided == goal,
                "bot portal: approach avoids portal when fresh observed enemies camp exit");

            // Đường thẳng bị tường ngăn hoàn toàn => Route chọn đường tới cổng vào (400, 600).
            var nav = new SourceNpcNavigation(world.Map);
            var direct = nav.Path(bot.PositionAt(world.Now), goal);
            var routed = SourcePvpBotPortalRouting.Route(
                world, bot, nav, [], goal, direct, world.Now);

            check(
                routed.Count > 0 &&
                SourceBattleMap.Distance(routed[^1], new(400, 600)) <= 72,
                "bot portal: route steers into open portal when direct path is blocked");

            // Khi bot bước vào cổng (400, 600), TickPortals dịch chuyển sang (1200, 600) và ghi PortalTeleportedAt.
            bot.StopAt(new(400, 600), world.Now);
            world.Advance(4100);
            world.Drain();

            var pk = (SourcePkController)world.Match!;

            check(
                SourceBattleMap.Distance(bot.PositionAt(world.Now), new(1200, 600)) <= 72 &&
                pk.PortalTeleportedAt(1) > 0,
                "bot portal: teleport records jump timestamp for walker reset");
        }

        // 3. Địa hình thật của map 34 và 35 với Zoro và Ichigo.
        foreach (int mapId in new[] { 34, 35 })
            foreach (int tank in new[] { 10000077, 10000064 })
            {
                var definition = maps.Get(mapId);
                SourcePvpBotMapScope.Require(new(definition));

                var owned = new OwnedTank
                {
                    Uuid = $"clearpath-host-{mapId}-{tank}",
                    TankId = 10000077,
                    Level = 6,
                    ExternalId = SourceRules.Require(
                        tables, "TankUpTemplate_table",
                        ("nTankId", 10000077), ("nLevel", 6)).Int("nExternal")
                };

                var botTank = new OwnedTank
                {
                    Uuid = $"clearpath-bot-{mapId}-{tank}",
                    TankId = tank,
                    Level = 6,
                    ExternalId = SourceRules.Require(
                        tables, "TankUpTemplate_table",
                        ("nTankId", tank), ("nLevel", 6)).Int("nExternal")
                };

                var room = new MatchRoom(
                    654500 + mapId, "Clear path", mapId, 3, 2, 30000001);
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
                    $"bot clear_path {mapId}/{tank}: authored map navigates cleanly");

                runtime.Stop();
            }
    }
}