using BangBang.Domain;
using BangBang.Infrastructure;

static class BotPerceptionChecks
{
    private sealed class Probe(SourceActorState actor)
        : SourceBattleKit(actor)
    {
        public override IReadOnlyDictionary<int, int> Slots { get; } =
            new Dictionary<int, int> { [0] = 351100 };

        public override void Cast(
            int slot, MapPoint start, MapPoint dest, int target, long now)
        { }

        public override void Event(SourceKitEvent value, long now) { }

        public override bool Piercing(SourceFlight flight) => false;

        public override void Hit(
            SourceFlight flight, SourceActorState target, long now)
        { }
    }

    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(
            Path.Combine(root, "content/templates"));

        var data = new SourceCombatData(tables);

        SourceBattleArena World(
            int observerTank = 10000077,
            IReadOnlyList<MapRectangle>? walls = null)
        {
            walls ??= [];

            var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
            {
                [1] = new[] { new MapPoint(180, 600) },
                [2] = new[] { new MapPoint(600, 600) }
            };

            var definition = new SourceMapDefinition(
                19, 2400, 1200,
                new(36, 36, 2364, 1164),
                walls, walls, Array.Empty<MapRectangle>(),
                spawns, spawns);

            SourceActorInfo[] actors =
            [
                new(
                    1, 30000001, "Bot", observerTank, 6, 1,
                    new(180, 600), Human: false),
                new(
                    2, 30000002, "Enemy", 10000064, 6, 2,
                    new(600, 600)),
                new(
                    3, 30000003, "Ally", 10000077, 6, 1,
                    new(210, 600))
            ];

            var world = new SourceBattleArena(
                new(definition),
                data,
                actors,
                1000,
                actor => new Probe(actor),
                () => .5,
                arena => new SourcePkController(arena));

            world.Advance(4000);
            return world;
        }

        var world = World();
        var sensor = new SourcePvpBotPerception(world, 1);
        var first = sensor.Capture();
        var enemy = world.Actor(2)!;

        check(
            first.Targets.Count == 1 &&
            first.Targets[0].Id == 2 &&
            first.Targets[0].Velocity == new MapPoint(0, 0),
            "bot perception: first sample sees only enemy with zero velocity");

        check(
            first.Targets[0].HpRatio == 1 &&
            first.CapturedAt == world.Now &&
            first.Observer == world.Actor(1)!.Life,
            "bot perception: snapshot contains source HP and observer life");

        world.Advance(world.Now + 100);
        enemy.Position = new(640, 600);

        var second = sensor.Capture();

        check(
            second.Targets[0].Velocity == new MapPoint(400, 0),
            "bot perception: estimates velocity from consecutive samples");

        world.Advance(world.Now + 1);
        enemy.Position = new(1000, 600);

        check(
            sensor.Capture().Targets[0].Velocity == new MapPoint(400, 0),
            "bot perception: large displacement clamps estimated velocity");

        check(
            first.Targets[0].Position == new MapPoint(600, 600),
            "bot perception: old snapshot does not follow live actor position");

        check(
            Rejects<NotSupportedException>(() =>
                ((IList<SourcePvpBotTargetObservation>)first.Targets).Clear()),
            "bot perception: published target collection is read-only");

        enemy.Hidden = true;

        check(
            sensor.Capture().Targets.Count == 0,
            "bot perception: untargetable enemy is not observed");

        enemy.Hidden = false;
        enemy.Position = new(620, 600);
        world.Advance(world.Now + 100);

        check(
            sensor.Capture().Targets[0].Velocity == new MapPoint(0, 0),
            "bot perception: reappearing target has no stale velocity");

        sensor.Reset();

        check(
            sensor.Capture().Targets[0].Velocity == new MapPoint(0, 0),
            "bot perception: explicit reset discards observation history");

        var sharedWorld = World();
        sharedWorld.Actor(2)!.Position = new(1900, 600);
        sharedWorld.Actor(3)!.Position = new(1200, 600);

        var shared = new SourcePvpBotPerception(sharedWorld, 1);

        check(
            shared.Capture().Targets.Any(target => target.Id == 2),
            "bot perception: allied tank shares legitimate target vision");

