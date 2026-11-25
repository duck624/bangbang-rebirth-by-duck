using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotQuicksandChecks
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

        // 1. Kiểm công thức né lốc theo độ tuổi quan sát, khoảng cách dự đoán và tường chắn.
        {
            var botPos = new MapPoint(500, 500);
            var approaching = new SourcePvpBotWindObservation(
                new(400, 500), new(100, 0), 1000);

            // age <= 0 hoặc age >= 1 không kích hoạt né.
            check(
                SourcePvpBotQuicksandHazard.Evade(
                    botPos, [approaching], 1000, (_, _) => true) is null &&
                SourcePvpBotQuicksandHazard.Evade(
                    botPos, [approaching], 2000, (_, _) => true) is null,
                "bot quicksand: evade ignores age <= 0 and age >= 1");

            // age = 0.2s => tâm dự đoán tại (460, 500), cách bot 40px <= 210 => lùi thẳng sang (644, 500).
            var straight = SourcePvpBotQuicksandHazard.Evade(
                botPos, [approaching], 1200, (_, _) => true);

            check(
                straight is { ForceRepath: true } &&
                straight.Goal == new MapPoint(644, 500),
                "bot quicksand: evade steps directly away with ForceRepath");

            // Nếu đường lùi thẳng bị tường chắn, thử góc lệch +0.8 rad.
            var angled = SourcePvpBotQuicksandHazard.Evade(
                botPos,
                [approaching],
                1200,
                (_, dest) => dest != new MapPoint(644, 500));

            check(
                angled is { ForceRepath: true } &&
                angled.Goal != new MapPoint(644, 500) &&
                angled.Goal.Y > 500,
                "bot quicksand: evade falls back to +0.8 rad when straight path is blocked");

            // Lốc ở xa ngoài bán kính 210 không kích hoạt né.
            var farWind = new SourcePvpBotWindObservation(
                new(100, 500), new(0, 0), 1000);

            check(
                SourcePvpBotQuicksandHazard.Evade(
                    botPos, [farWind], 1200, (_, _) => true) is null,
                "bot quicksand: distant wind outside 210px does not override goal");
        }

        // 2. Kiểm tầm nhìn lốc (<= 600, tường chắn) và né lốc trong AfterCast trên map 170.
        {
            var wall = new MapRectangle(700, 400, 760, 800);
            var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
            {
                [1] = new[] { new MapPoint(500, 600) },
                [2] = new[] { new MapPoint(1600, 600) }
            };

            SourceFlagDefinition[] flags =
            [
                new(0, new(600, 600), 0, 0, 2000, 25),
                new(1, new(1400, 600), 0, 0, 2000, 25)
            ];

            SourceWindDefinition[] winds =
            [
                // Lốc 1 trong tầm nhìn (cách 200 px, không bị tường chắn).
                new(3260216, new(300, 600), 0, [new(300, 600), new(600, 600)]),
                // Lốc 2 bị tường chắn ở X=700..760.
                new(3260216, new(850, 600), 0, [new(850, 600), new(950, 600)])
            ];

            var map = new SourceBattleMap(new(
                170, 1800, 1200, new(36, 36, 1764, 1164),
                [wall], [], [], spawns, spawns,
                new([], flags, [], [], Winds: winds)));

            SourceActorInfo[] actors =
            [
                new(1, 30000001, "Bot", 10000077, 6, 1, spawns[1][0], Human: false),
                new(2, 30000002, "Human", 10000064, 6, 2, spawns[2][0])
            ];

            var world = new SourceBattleArena(
                map, data, actors, 1000,
                SourceKitRegistry.Create,
                () => .5,
                arena => new SourcePkController(arena, flags, installObjects: true));

            // Đợi hết intro để lốc xuất hiện và bắt đầu di chuyển.
            world.Advance(4100);
            world.Drain();

            var perception = new SourcePvpBotPerception(world, 1);
            var frame = perception.Capture();

            check(
                frame.Winds.Count == 1 &&
                frame.Winds[0].Velocity.X > 0,
                "bot quicksand: perception sees clear wind within 600px and hides occluded wind");

            // Qua AfterCast sau 200ms: bot dùng quan sát trễ để né lốc đang tiến tới.
            world.Advance(4300);
            world.Drain();

            var nav = new SourceNpcNavigation(world.Map);
            var strategy = new SourcePvpRoboStrategy(
                world, 1, nav,
                (lo, hi) => (lo + hi) / 2,
                (mean, _) => mean);

            var actor = world.Actor(1)!;
            var bridge = new SourcePvpBotKitBridge(world, 1);

            var context = new SourcePvpBotDecisionContext(
                actor.Life,
                world.Now,
                bridge.Capture(actor.Life),
                frame);

            var evade = strategy.AfterCast(context);

            check(
                evade is { ForceRepath: true } &&
                evade.Goal.X > actor.PositionAt(world.Now).X,
                "bot quicksand: AfterCast evades observed approaching tornado");
        }

        // 3. Địa hình thật của map 170 với đủ lốc xoáy nguồn cho cả Zoro và Ichigo.
        foreach (int tank in new[] { 10000077, 10000064 })
        {
            var definition = maps.Get(170);
            SourcePvpBotMapScope.Require(new(definition));

            var owned = new OwnedTank
            {
                Uuid = $"quicksand-host-{tank}",
                TankId = 10000077,
                Level = 6,
                ExternalId = SourceRules.Require(
                    tables, "TankUpTemplate_table",
                    ("nTankId", 10000077), ("nLevel", 6)).Int("nExternal")
            };

            var botTank = new OwnedTank
            {
                Uuid = $"quicksand-bot-{tank}",
                TankId = tank,
                Level = 6,
                ExternalId = SourceRules.Require(
                    tables, "TankUpTemplate_table",
                    ("nTankId", tank), ("nLevel", 6)).Int("nExternal")
            };

            var room = new MatchRoom(
                654470, "Quicksand bot", 170, 3, 2, 30000001);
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
                $"bot quicksand 170/{tank}: authored navigation with tornadoes reaches capture flag");

            runtime.Stop();
        }
    }
}