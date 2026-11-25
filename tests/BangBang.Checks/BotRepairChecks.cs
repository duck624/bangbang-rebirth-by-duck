using BangBang.Domain;

static class BotRepairChecks
{
    private static SourcePvpBotRepairBox Box(
        int id = 100,
        int camp = 0,
        MapPoint? position = null,
        bool alive = true,
        bool busy = false)
    {
        var point = position ?? new MapPoint(348, 348);

        return new(
            id,
            camp,
            point,
            new(
                point.X - 24,
                point.Y - 24,
                point.X + 24,
                point.Y + 24),
            alive,
            busy);
    }

    private static SourcePvpBotTargetObservation Target(
        MapPoint position,
        bool objective = false) =>
        new(
            900,
            0,
            position,
            new(0, 0),
            .5,
            100,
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
            new[] { Box() },
            Array.Empty<SourcePvpBotRepairNeighbor>(),
            Array.Empty<SourcePvpBotRepairReservation>(),
            Array.Empty<SourcePvpBotTargetObservation>(),
            Array.Empty<MapRectangle>());

    private static SourceBattleMap World(
        IReadOnlyList<SourcePvpBotRepairBox> boxes,
        IReadOnlyList<MapRectangle>? extra = null)
    {
        // Các vật cản trong fixture đều là vật thể có thể bị gỡ.
        var walls = boxes
            .Where(box => box.Alive)
            .Select(box => box.Rectangle)
            .Concat(extra ?? Array.Empty<MapRectangle>())
            .ToArray();

        var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
        {
            [1] = new[] { new MapPoint(84, 348) },
            [2] = new[] { new MapPoint(636, 348) }
        };

        return new(new SourceMapDefinition(
            19,
            720,
            720,
            new(36, 36, 684, 684),
            walls,
            walls,
            walls,
            spawns,
            spawns));
    }

    private static SourcePvpBotRepairPlanner Planner(
        SourcePvpBotRepairContext context)
    {
        var map = World(context.Boxes);
        return new(map, new SourceNpcNavigation(map));
    }

