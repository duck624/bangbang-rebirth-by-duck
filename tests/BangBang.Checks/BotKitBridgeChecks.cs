using BangBang.Domain;
using BangBang.Infrastructure;

static class BotKitBridgeChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(
            Path.Combine(root, "content/templates"));

        var data = new SourceCombatData(tables);

        SourceBattleArena World(
            int tank = 10000077,
            bool human = false,
            bool started = true)
        {
            var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
            {
                [1] = new[] { new MapPoint(180, 600) },
                [2] = new[] { new MapPoint(540, 600) }
            };

            var definition = new SourceMapDefinition(
                19, 2400, 1200,
                new(36, 36, 2364, 1164),
                Array.Empty<MapRectangle>(),
                Array.Empty<MapRectangle>(),
                Array.Empty<MapRectangle>(),
                spawns, spawns);

            SourceActorInfo[] infos =
            [
                new(
                    1, 30000001, "Bot", tank, 6, 1,
                    new(180, 600), Human: human),
                new(
                    2, 30000002, "Enemy", 10000064, 6, 2,
                    new(540, 600))
            ];

            var arena = new SourceBattleArena(
                new(definition),
                data,
                infos,
                1000,
                SourceKitRegistry.Create,
                () => .5,
                world => new SourcePkController(world));

            if (started)
                arena.Advance(4000);

            return arena;
        }

        var zoroWorld = World();
        var zoro = zoroWorld.Actor(1)!;
        var bridge = new SourcePvpBotKitBridge(zoroWorld, 1);
        var life = zoro.Life;
        var initial = bridge.Capture(life);

        check(
            initial.Self.FireRange == 336 &&
            !initial.Self.Ready &&
            initial.Self.ScatterCount == 0 &&
            initial.Allies.Any(ally => ally.Id == zoro.Id),
            "bot bridge: captures real Zoro state and template range");

        long beforeTime = zoroWorld.Now;
        int beforeCharge = zoro.Kit.Status(2, beforeTime).Count;

        check(
            bridge.TryCast(life, new(2, new(540, 600), 2)) &&
            zoro.Kit.Status(2, zoroWorld.Now).Count == beforeCharge - 1 &&
            zoroWorld.Now == beforeTime,
            "bot bridge: real Space consumes one charge without advancing time");

        check(
            !bridge.TryCast(life, new(2, new(540, 600), 2)) &&
            zoro.Kit.Status(2, zoroWorld.Now).Count == beforeCharge - 1,
            "bot bridge: cooldown rejects repeated Space without extra charge loss");

        check(
            bridge.TryCast(life, new(10, zoro.PositionAt(zoroWorld.Now), 1)) &&
            bridge.Capture(life).Self.Buffs.Contains(351401) &&
            !initial.Self.Buffs.Contains(351401),
            "bot bridge: live buff changes do not mutate old self snapshot");

        check(
            !bridge.TryCast(
                new(life.ObjectId, life.Generation + 1),
                new(0, new(540, 600), 2)),
            "bot bridge: rejects mismatched actor generation");

        check(
            !bridge.TryCast(life, new(99, new(540, 600), 2)) &&
            !bridge.TryCast(life, new(0, new(double.NaN, 600), 2)),
            "bot bridge: rejects unknown slot and nonfinite aim");

        var firstWorld = World();
        var firstBot = firstWorld.Actor(1)!;
        var firstBridge = new SourcePvpBotKitBridge(firstWorld, 1);

        SourcePvpBotSkillChoice[] sequence =
        [
            new(0, firstBot.PositionAt(firstWorld.Now), 2),
            new(2, new(540, 600), 2),
            new(10, firstBot.PositionAt(firstWorld.Now), 1)
        ];

        var accepted = firstBridge.TryFirst(firstBot.Life, sequence);

        check(
            accepted.HasValue &&
            accepted.Value.Slot == 2 &&
            !firstBot.HasBuff(351401, firstWorld.Now) &&
            firstBot.Kit.Status(2, firstWorld.Now).Count == 2,
            "bot bridge: tries rejected choice then stops after first success");

        var readyWorld = World();
        var readyBot = readyWorld.Actor(1)!;
        var readyBridge = new SourcePvpBotKitBridge(readyWorld, 1);

        check(
            readyBridge.TryCast(
                readyBot.Life, new(1, new(540, 600), 2)) &&
            readyBridge.Capture(readyBot.Life).Self.Ready,
            "bot bridge: reads real Zoro blink preparation");

        readyWorld.Advance(readyWorld.Now + 50);
        var afterBlink = readyBridge.Capture(readyBot.Life);

        check(
            !afterBlink.Self.Ready &&
            afterBlink.Self.ScatterCount == 3,
            "bot bridge: reads real scatter state after blink event");

        var context = readyBridge.Capture(readyBot.Life);
        readyWorld.Advance(readyWorld.Now + 1);

        check(
            Rejects<InvalidOperationException>(() =>
            {
                context.BlinkDestination(
                    context.Self.Position, new(900, 600));
            }),
            "bot bridge: stale geometry context cannot be reused next tick");

        // Robo không có thời gian khóa giới thiệu.
        var immediateWorld = World(started: false);

        // Xử lý các sự kiện khởi tạo đến hạn ngay tại thời điểm hiện tại.
        // Không cộng thêm thời gian chờ giả cho Robo.
        immediateWorld.Advance(immediateWorld.Now);

        var immediateBot = immediateWorld.Actor(1)!;
        var immediateBridge = new SourcePvpBotKitBridge(immediateWorld, 1);

        int initialStock =
            immediateBot.Kit.Status(2, immediateWorld.Now).Count;

        check(
            SourcePkRules.For(19).IntroMs == 0 &&
            immediateWorld.InputAllowed &&
            immediateBridge.TryCast(
                immediateBot.Life, new(2, new(540, 600), 2)) &&
            immediateBot.Kit.Status(2, immediateWorld.Now).Count ==
                initialStock - 1,
            "bot bridge: Robo permits immediate cast and consumes one stock");

        // Kiểm một giai đoạn thực sự bị khóa: trận đã kết thúc.
        var endedWorld = World();
        var endedBot = endedWorld.Actor(1)!;
        var endedBridge = new SourcePvpBotKitBridge(endedWorld, 1);

        endedWorld.Advance(endedWorld.Match!.Deadline);

        int endedStock =
            endedBot.Kit.Status(2, endedWorld.Now).Count;

        long endedTime = endedWorld.Now;

        check(
            endedWorld.Match!.Finished &&
            !endedWorld.InputAllowed &&
            !endedBridge.TryCast(
                endedBot.Life, new(2, new(540, 600), 2)) &&
            endedBot.Kit.Status(2, endedWorld.Now).Count == endedStock &&
            endedWorld.Now == endedTime,
            "bot bridge: finished match rejects cast without consuming stock");
        var ichigoWorld = World(tank: 10000064);
        var ichigo = ichigoWorld.Actor(1)!;
        var ichigoBridge = new SourcePvpBotKitBridge(ichigoWorld, 1);

        check(
            ichigoBridge.Capture(ichigo.Life).Self.FireRange == 408,
            "bot bridge: reads real Ichigo template range");

        ichigo.Mp = 0;
        int eCharge = ichigo.Kit.Status(1, ichigoWorld.Now).Count;

        check(
            !ichigoBridge.TryCast(
                ichigo.Life, new(1, new(540, 600), 2)) &&
            ichigo.Kit.Status(1, ichigoWorld.Now).Count == eCharge &&
            ichigo.Mp == 0,
            "bot bridge: native Ichigo resource guard preserves MP and charge");

        ichigo.Mp = 150;

        check(
            ichigoBridge.TryCast(
                ichigo.Life, new(1, new(540, 600), 2)) &&
            ichigo.Mp == 110 &&
            ichigo.Kit.Status(1, ichigoWorld.Now).Count == eCharge - 1 &&
            ichigoBridge.Capture(ichigo.Life).Self.Ready,
            "bot bridge: native Ichigo E pays MP and charge exactly once");

        ichigoWorld.Advance(ichigoWorld.Now + 50);

        check(
            !ichigoBridge.Capture(ichigo.Life).Self.Ready &&
            ichigoWorld.Actor(2)!.Buffs
                .Get(339210, ichigoWorld.Now)?.Caster == ichigo.Id,
            "bot bridge: native E event finishes and applies owned mark");

        var cleanseWorld = World(tank: 10000064);
        var cleanseBot = cleanseWorld.Actor(1)!;
        var cleanseBridge = new SourcePvpBotKitBridge(cleanseWorld, 1);

        cleanseWorld.Actor(2)!.Buff(
            339315, cleanseWorld.Now, cleanseBot);

        check(
            cleanseBot.Blocked("attack", cleanseWorld.Now) &&
            cleanseBridge.TryCast(
                cleanseBot.Life,
                new(2, cleanseBot.PositionAt(cleanseWorld.Now), 1)),
            "bot bridge: initial Bankai retains native hard-control exception");

        cleanseWorld.Advance(cleanseWorld.Now + 50);
        var bankai = cleanseBridge.Capture(cleanseBot.Life);

        check(
            !cleanseBot.HasBuff(339315, cleanseWorld.Now) &&
            !bankai.Self.Ready &&
            bankai.Self.Slot2Skill == 339306,
            "bot bridge: Bankai event cleanses and exposes real Space recast");

        var reflectWorld = World();
        var reflectBot = reflectWorld.Actor(1)!;
        var reflectBridge = new SourcePvpBotKitBridge(reflectWorld, 1);

        reflectBridge.TryCast(
            reflectBot.Life,
            new(10, reflectBot.PositionAt(reflectWorld.Now), 1));

        check(
            reflectBridge.TrySteerZoro(
                reflectBot.Life, new(180, 1000)),
            "bot bridge: accepts stored Zoro aim for current life");

        var incoming = reflectWorld.Shoot(
            reflectWorld.Actor(2)!, 339100,
            new(540, 600), new(180, 600), 100, "physical")
            ?? throw new Exception("Missing reflection fixture.");

        ((ZoroSourceKit)reflectBot.Kit).Reflect(
            incoming, reflectWorld.Now);

        reflectWorld.Advance(reflectWorld.Now);

        var reflected = reflectWorld.Drain()
            .Select(envelope => envelope.Fact)
            .OfType<ProjectileFact>()
            .Where(fact => fact.Owner == 1 && fact.Template == 351411)
            .ToArray();

        check(
            reflected.Length == 1 &&
            reflected[0].Destination.X == reflected[0].Start.X &&
            reflected[0].Destination.Y > reflected[0].Start.Y,
            "bot bridge: reflection uses stored aim instead of current enemy position");

        var noAimWorld = World();
        var noAimBot = noAimWorld.Actor(1)!;

        var noAimShot = noAimWorld.Shoot(
            noAimWorld.Actor(2)!, 339100,
            new(540, 600), new(180, 600), 100, "physical")
            ?? throw new Exception("Missing no-aim reflection fixture.");

        ((ZoroSourceKit)noAimBot.Kit).Reflect(noAimShot, noAimWorld.Now);
        noAimWorld.Advance(noAimWorld.Now);

        check(
            !noAimWorld.Drain().Any(envelope =>
                envelope.Fact is ProjectileFact { Template: 351411 }),
            "bot bridge: absent stored aim does not acquire a fresh enemy");

        var humanWorld = World(human: true);

        check(
            Rejects<NotSupportedException>(() =>
            {
                _ = new SourcePvpBotKitBridge(humanWorld, 1);
            }),
            "bot bridge: cannot bind human controls as bot controls");

        var humanShot = humanWorld.Shoot(
            humanWorld.Actor(2)!, 339100,
            new(540, 600), new(180, 600), 100, "physical")
            ?? throw new Exception("Missing human reflection fixture.");

        ((ZoroSourceKit)humanWorld.Actor(1)!.Kit)
            .Reflect(humanShot, humanWorld.Now);

        humanWorld.Advance(humanWorld.Now);

        check(
            humanWorld.Drain().Any(envelope =>
                envelope.Fact is AutoBulletFact &&
                envelope.OnlyViewer == 1),
            "bot bridge: human Zoro retains private mouse-aim request");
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
}