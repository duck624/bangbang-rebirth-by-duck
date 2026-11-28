using BangBang.Domain;
using BangBang.Infrastructure;

static class BotRuntimeChecks
{
    // Chiến thuật thử để kiểm vòng đời và thứ tự xử lý.
    // Không phải chiến thuật Robo sẽ dùng khi mở phòng chơi.
    private sealed class ProbeStrategy : ISourcePvpBotStrategy
    {
        public int Resets;
        public List<int> SeenCounts { get; } = [];

        public void Reset()
        {
            // Giữ log kiểm tra; strategy thật phải xóa trí nhớ chiến thuật.
            Resets++;
        }

        public SourcePvpBotIntent Decide(SourcePvpBotDecisionContext context)
        {
            SeenCounts.Add(context.Observed.Targets.Count);

            var self = context.Kit.Self;
            var goal = new MapPoint(self.Position.X + 240, self.Position.Y);
            var target = context.Observed.Targets.FirstOrDefault();

            if (target is null)
                return new(goal, []);

            return new(
                goal,
                new[]
                {
                    new SourcePvpBotSkillChoice(2, target.Position, target.Id)
                },
                target.Position);
        }
    }

    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(
            Path.Combine(root, "content/templates"));

        var data = new SourceCombatData(tables);

        SourceBattleArena World(
            IReadOnlyList<MapRectangle>? walls = null)
        {
            walls ??= [];

            var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
            {
                [1] = new[] { new MapPoint(180, 600) },
                [2] = new[] { new MapPoint(540, 600) }
            };

            var definition = new SourceMapDefinition(
                19, 2400, 1200,
                new(36, 36, 2364, 1164),
                walls, walls, Array.Empty<MapRectangle>(),
                spawns, spawns);

            SourceActorInfo[] infos =
            [
                new(
                    1, 30000001, "Bot", 10000077, 6, 1,
                    new(180, 600), Human: false),
                new(
                    2, 30000002, "Enemy", 10000064, 6, 2,
                    new(540, 600))
            ];

            var arena = new SourceBattleArena(
                new(definition), data, infos, 1000,
                SourceKitRegistry.Create, () => .5,
                world => new SourcePkController(world));

            arena.Advance(4000);
            return arena;
        }

        var moveWorld = World();
        var mover = moveWorld.Actor(1)!;
        var moveBridge = new SourcePvpBotKitBridge(moveWorld, 1);
        var start = mover.PositionAt(moveWorld.Now);

        var step = new SourcePvpBotWalkDecision(
            SourcePvpBotWalkKind.Move, 3, start,
            new(start.X + 24, start.Y));

        long moveTime = moveWorld.Now;

        check(
            moveBridge.TryWalk(mover.Life, step) &&
            mover.PositionAt(moveWorld.Now) == start &&
            mover.Motion?.Destination == step.Destination &&
            moveWorld.Now == moveTime,
            "bot runtime: walk starts real motion without advancing time");

        check(
            !moveBridge.TryWalk(mover.Life, step),
            "bot runtime: active motion cannot be restarted");

        moveWorld.Advance(mover.Motion!.Value.End);
        var arrived = mover.PositionAt(moveWorld.Now);

        check(
            !moveBridge.TryWalk(mover.Life, step) &&
            arrived == step.Destination,
            "bot runtime: stale start cannot teleport actor backwards");

        check(
            !moveBridge.TryWalk(
                mover.Life,
                new(
                    SourcePvpBotWalkKind.Move, 3, arrived,
                    new(1200, 600))),
            "bot runtime: direction cannot encode arbitrary teleport endpoint");

        check(
            moveBridge.TryWalk(
                mover.Life,
                new(SourcePvpBotWalkKind.Stop, 8, arrived, arrived)) &&
            mover.Motion is null,
            "bot runtime: stop ends only the existing normal walk");

        var wallWorld = World(new[]
        {
            new MapRectangle(216, 480, 240, 720)
        });

        var wallBot = wallWorld.Actor(1)!;
        var wallBridge = new SourcePvpBotKitBridge(wallWorld, 1);
        var wallStart = wallBot.PositionAt(wallWorld.Now);

        check(
            !wallBridge.TryWalk(
                wallBot.Life,
                new(
                    SourcePvpBotWalkKind.Move, 3, wallStart,
                    new(wallStart.X + 24, wallStart.Y))) &&
            wallBot.Motion is null,
            "bot runtime: executor rechecks wall collision");

        // Explicit game presets must reach the real runtime, not just the UI.
        foreach (var (preset, delay) in new[]
        {
            (SourcePvpBotDifficulty.Normal, 153),
            (SourcePvpBotDifficulty.Hard, 90)
        })
        {
            var tunedWorld = World();
            var tunedStrategy = new ProbeStrategy();
            var tunedRuntime = new SourcePvpBotRuntime(tunedWorld, 1, new(tunedWorld.Map),
                tunedStrategy, (min, _) => min, preset);
            long tunedStart = tunedWorld.Now;
            tunedRuntime.Tick();
            tunedWorld.Advance(tunedStart + delay - 1); tunedRuntime.Tick();
            check(tunedStrategy.SeenCounts.Count == 0,
                $"bot tuning {preset.Name}: no decision before tuned deadline");
            tunedWorld.Advance(tunedStart + delay); tunedRuntime.Tick();
            check(tunedStrategy.SeenCounts.Count == 1,
                $"bot tuning {preset.Name}: real runtime reacts at shorter deadline");
            tunedRuntime.Stop();
        }

