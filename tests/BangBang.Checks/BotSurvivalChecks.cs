using BangBang.Domain;
using BangBang.Infrastructure;

static class BotSurvivalChecks
{
    private static SourcePvpBotRepairBox Box() =>
        new(
            100,
            0,
            new(348, 348),
            new(324, 324, 372, 372));

    private static SourcePvpBotTargetObservation Enemy(
        int id = 20,
        double hp = .6,
        MapPoint? position = null,
        bool objective = false) =>
        new(
            id,
            0,
            position ?? new MapPoint(300, 348),
            new(0, 0),
            hp,
            hp * 1000,
            1000,
            false,
            objective,
            !objective,
            false,
            false,
            false);

    private static SourcePvpBotRepairContext Context() =>
        new(
            new(
                5,
                1,
                10000077,
                new(84, 348),
                .2,
                1000,
                336,
                new HashSet<int>()),
            1000,
            0,
            Array.Empty<SourcePvpBotRepairBox>(),
            Array.Empty<SourcePvpBotRepairNeighbor>(),
            Array.Empty<SourcePvpBotRepairReservation>(),
            new[] { Enemy() },
            Array.Empty<MapRectangle>());

    private static SourceBattleMap Map(
        IReadOnlyList<SourcePvpBotRepairBox> boxes)
    {
        var walls = boxes
            .Where(box => box.Alive)
            .Select(box => box.Rectangle)
            .ToArray();

        var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
        {
            [1] = new[] { new MapPoint(84, 348) },
            [2] = new[] { new MapPoint(636, 348) }
        };

        return new(new SourceMapDefinition(
            19,
            2400,
            1200,
            new(36, 36, 2364, 1164),
            walls,
            walls,
            walls,
            spawns,
            spawns));
    }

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
        var original = Context();
        var unavailable = new SourcePvpBotLastStandReadiness(false, false);

        var support = new[]
        {
            new SourcePvpBotRepairNeighbor(6, 1, new(84, 448))
        };

        var threeEnemies = new[]
        {
            Enemy(20, position: new(300, 348)),
            Enemy(21, position: new(324, 348)),
            Enemy(22, position: new(348, 348))
        };

        (
            SourcePvpBotSurvivalDecision Decision,
            SourcePvpBotRepairPlanner Planner
        ) Expect(
            string name,
            SourcePvpBotRepairContext context,
            SourcePvpBotLastStandReadiness readiness,
            bool commit = false,
            bool recovering = false,
            bool outnumbered = false,
            bool retreat = false,
            bool canRecover = true)
        {
            var map = Map(context.Boxes);
            var planner = new SourcePvpBotRepairPlanner(
                map, new SourceNpcNavigation(map));

            var decision = SourcePvpBotSurvivalPolicy.Prepare(
                context, readiness, planner);

            check(
                decision.Commit == commit &&
                decision.CanRecover == canRecover &&
                decision.Recovering == recovering &&
                decision.Outnumbered == outnumbered &&
                decision.RetreatWhenEngaged == retreat,
                $"bot survival: {name}");

            return (decision, planner);
        }

        // Ngưỡng HP và điều kiện LAST_STAND đã đối chiếu Python.
        var weakSupported = original with
        {
            Neighbors = support,
            Seen = new[] { Enemy(hp: .24) }
        };

        Expect(
            "supported weak enemy allows last stand",
            weakSupported, unavailable,
            commit: true);

        Expect(
            "enemy exactly 25 percent is not weak threshold",
            weakSupported with { Seen = new[] { Enemy(hp: .25) } },
            unavailable,
            retreat: true);

        Expect(
            "weak enemy without support does not force commitment",
            original with { Seen = new[] { Enemy(hp: .24) } },
            unavailable,
            retreat: true);

        Expect(
            "ready Space allows supported last stand",
            original with { Neighbors = support },
            new(true, false),
            commit: true);

        Expect(
            "ready R allows supported last stand",
            original with { Neighbors = support },
            new(false, true),
            commit: true);

        Expect(
            "no ready last-stand slot",
            original with { Neighbors = support },
            unavailable,
            retreat: true);

        Expect(
            "three close enemies exceed one supporting ally",
            weakSupported with { Seen = threeEnemies },
            new(true, true),
            retreat: true);

        Expect(
            "enemy at exact 360 boundary remains close",
            weakSupported with
            {
                Seen = new[] { Enemy(hp: .24, position: new(444, 348)) }
            },
            unavailable,
            commit: true);

        Expect(
            "enemy beyond 360 cannot justify last stand",
            weakSupported with
            {
                Seen = new[] { Enemy(hp: .24, position: new(444.001, 348)) }
            },
            unavailable,
            retreat: true);

