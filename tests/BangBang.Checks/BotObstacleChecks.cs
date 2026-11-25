using BangBang.Domain;

static class BotObstacleChecks
{
    private static readonly MapRectangle Rectangle =
        new(348, 300, 372, 396);

    private static readonly MapRectangle PreviouslyRemoved =
        new(276, 300, 288, 396);

    private static SourcePvpBotSkillSelf Self() =>
        new(
            5, 1, 10000077,
            new(300, 348),
            1, 100, 336,
            new HashSet<int>());

    private static SourcePvpBotWalkDecision Blocked() =>
        new(
            SourcePvpBotWalkKind.Stop,
            8,
            new(300, 348),
            new(300, 348),
            new(324, 348));

    private static SourcePvpBotTargetObservation Row(
        int id = 100,
        int generation = 0) =>
        new(
            id,
            generation,
            new(360, 348),
            new(0, 0),
            1,
            1000,
            1000,
            false,
            true,
            false,
            false,
            false,
            false,
            Barrier: true,
            Rectangle: Rectangle);

    private static SourcePvpBotObstacleState Live(
        int id = 100,
        int generation = 0,
        int camp = 0,
        bool alive = true,
        int type = 1) =>
        new(
            new(id, generation),
            camp,
            alive,
            new SourceMapNpc(
                id,
                2000,
                new(360, 348),
                camp,
                1000,
                type,
                Rectangle));

    private static SourceBattleMap Map(
        IReadOnlyList<MapRectangle>? walls = null,
        IReadOnlyList<MapRectangle>? movement = null,
        IReadOnlyList<MapRectangle>? objects = null)
    {
        walls ??= new[] { Rectangle };
        movement ??= walls;
        objects ??= movement;

        var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
        {
            [1] = new[] { new MapPoint(300, 348) },
            [2] = new[] { new MapPoint(1100, 348) }
        };

        return new(new SourceMapDefinition(
            19,
            1440,
            936,
            new(36, 36, 1404, 900),
            walls,
            movement,
            objects,
            spawns,
            spawns));
    }

    private static SourcePvpBotRouteBlockerHint? Find(
        SourceBattleMap map,
        IReadOnlyList<SourcePvpBotTargetObservation>? rows = null,
        IReadOnlyList<SourcePvpBotObstacleState>? actors = null,
        IReadOnlyList<MapRectangle>? water = null,
        SourcePvpBotWalkDecision? walk = null)
    {
        rows ??= new[] { Row() };
        actors ??= new[] { Live() };

        var current = actors.ToDictionary(actor => actor.Life.ObjectId);
        var probe = new SourcePvpBotObstacleProbe(map);

        return probe.Find(
            Self(),
            walk ?? Blocked(),
            rows,
            id => current.GetValueOrDefault(id),
            water);
    }

