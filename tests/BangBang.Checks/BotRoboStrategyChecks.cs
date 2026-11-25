using BangBang.Domain;
using BangBang.Infrastructure;

static class BotRoboStrategyChecks
{
    private static bool Rejects<T>(Action action) where T : Exception
    {
        try { action(); return false; }
        catch (T) { return true; }
    }

    public static void Run(string root, Action<bool, string> check)
    {
        var data = new SourceCombatData(new SourceTables(
            Path.Combine(root, "content/templates")));

        SourceBattleArena World(
            int tank = 10000077,
            MapPoint? own = null,
            MapPoint? enemy = null,
            SourceMapNpc? node = null)
        {
            var start = own ?? new MapPoint(180, 600);
            var end = enemy ?? new MapPoint(420, 600);

            var walls = node is null
                ? Array.Empty<MapRectangle>()
                : new[] { node.Rectangle };

            var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
            {
                [1] = new[] { start },
                [2] = new[] { end }
            };

            var script = node is null ? null : new SourceMapScript(
                new[] { node },
                Array.Empty<SourceFlagDefinition>(),
                Array.Empty<SourcePortalDefinition>(),
                Array.Empty<MapPoint>());

            var map = new SourceBattleMap(new(
                19, 2400, 1200, new(36, 36, 2364, 1164),
                walls, walls, walls, spawns, spawns, script));

            SourceActorInfo[] infos =
            [
                new(
                    1, 30000001, "Bot", tank, 6, 1,
                    start, Human: false),
                new(
                    2, 30000002, "Enemy", 10000064, 6, 2,
                    end)
            ];

            var arena = new SourceBattleArena(
                map,
                data,
                infos,
                1000,
                SourceKitRegistry.Create,
                () => .5,
                world => new SourcePkController(
                    world, installObjects: node is not null));

            arena.Advance(4000);
            return arena;
        }

        SourcePvpBotDecisionContext Context(
            SourceBattleArena arena,
            SourcePvpBotPerceptionFrame frame,
            MapPoint? goal = null)
        {
            var actor = arena.Actor(1)!;

            return new(
                actor.Life,
                arena.Now,
                new SourcePvpBotKitBridge(arena, 1)
                    .Capture(actor.Life, goal: goal),
                frame);
        }

        var world = World();
        var actor = world.Actor(1)!;
        int uniformCalls = 0;
        int gaussCalls = 0;

        var strategy = new SourcePvpRoboStrategy(
            world,
            1,
            new SourceNpcNavigation(world.Map),
            (low, high) =>
            {
                uniformCalls++;
                return (low + high) / 2;
            },
            (mean, sigma) =>
            {
                gaussCalls++;
                return mean;
            });

        var empty = strategy.Decide(Context(
            world, SourcePvpBotPerceptionFrame.Empty));

        check(
            empty.Goal == new MapPoint(300, 600) &&
            empty.Choices.Count == 0 &&
            empty.Aim is null &&
            strategy.TargetId is null &&
            uniformCalls == 0 && gaussCalls == 0,
            "bot strategy: empty delayed sample patrols without live target or aim RNG");

        var observed = new SourcePvpBotPerception(world, 1).Capture();
        var hp = actor.Hp;
        int mp = actor.Mp;
        var cooldowns = actor.Cooldowns.ToArray();

        var intent = strategy.Decide(Context(
            world, observed, empty.Goal));

        check(
            strategy.TargetId == 2 &&
            intent.Aim == new MapPoint(420, 600) &&
            intent.Goal == new MapPoint(180, 672) &&
            intent.Choices.Select(choice => choice.Slot)
                .SequenceEqual(new[] { 2, 0 }) &&
            uniformCalls == 1 && gaussCalls == 1,
            "bot strategy: Zoro composes source spacing aim Space and basic order");

        check(
            actor.Hp == hp &&
            actor.Mp == mp &&
            actor.Cooldowns.SequenceEqual(cooldowns) &&
            world.Now == 4000,
            "bot strategy: deciding does not cast spend resources or advance arena");

        world.Actor(2)!.Position = new(1800, 600);
        var delayed = strategy.Decide(Context(world, observed));

        check(
            strategy.TargetId == 2 &&
            delayed.Aim == new MapPoint(420, 600),
            "bot strategy: current hidden enemy position cannot replace delayed sample");

        var wrongTime = Context(world, observed) with
        {
            Now = world.Now - 1
        };

        check(
            Rejects<InvalidOperationException>(() =>
                strategy.Decide(wrongTime)),
            "bot strategy: stale own decision time is rejected");

        strategy.Reset();

        var reset = strategy.Decide(Context(
            world, SourcePvpBotPerceptionFrame.Empty));

        check(
            strategy.TargetId is null &&
            reset.Goal == new MapPoint(300, 600),
            "bot strategy: reset clears target and patrol memory");

        var scenery = new SourceMapNpc(
            1, 2000, new(240, 600), 0, 1000, 1,
            new(228, 576, 252, 624));

        var coverWorld = World(
            enemy: new(1800, 600), node: scenery);

        var coverStrategy = new SourcePvpRoboStrategy(
            coverWorld,
            1,
            new SourceNpcNavigation(coverWorld.Map),
            (low, high) => (low + high) / 2,
            (mean, sigma) => mean);

        var coverFrame =
            new SourcePvpBotPerception(coverWorld, 1).Capture();

        check(
            coverFrame.Targets.Any(row => row.Barrier),
            "bot strategy: real map scenery is observed without rejecting NPC kit");

        var beforeProof = coverStrategy.Decide(
            Context(coverWorld, coverFrame));

        check(
            coverStrategy.TargetId is null &&
            beforeProof.Choices.Count == 0,
            "bot strategy: visible scenery alone is not a combat target");

        var bot = coverWorld.Actor(1)!;

        coverStrategy.NoteBlockage(
            Context(coverWorld, coverFrame, beforeProof.Goal),
            new(
                SourcePvpBotWalkKind.Stop,
                8,
                bot.PositionAt(coverWorld.Now),
                bot.PositionAt(coverWorld.Now),
                new(204, 600)));

        check(
            coverStrategy.TargetId is null,
            "bot strategy: blockage proof does not acquire or cast immediately");

        coverWorld.Advance(coverWorld.Now + 180);

        var afterProof = coverStrategy.Decide(Context(
            coverWorld, coverFrame, beforeProof.Goal));

        check(
            coverStrategy.TargetId == ((3 << 26) | 1) &&
            afterProof.Goal == new MapPoint(180, 600) &&
            afterProof.Choices.Count == 1 &&
            afterProof.Choices[0].Slot == 0,
            "bot strategy: next decision uses firing position and only basic on scenery");

        coverStrategy.Reset();

        check(
            coverStrategy.Decide(Context(coverWorld, coverFrame))
                .Choices.Count == 0 &&
            coverStrategy.TargetId is null,
            "bot strategy: reset removes proven scenery hint");

        var repairNode = new SourceMapNpc(
            1, 6, new(348, 600), 0, 1000, 6,
            new(312, 564, 384, 636));

        var repairWorld = World(
            enemy: new(1800, 600), node: repairNode);

        var wounded = repairWorld.Actor(1)!;

        repairWorld.Actor(2)!.Damage(
            wounded,
            wounded.MaxHp * SourceDecimal.Parse(".7"),
            repairWorld.Now,
            school: "true",
            crystalVamp: false,
            ignoreReductions: true);

        var repairStrategy = new SourcePvpRoboStrategy(
            repairWorld,
            1,
            new SourceNpcNavigation(repairWorld.Map),
            (low, high) => (low + high) / 2,
            (mean, sigma) => mean);

        var beforeRepair = wounded.Hp;

        var repairIntent = repairStrategy.Decide(Context(
            repairWorld, SourcePvpBotPerceptionFrame.Empty));

        var nodeActor = repairWorld.Actor((3 << 26) | 1)!;

        check(
            repairIntent.Goal is { } repairGoal &&
            repairIntent.ForceRepath &&
            repairStrategy.TargetId is null &&
            SourcePvpBotRepairPlanner.CanContact(
                repairWorld.Map,
                new(
                    nodeActor.Id,
                    nodeActor.Camp,
                    nodeActor.Position,
                    repairNode.Rectangle),
                repairGoal,
                []) &&
            wounded.Hp == beforeRepair,
            "bot strategy: real repair node supplies contact goal without instant healing");

        var dodgeWorld = World();

        var dodgeBrain = new SourcePvpRoboStrategy(
            dodgeWorld,
            1,
            new SourceNpcNavigation(dodgeWorld.Map),
            (low, high) => (low + high) / 2,
            (mean, sigma) => mean);

        var sensor = new SourcePvpBotPerception(dodgeWorld, 1);
        var oldFrame = sensor.Capture();

        dodgeWorld.Cast(2, 0, new(180, 600), 1, dodgeWorld.Now);
        var bulletFrame = sensor.Capture();

        for (int i = 0; i < 20 && bulletFrame.Bullets.Count == 0; i++)
        {
            dodgeWorld.Advance(dodgeWorld.Now + 10);
            bulletFrame = sensor.Capture();
        }

        check(
            bulletFrame.Bullets.Count > 0 &&
            dodgeBrain.AfterCast(
                Context(dodgeWorld, oldFrame)) is null,
            "bot strategy: new live bullet cannot bypass supplied delayed frame");

        var dodge = dodgeBrain.AfterCast(
            Context(dodgeWorld, bulletFrame));

        check(
            dodge is not null &&
            dodge.ForceRepath &&
            dodge.Goal == new MapPoint(180, 504),
            "bot strategy: AfterCast connects observed projectile to source sidestep");

        foreach (int tank in new[] { 10000077, 10000064 })
        {
            var battle = World(tank: tank);
            var navigation = new SourceNpcNavigation(battle.Map);

            var brain = new SourcePvpRoboStrategy(
                battle,
                1,
                navigation,
                (low, high) => (low + high) / 2,
                (mean, sigma) => mean);

            var runtime = new SourcePvpBotRuntime(
                battle, 1, navigation, brain, (low, high) => low);

            var enemy = battle.Actor(2)!;
            var before = enemy.Hp;
            long begin = battle.Now;

            for (int i = 1; i <= 100; i++)
            {
                battle.Advance(begin + i * 25);
                runtime.Tick();
            }

            check(
                enemy.Hp < before &&
                battle.Now == begin + 2500,
                $"bot strategy {tank}: runtime executes real kit and deals damage without extra Advance");

            runtime.Stop();

            check(
                runtime.Stopped &&
                brain.TargetId is null,
                $"bot strategy {tank}: stop clears brain memory");
        }
    }
}