        Expect(
            "ally at exact 450 boundary supports",
            weakSupported with
            {
                Neighbors = new[]
                {
                    new SourcePvpBotRepairNeighbor(6, 1, new(84, 798))
                }
            },
            unavailable,
            commit: true);

        Expect(
            "ally beyond 450 cannot justify last stand",
            weakSupported with
            {
                Neighbors = new[]
                {
                    new SourcePvpBotRepairNeighbor(6, 1, new(84, 798.001))
                }
            },
            unavailable,
            retreat: true);

        var exactForty = Expect(
            "exactly 40 percent neither commits nor seeks repair",
            weakSupported with
            {
                Self = original.Self with { HpRatio = .4 },
                Boxes = new[] { Box() }
            },
            unavailable);

        check(
            exactForty.Planner.CheckAt == 0,
            "bot survival: 40 percent skips repair scan");

        var committed = Expect(
            "commitment takes priority over available repair",
            weakSupported with
            {
                Self = original.Self with { HpRatio = .399 },
                Boxes = new[] { Box() }
            },
            unavailable,
            commit: true);

        check(
            committed.Planner.CheckAt == 0,
            "bot survival: committed fight skips repair scan");

        Expect(
            "below 28 percent retreats",
            original with
            {
                Self = original.Self with { HpRatio = .279 }
            },
            unavailable,
            retreat: true);

        Expect(
            "exactly 28 percent does not trigger critical retreat",
            original with
            {
                Self = original.Self with { HpRatio = .28 }
            },
            unavailable);

        Expect(
            "two enemies do not exceed source solo threshold",
            original with
            {
                Self = original.Self with { HpRatio = .5 },
                Seen = threeEnemies.Take(2).ToArray()
            },
            unavailable);

        Expect(
            "three enemies trigger outnumbered retreat below 55 percent",
            original with
            {
                Self = original.Self with { HpRatio = .549 },
                Seen = threeEnemies
            },
            unavailable,
            outnumbered: true,
            retreat: true);

        Expect(
            "exactly 55 percent does not trigger outnumbered retreat",
            original with
            {
                Self = original.Self with { HpRatio = .55 },
                Seen = threeEnemies
            },
            unavailable,
            outnumbered: true);

        Expect(
            "one real peer changes source ally count",
            original with
            {
                Self = original.Self with { HpRatio = .5 },
                Neighbors = support,
                Seen = threeEnemies
            },
            unavailable);

        Expect(
            "self NPC dead ally and enemy do not inflate peer count",
            original with
            {
                Self = original.Self with { HpRatio = .5 },
                Seen = threeEnemies,
                Neighbors = new[]
                {
                    new SourcePvpBotRepairNeighbor(5, 1, new(84, 348)),
                    new SourcePvpBotRepairNeighbor(
                        6, 1, new(84, 448), IsNpc: true),
                    new SourcePvpBotRepairNeighbor(
                        7, 1, new(84, 448), Alive: false),
                    new SourcePvpBotRepairNeighbor(8, 2, new(84, 448))
                }
            },
            unavailable,
            outnumbered: true,
            retreat: true);

        Expect(
            "peer at exact 600 boundary is excluded",
            original with
            {
                Self = original.Self with { HpRatio = .5 },
                Seen = threeEnemies,
                Neighbors = new[]
                {
                    new SourcePvpBotRepairNeighbor(6, 1, new(684, 348))
                }
            },
            unavailable,
            outnumbered: true,
            retreat: true);

        Expect(
            "enemy at exact 960 boundary is excluded",
            original with
            {
                Self = original.Self with { HpRatio = .5 },
                Seen = new[]
                {
                    Enemy(20),
                    Enemy(21),
                    Enemy(22, position: new(1044, 348))
                }
            },
            unavailable);

        Expect(
            "objective does not inflate hostile tank count",
            original with
            {
                Self = original.Self with { HpRatio = .5 },
                Seen = new[]
                {
                    Enemy(20),
                    Enemy(21),
                    Enemy(22, objective: true)
                }
            },
            unavailable);

        var repairing = Expect(
            "available repair causes engaged retreat below 40 percent",
            original with
            {
                Self = original.Self with { HpRatio = .399 },
                Boxes = new[] { Box() }
            },
            unavailable,
            recovering: true,
            retreat: true);

        check(
            repairing.Decision.Repair is { } retainedRepair &&
            retainedRepair.BoxId == 100 &&
            retainedRepair.Goal == new MapPoint(420, 348) &&
            retainedRepair.Threats.Count == 1 &&
            retainedRepair.Threats[0] == new MapPoint(300, 348),
            "bot survival: retains real repair planner destination and threats");

        var vanished = Expect(
            "vanished Ichigo cannot seek repair",
            original with
            {
                Self = original.Self with
                {
                    TankId = 10000064,
                    Vanish = true
                },
                Boxes = new[] { Box() }
            },
            unavailable,
            retreat: true,
            canRecover: false);