        sharedWorld.Actor(3)!.InRoom = false;

        check(
            shared.Capture().Targets.Count == 0,
            "bot perception: dead or absent ally cannot share vision");

        var wallWorld = World(walls: new[]
        {
            new MapRectangle(400, 300, 430, 900)
        });

        check(
            new SourcePvpBotPerception(wallWorld, 1)
                .Capture().Targets.Count == 0,
            "bot perception: wall blocks target vision");

        var marksWorld = World();
        var marksSensor = new SourcePvpBotPerception(marksWorld, 1);
        var markedEnemy = marksWorld.Actor(2)!;

        marksWorld.Actor(3)!.Buff(
            351112, marksWorld.Now, markedEnemy);

        check(
            !marksSensor.Capture().Targets.Single().ZoroMark,
            "bot perception: allied Zoro mark is not the bot's own mark");

        marksWorld.Actor(1)!.Buff(
            351112, marksWorld.Now, markedEnemy);

        check(
            marksSensor.Capture().Targets.Single().ZoroMark,
            "bot perception: records own Zoro mark");

        var ichigoWorld = World(observerTank: 10000064);
        var ichigo = ichigoWorld.Actor(1)!;
        var ichigoEnemy = ichigoWorld.Actor(2)!;

        ichigo.Buff(339210, ichigoWorld.Now, ichigoEnemy);
        ichigo.Buff(339315, ichigoWorld.Now, ichigoEnemy);

        var ichigoTarget = new SourcePvpBotPerception(ichigoWorld, 1)
            .Capture().Targets.Single();

        check(
            ichigoTarget.IchigoMark &&
            ichigoTarget.Airborne &&
            ichigoTarget.IsTank,
            "bot perception: records own Ichigo mark and source airborne buff");

        var bulletWorld = World();
        var shooter = bulletWorld.Actor(2)!;
        var bot = bulletWorld.Actor(1)!;

        var near = bulletWorld.Shoot(
            shooter, 351100, shooter.Position,
            bot.Position, 100, "physical")
            ?? throw new Exception("Missing near projectile fixture.");

        var far = bulletWorld.Shoot(
            shooter, 351100, new(1800, 600),
            bot.Position, 100, "physical")
            ?? throw new Exception("Missing far projectile fixture.");

        var friendly = bulletWorld.Shoot(
            bot, 351100, bot.Position,
            shooter.Position, 100, "physical")
            ?? throw new Exception("Missing friendly projectile fixture.");

        bulletWorld.Advance(bulletWorld.Now + 10);

        var bullets = new SourcePvpBotPerception(bulletWorld, 1)
            .Capture().Bullets;

        check(
            bullets.Any(shot => shot.Id == near.Id) &&
            bullets.All(shot => shot.Id != far.Id && shot.Id != friendly.Id),
            "bot perception: samples nearby enemy bullets only");

        var nearSample = bullets.Single(shot => shot.Id == near.Id);

        check(
            nearSample.Position.X < 600 &&
            nearSample.Velocity.X < 0,
            "bot perception: nonhoming bullet uses current path position");

        var homing = bulletWorld.Shoot(
            shooter, 351100, shooter.Position,
            bot.Position, 100, "physical", target: bot)
            ?? throw new Exception("Missing homing projectile fixture.");

        homing.Path = homing.Path with { Position = new(450, 620) };

        var homingSample = new SourcePvpBotPerception(bulletWorld, 1)
            .Capture().Bullets.Single(shot => shot.Id == homing.Id);

        check(
            homingSample.Position == new MapPoint(450, 620),
            "bot perception: homing bullet uses committed projectile position");

        var blockedShot = wallWorld.Shoot(
            wallWorld.Actor(2)!, 351100, new(600, 600),
            new(180, 600), 100, "physical")
            ?? throw new Exception("Missing blocked projectile fixture.");

        check(
            new SourcePvpBotPerception(wallWorld, 1)
                .Capture().Bullets.All(shot => shot.Id != blockedShot.Id),
            "bot perception: wall blocks bullet observation");

        check(
            Rejects<NotSupportedException>(() =>
            {
                _ = new SourcePvpBotPerception(world, 2);
            }),
            "bot perception: sensor cannot bind to a human as a bot");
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