    public static void Run(Action<bool, string> check)
    {
        var map = Map();
        var wallsBefore = map.Walls.ToArray();
        var movementBefore = map.MovementWalls.ToArray();
        var step = new MapPoint(324, 348);

        check(
            map.WalkEnd(Self().Position, step) != step,
            "bot obstacle: fixture really blocks native forward step");

        var hint = Find(map);

        check(
            hint is not null &&
            hint.Target == new ActorLife(100, 0) &&
            hint.Origin == Self().Position,
            "bot obstacle: observed ordinary object proves blocked step");

        check(
            map.Walls.SequenceEqual(wallsBefore) &&
            map.MovementWalls.SequenceEqual(movementBefore) &&
            map.WalkEnd(Self().Position, step) != step,
            "bot obstacle: hypothetical probe cannot modify real geometry");

        check(
            Find(
                Map(),
                rows: Array.Empty<SourcePvpBotTargetObservation>()) is null,
            "bot obstacle: unseen object cannot produce hint");

        check(
            Find(
                Map(),
                actors: Array.Empty<SourcePvpBotObstacleState>()) is null,
            "bot obstacle: missing live actor cannot produce hint");

        check(
            Find(Map(), actors: new[] { Live(alive: false) }) is null,
            "bot obstacle: dead object cannot produce hint");

        check(
            Find(Map(), actors: new[] { Live(generation: 1) }) is null,
            "bot obstacle: stale observed generation cannot produce hint");

        check(
            Find(Map(), actors: new[] { Live(camp: 1) }) is null,
            "bot obstacle: friendly object cannot produce hint");

        check(
            Find(Map(), actors: new[] { Live(type: 6) }) is null,
            "bot obstacle: repair box cannot be treated as ordinary cover");

        check(
            Find(
                Map(),
                rows: new[] { Row() with { Barrier = false } }) is null,
            "bot obstacle: non-barrier observation cannot produce hint");

        check(
            Find(
                Map(),
                walk: Blocked() with { BlockedAt = null }) is null,
            "bot obstacle: scenery visibility alone is not blockage proof");

        check(
            Find(
                Map(),
                walk: Blocked() with
                {
                    Kind = SourcePvpBotWalkKind.Move
                }) is null,
            "bot obstacle: successful move cannot be used as failed step");

        check(
            Find(
                Map(),
                walk: Blocked() with { Start = new(276, 348) }) is null,
            "bot obstacle: stale walk start cannot produce hint");

        check(
            Find(
                Map(),
                water: new[]
                {
                    new MapRectangle(312, 320, 324, 376)
                }) is null,
            "bot obstacle: water still blocking step prevents hint");

        // Một bản sao là terrain, một bản sao là vật thể.
        // Bỏ vật thể phải giữ nguyên terrain trùng hình chữ nhật.
        check(
            Find(Map(
                walls: new[] { Rectangle, Rectangle },
                movement: new[] { Rectangle, Rectangle },
                objects: new[] { Rectangle })) is null,
            "bot obstacle: overlapping immutable terrain survives probe");

        // Hai vật thể trùng nhau nhưng chỉ quan sát một.
        // Không được xóa luôn vật thể chưa được chứng minh.
        check(
            Find(Map(
                walls: new[] { Rectangle, Rectangle })) is null,
            "bot obstacle: unremoved duplicate object still blocks step");

        var duplicates = Find(
            Map(walls: new[] { Rectangle, Rectangle }),
            rows: new[] { Row(101), Row(100) },
            actors: new[] { Live(101), Live(100) });

        check(
            duplicates?.Target == new ActorLife(100, 0),
            "bot obstacle: duplicate removal counts and ID tie order match source");

        check(
            Find(Map(
                walls: new[]
                {
                    Rectangle,
                    new MapRectangle(316, 330, 320, 366)
                },
                movement: new[] { Rectangle },
                objects: new[] { Rectangle })) is null,
            "bot obstacle: bullet occluder prevents acquiring hidden cover");

        var changedMap = Map(
            walls: new[] { PreviouslyRemoved, Rectangle });

        changedMap.RemoveObjects(new[] { PreviouslyRemoved });

        var cachedProbe = new SourcePvpBotObstacleProbe(changedMap);

        SourcePvpBotObstacleState? Resolve(int id) =>
            id == 100 ? Live() : null;

        var afterRemoval = cachedProbe.Find(
            Self(), Blocked(), new[] { Row() }, Resolve);

        check(
            afterRemoval?.Target == new ActorLife(100, 0),
            "bot obstacle: hypothetical map preserves earlier object removals");

        // Khôi phục hình học gốc để kiểm cache không giữ bản đồ giả định cũ.
        changedMap.RemoveObjects(Array.Empty<MapRectangle>());

        check(
            cachedProbe.Find(
                Self(), Blocked(), new[] { Row() }, Resolve) is null,
            "bot obstacle: geometry change invalidates hypothetical map cache");

        cachedProbe.Reset();

        check(
            cachedProbe.Find(
                Self(), Blocked(), new[] { Row() }, Resolve) is null,
            "bot obstacle: reset cannot restore stale blockage proof");

        var withoutHint = SourcePvpBotTargeting.SelectRobo(
            Self().Position,
            new[] { Row() });

        var withHint = SourcePvpBotTargeting.SelectRobo(
            Self().Position,
            new[] { Row() },
            routeBlocker: hint);

        check(
            withoutHint.Target is null &&
            withHint.Target?.Id == 100,
            "bot obstacle: targeting requires proven hint before selecting scenery");
    }
}