        check(
            vanished.Planner.CheckAt == 0,
            "bot survival: vanished Ichigo skips repair scan");

        Expect(
            "normal Ichigo can seek repair",
            original with
            {
                Self = original.Self with { TankId = 10000064 },
                Boxes = new[] { Box() }
            },
            unavailable,
            recovering: true,
            retreat: true);

        var farOnly = Expect(
            "repair receives nearby observations only",
            original with
            {
                Self = original.Self with { HpRatio = .3 },
                Boxes = new[] { Box() },
                Seen = new[] { Enemy(position: new(1044, 348)) }
            },
            unavailable,
            recovering: true,
            retreat: true);

        check(
            farOnly.Decision.Repair is { Threats.Count: 0 },
            "bot survival: outside-range observation is absent from repair threats");

        // Không đủ điều kiện hồi máu phải bỏ đích cũ,
        // nhưng không reset thời gian quét của planner.
        var releaseContext = original with { Boxes = new[] { Box() } };
        var releaseMap = Map(releaseContext.Boxes);
        var releasePlanner = new SourcePvpBotRepairPlanner(
            releaseMap, new SourceNpcNavigation(releaseMap));

        var priorPlan = releasePlanner.Find(releaseContext);

        var released = SourcePvpBotSurvivalPolicy.Prepare(
            releaseContext with
            {
                Self = original.Self with { HpRatio = .6 }
            },
            unavailable,
            releasePlanner);

        check(
            priorPlan is not null &&
            !released.Recovering &&
            releasePlanner.BoxId is null &&
            releasePlanner.Goal is null &&
            releasePlanner.CheckAt == 2000,
            "bot survival: leaving recovery clears goal without resetting scan clock");

        CheckLiveReadiness(root, check);
    }

    private static void CheckLiveReadiness(
        string root,
        Action<bool, string> check)
    {
        var data = new SourceCombatData(new SourceTables(
            Path.Combine(root, "content/templates")));

        foreach (int tank in new[] { 10000077, 10000064 })
        {
            var map = Map(Array.Empty<SourcePvpBotRepairBox>());

            SourceActorInfo[] infos =
            [
                new(
                    1, 30000001, "Bot", tank, 6, 1,
                    new(84, 348), Human: false),
                new(
                    2, 30000002, "Enemy", 10000064, 6, 2,
                    new(636, 348))
            ];

            var arena = new SourceBattleArena(
                map,
                data,
                infos,
                1000,
                SourceKitRegistry.Create,
                () => .5,
                world => new SourcePkController(world));

            arena.Advance(4000);

            var bot = arena.Actor(1)!;
            var bridge = new SourcePvpBotKitBridge(arena, 1);
            long now = arena.Now;

            bot.Mp = 0;
            bot.Cooldowns[2] = now;
            bot.Cooldowns[10] = now;

            int stock = bot.Kit.Status(2, now).Count;
            var initial = bridge.CaptureLastStandReadiness(bot.Life);

            check(
                initial.Slot2Ready &&
                initial.Slot10Ready &&
                bot.Mp == 0 &&
                bot.Kit.Status(2, now).Count == stock &&
                bot.Cooldowns[2] == now &&
                bot.Cooldowns[10] == now &&
                arena.Now == now,
                $"bot survival bridge {tank}: snapshot does not cast or require MP");

            bot.Cooldowns[2] = now + 1;
            var future = bridge.CaptureLastStandReadiness(bot.Life);

            check(
                !future.Slot2Ready && future.Slot10Ready,
                $"bot survival bridge {tank}: future cooldown is not ready");

            bot.Cooldowns[2] = now;
            bot.Cooldowns.Remove(10);
            var missing = bridge.CaptureLastStandReadiness(bot.Life);

            check(
                missing.Slot2Ready && !missing.Slot10Ready,
                $"bot survival bridge {tank}: deadline equality works and missing key is not ready");

            bot.Cooldowns[10] = now;
            bot.Buff(314303, now, duration: 1000);

            var sealedSlots = bridge.CaptureLastStandReadiness(bot.Life);

            check(
                bot.Sealed(2, now) &&
                bot.Sealed(10, now) &&
                !sealedSlots.Slot2Ready &&
                !sealedSlots.Slot10Ready &&
                initial.Slot2Ready &&
                initial.Slot10Ready,
                $"bot survival bridge {tank}: live seal applies without mutating old snapshot");

            check(
                Rejects<InvalidOperationException>(() =>
                    bridge.CaptureLastStandReadiness(
                        new(bot.Id, bot.Generation + 1))),
                $"bot survival bridge {tank}: stale actor generation is rejected");
        }
    }
}