        var world = World();
        var bot = world.Actor(1)!;
        var strategy = new ProbeStrategy();
        int draws = 0;

        int Delay(int min, int max)
        {
            if (min != 180 || max != 350)
                throw new Exception("Unexpected reaction RNG bounds.");

            draws++;
            return min;
        }

        var runtime = new SourcePvpBotRuntime(
            world, bot.Id, new(world.Map), strategy, Delay);

        runtime.Tick();

        check(
            strategy.Resets == 1 &&
            strategy.SeenCounts.Count == 0 &&
            draws == 1,
            "bot runtime: fresh instance initializes reaction without deciding");

        world.Advance(4179);
        runtime.Tick();

        check(
            strategy.SeenCounts.Count == 0 && draws == 1,
            "bot runtime: waits for reaction deadline");

        world.Advance(4180);
        runtime.Tick();

        check(
            strategy.SeenCounts.SequenceEqual(new[] { 0 }) &&
            bot.Motion is not null,
            "bot runtime: first decision uses empty observation then begins walking");

        world.Advance(4360);
        runtime.Tick();

        check(
            strategy.SeenCounts.Count == 2 &&
            strategy.SeenCounts[1] > 0 &&
            bot.Kit.Status(2, world.Now).Count == 2,
            "bot runtime: next reaction uses prior observation and real skill stock");

        int calls = strategy.SeenCounts.Count;
        int previousDraws = draws;

        runtime.Tick();

        check(
            strategy.SeenCounts.Count == calls && draws == previousDraws,
            "bot runtime: same-time tick cannot duplicate decision or RNG");

        world.Actor(2)!.Damage(bot, 100000, world.Now, "true");

        check(
            !bot.Alive,
            "bot runtime: death fixture commits through source damage");

        world.Advance(world.Now + 1);
        runtime.Tick();

        check(
            strategy.SeenCounts.Count == calls && draws == previousDraws,
            "bot runtime: dead actor receives no decision or reaction draw");

        world.Advance(world.Now + 5000);

        check(
            bot.Alive && bot.Generation > 0,
            "bot runtime: source respawn creates a new generation");

        int stockAfterRespawn = bot.Kit.Status(2, world.Now).Count;
        long respawnNoticeStart = world.Now;

        runtime.Tick();

        check(
            strategy.Resets == 2 &&
            strategy.SeenCounts.Count == calls &&
            draws == previousDraws &&
            bot.Kit.Status(2, world.Now).Count == stockAfterRespawn,
            "bot runtime: new life resets brain without resetting stock or drawing delay");

        world.Advance(respawnNoticeStart + 249);
        runtime.Tick();

        check(
            strategy.SeenCounts.Count == calls,
            "bot runtime: respawn reaction waits full 250ms");

        world.Advance(respawnNoticeStart + 250);
        runtime.Tick();

        check(
            strategy.SeenCounts.Count == calls + 1 &&
            strategy.SeenCounts[^1] == 0,
            "bot runtime: first post-respawn decision has no previous-life observation");

        calls = strategy.SeenCounts.Count;
        previousDraws = draws;

        runtime.Stop();
        runtime.Stop();

        world.Advance(world.Now + 300);
        runtime.Tick();

        check(
            runtime.Stopped &&
            strategy.Resets == 3 &&
            strategy.SeenCounts.Count == calls &&
            draws == previousDraws,
            "bot runtime: stop is idempotent and prevents later decisions");

        var nextWorld = World();
        var nextStrategy = new ProbeStrategy();
        int nextDraws = 0;

        var nextRuntime = new SourcePvpBotRuntime(
            nextWorld, 1, new(nextWorld.Map), nextStrategy,
            (min, _) => { nextDraws++; return min; });

        nextRuntime.Tick();
        nextWorld.Advance(4180);
        nextRuntime.Tick();

        check(
            nextStrategy.Resets == 1 &&
            nextStrategy.SeenCounts.SequenceEqual(new[] { 0 }) &&
            nextDraws == 2,
            "bot runtime: next match gets fresh reaction and observation state");

        var endedWorld = World();
        var endedStrategy = new ProbeStrategy();

        var endedRuntime = new SourcePvpBotRuntime(
            endedWorld, 1, new(endedWorld.Map), endedStrategy,
            (min, _) => min);

        endedWorld.Advance(endedWorld.Match!.Deadline);
        endedRuntime.Tick();

        check(
            endedRuntime.Stopped && endedStrategy.SeenCounts.Count == 0,
            "bot runtime: finished match stops AI before any decision");
    }
}