    public static void Run(Action<bool, string> check)
    {
        var original = Context();

        void Expect(
            string name,
            SourcePvpBotRepairContext context,
            int? expectedBox,
            MapPoint? expectedGoal)
        {
            var plan = Planner(context).Find(context);

            check(
                expectedGoal is { } goal
                    ? plan is not null &&
                      plan.BoxId == expectedBox &&
                      plan.Goal == goal &&
                      plan.ForceRepath
                    : plan is null,
                $"bot repair: {name}");
        }

        // Các tọa độ này được đối chiếu bằng seek_repair/Navigation
        // và repair_contact lấy từ Python bằng AST.
        Expect(
            "normal contact point",
            original,
            100,
            new(276, 348));

        Expect(
            "busy box uses waiting point",
            original with { Boxes = new[] { Box(busy: true) } },
            100,
            new(180, 348));

        Expect(
            "live ally occupies nearest side",
            original with
            {
                Neighbors = new[]
                {
                    new SourcePvpBotRepairNeighbor(
                        6, 1, new(276, 348))
                }
            },
            100,
            new(348, 276));

        Expect(
            "NPC dead ally enemy and self do not reserve friend spacing",
            original with
            {
                Neighbors = new[]
                {
                    new SourcePvpBotRepairNeighbor(
                        6, 1, new(276, 348), IsNpc: true),
                    new SourcePvpBotRepairNeighbor(
                        7, 1, new(276, 348), Alive: false),
                    new SourcePvpBotRepairNeighbor(
                        8, 2, new(276, 348)),
                    new SourcePvpBotRepairNeighbor(
                        5, 1, new(276, 348))
                }
            },
            100,
            new(276, 348));

        Expect(
            "observed danger changes selected side",
            original with
            {
                Seen = new[] { Target(new(276, 348)) }
            },
            100,
            new(420, 348));

        Expect(
            "map objective does not add enemy danger",
            original with
            {
                Seen = new[] { Target(new(276, 348), objective: true) }
            },
            100,
            new(276, 348));

        Expect(
            "lower ID live allied reservation gets priority",
            original with
            {
                Reservations = new[]
                {
                    new SourcePvpBotRepairReservation(
                        3, 1, true, 100, 2000)
                }
            },
            100,
            new(180, 348));

        Expect(
            "reservation expires at exact check time",
            original with
            {
                Reservations = new[]
                {
                    new SourcePvpBotRepairReservation(
                        3, 1, true, 100, 1000)
                }
            },
            100,
            new(276, 348));

        Expect(
            "higher ID reservation does not take priority",
            original with
            {
                Reservations = new[]
                {
                    new SourcePvpBotRepairReservation(
                        9, 1, true, 100, 2000)
                }
            },
            100,
            new(276, 348));

        Expect(
            "dead or enemy reservation does not take priority",
            original with
            {
                Reservations = new[]
                {
                    new SourcePvpBotRepairReservation(
                        3, 1, false, 100, 2000),
                    new SourcePvpBotRepairReservation(
                        4, 2, true, 100, 2000)
                }
            },
            100,
            new(276, 348));

        Expect(
            "equal scores use box ID rather than input order",
            original with
            {
                Boxes = new[] { Box(101), Box(100) }
            },
            100,
            new(276, 348));

        Expect(
            "enemy repair box rejected",
            original with { Boxes = new[] { Box(camp: 2) } },
            null,
            null);

        Expect(
            "dead repair box rejected",
            original with { Boxes = new[] { Box(alive: false) } },
            null,
            null);

        Expect(
            "water blocks contact on nearest side",
            original with
            {
                Water = new[]
                {
                    new MapRectangle(300, 320, 312, 376)
                }
            },
            100,
            new(348, 276));

        Expect(
            "no usable point through enclosing water",
            original with
            {
                Water = new[]
                {
                    new MapRectangle(260, 260, 436, 436)
                }
            },
            null,
            null);

        var cache = Planner(original);
        var first = cache.Find(original);

        check(
            first is not null &&
            first.Goal == new MapPoint(276, 348) &&
            first.ForceRepath &&
            cache.CheckAt == 2000,
            "bot repair: successful scan schedules next scan in one second");

        var busy = original with
        {
            Boxes = new[] { Box(busy: true) }
        };

        var cached = cache.Find(busy with { Now = 1500 });

        check(
            cached is not null &&
            cached.Goal == new MapPoint(276, 348) &&
            !cached.ForceRepath &&
            cache.CheckAt == 2000,
            "bot repair: source cache retained between scans");

        var rescanned = cache.Find(busy with { Now = 2000 });

        check(
            rescanned is not null &&
            rescanned.Goal == new MapPoint(180, 348) &&
            rescanned.ForceRepath &&
            cache.CheckAt == 3000,
            "bot repair: rescan occurs at exact deadline");

        check(
            cache.Find(original with
            {
                Now = 2100,
                RepairReadyAt = 4000
            }) is null &&
            cache.CheckAt == 3000,
            "bot repair: personal repair cooldown blocks cached plan");

        check(
            cache.Find(original with
            {
                Now = 2200,
                Self = original.Self with
                {
                    Buffs = new HashSet<int> { 10 }
                }
            }) is null &&
            cache.CheckAt == 3000,
            "bot repair: active repair buff blocks cached plan");

        cache.Release();

        check(
            cache.BoxId is null &&
            cache.Goal is null &&
            cache.CheckAt == 3000 &&
            cache.Find(original with { Now = 2500 }) is null,
            "bot repair: release clears selection without resetting scan clock");

        cache.Reset();
        var restarted = cache.Find(original with { Now = 500 });

        check(
            restarted is not null &&
            restarted.ForceRepath &&
            cache.CheckAt == 1500,
            "bot repair: new life reset permits fresh scan");

        var missing = Planner(original);

        check(
            missing.Find(original with
            {
                Boxes = Array.Empty<SourcePvpBotRepairBox>()
            }) is null &&
            missing.CheckAt == 2000 &&
            missing.Find(original with { Now = 1500 }) is null &&
            missing.Find(original with { Now = 2000 }) is not null,
            "bot repair: failed scan also respects one-second interval");

        var observations = new List<SourcePvpBotTargetObservation>
        {
            Target(new(276, 348))
        };

        var observedContext = original with { Seen = observations };
        var copied = Planner(observedContext).Find(observedContext);
        observations.Clear();

        check(
            copied is not null &&
            copied.Threats.Count == 1 &&
            copied.Threats[0] == new MapPoint(276, 348),
            "bot repair: selected danger points are copied");

        var contactMap = World(original.Boxes);
        var box = original.Boxes[0];

        check(
            !SourcePvpBotRepairPlanner.CanContact(
                contactMap, box, new(264, 348), []) &&
            SourcePvpBotRepairPlanner.CanContact(
                contactMap, box, new(264.002, 348), []),
            "bot repair: contact keeps source 59.999 boundary");

        var divider = new MapRectangle(348, 0, 372, 720);

        var separated = original with
        {
            Self = original.Self with { Position = new(300, 348) },
            Boxes = new[]
            {
                Box(100, position: new(540, 348)),
                Box(101, position: new(180, 540))
            }
        };

        var dividedMap = World(separated.Boxes, new[] { divider });
        var navigation = new SourceNpcNavigation(dividedMap);
        var separatedPlanner = new SourcePvpBotRepairPlanner(
            dividedMap, navigation);

        var reachablePlan = separatedPlanner.Find(separated);

        check(
            reachablePlan is not null &&
            reachablePlan.BoxId == 101 &&
            reachablePlan.Goal == new MapPoint(180, 468),
            "bot repair: unreachable nearer option cannot beat reachable option");

        var source = navigation.Nearest(new(300, 348));

        check(
            source is not null &&
            !navigation.CanReachCell(source.Value, new(468, 348)),
            "bot repair: divider separates navigation components");

        dividedMap.RemoveObjects(new[] { divider });

        check(
            source is not null &&
            navigation.CanReachCell(source.Value, new(468, 348)),
            "bot repair: removed obstacle invalidates component cache");

        var reopened = separatedPlanner.Find(
            separated with { Now = 2000 });

        check(
            reopened is not null &&
            reopened.BoxId == 100 &&
            reopened.Goal == new MapPoint(468, 348),
            "bot repair: rescan can use newly reachable repair point");
    }
}