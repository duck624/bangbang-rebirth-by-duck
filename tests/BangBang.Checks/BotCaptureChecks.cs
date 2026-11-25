using BangBang.Domain;
using BangBang.Infrastructure;

static class BotCaptureChecks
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

        SourceBattleArena World(bool humanHolder = false)
        {
            var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
            {
                [1] = new[] { new MapPoint(180, 600) },
                [2] = new[] { new MapPoint(1200, 600) }
            };

            SourceFlagDefinition[] flags =
            [
                new(0, new(600, 600), 0, 0, 2000, 25)
            ];

            var map = new SourceBattleMap(new(
                7, 1800, 1200, new(36, 36, 1764, 1164),
                [], [], [], spawns, spawns,
                new([], flags, [], [])));

            SourceActorInfo[] actors =
            [
                new(
                    1, 30000001, "Bot", 10000077, 6, 1,
                    spawns[1][0], Human: false),
                new(
                    2, 30000002, "Human", 10000064, 6,
                    humanHolder ? 1 : 2,
                    humanHolder ? new(600, 600) : spawns[2][0])
            ];

            var world = new SourceBattleArena(
                map, data, actors, 1000,
                SourceKitRegistry.Create,
                () => .5,
                arena => new SourcePkController(arena, flags));

            world.Advance(4000);
            world.Drain();
            return world;
        }

        SourcePvpBotTargetObservation Seen(
            int id, MapPoint position, double hp = 1) =>
            new(
                id, 0, position, new(0, 0), hp, 1000, 3750,
                false, false, true, false, false, false);

        var world = World();
        var actor = world.Actor(1)!;

        var plan = SourcePvpBotCaptureObjective.Goal(
            world, actor, []);

        check(
            plan == new SourcePvpBotCapturePlan(
                "flag_hold", new(600, 600)),
            "bot capture: solo bot holds center without live enemy lookup");

        var pressure = SourcePvpBotCaptureObjective.Goal(
            world, actor, [Seen(2, new(600, 600))]);

        check(
            pressure == new SourcePvpBotCapturePlan(
                "flag_hold", new(552, 600)),
            "bot capture: delayed enemy selects source holder slot");

        actor.StopAt(new(539, 600), world.Now);

        var inward = SourcePvpBotCaptureObjective.Goal(
            world, actor, [Seen(2, new(600, 600))]);

        check(
            inward?.Position == new MapPoint(600, 600),
            "bot capture: waypoint tolerance cannot strand holder outside radius");

        var allied = World(humanHolder: true);

        var cover = SourcePvpBotCaptureObjective.Goal(
            allied, allied.Actor(1)!, []);

        check(
            cover?.Kind == "flag_cover" &&
            SourceBattleMap.Distance(
                cover.Position, new(360, 600)) < .00001,
            "bot capture: human on flag frees bot to cover approach");

        SourcePvpBotTargetObservation[] targets =
        [
            Seen(3, new(100, 0), 1),
            Seen(4, new(200, 0), .5)
        ];

        check(
            SourcePvpBotTargeting.SelectRobo(
                new(0, 0), targets).Target?.Id == 3 &&
            SourcePvpBotTargeting.SelectRobo(
                new(0, 0), targets,
                objective: new(1000, 0)).Target?.Id == 4,
            "bot capture: target score includes objective-distance factor");

        var nav = new SourceNpcNavigation(world.Map);
        var brain = new SourcePvpRoboStrategy(
            world, actor.Id, nav,
            (lo, hi) => (lo + hi) / 2,
            (mean, _) => mean);

        SourcePvpBotDecisionContext Context() =>
            new(
                actor.Life,
                world.Now,
                new SourcePvpBotKitBridge(
                    world, actor.Id).Capture(actor.Life),
                new SourcePvpBotPerception(
                    world, actor.Id).Capture());

        actor.StopAt(new(600, 600), world.Now);
        world.Actor(2)!.StopAt(new(900, 600), world.Now);

        var intent = brain.Decide(Context());

        check(
            intent.Goal == new MapPoint(600, 600),
            "bot capture: visible target does not replace holder destination");

        // Không có hỏa lực đối phương: kiểm giữ điểm và ghi điểm.
        var quiet = World();
        quiet.Actor(2)!.StopAt(new(1600, 1000), quiet.Now);

        var quietNav = new SourceNpcNavigation(quiet.Map);
        var quietBrain = new SourcePvpRoboStrategy(
            quiet, 1, quietNav,
            (lo, hi) => (lo + hi) / 2,
            (mean, _) => mean);

        var quietBot = new SourcePvpBotRuntime(
            quiet, 1, quietNav, quietBrain,
            (lo, hi) => (lo + hi) / 2);

        for (long now = 4050; now <= 19000; now += 50)
        {
            quiet.Advance(now);
            quietBot.Tick();
            quiet.Drain();
        }

        check(
            ((SourcePkController)quiet.Match!).Score(1) > 0,
            "bot capture: runtime holds uncontested point and scores");

        quietBot.Stop();

        foreach (int mapId in new[] { 7, 37 })
            foreach (int tank in new[] { 10000077, 10000064 })
            {
                var definition = maps.Get(mapId);
                SourcePvpBotMapScope.Require(new(definition));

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

                // Tách ca tìm đường khỏi giao tranh.
                // Bot không được biết vị trí người đang ẩn.
                arena.Actor(2)!.Hidden = true;

                var navigation = new SourceNpcNavigation(arena.Map);
                var strategy = new SourcePvpRoboStrategy(
                    arena, 1, navigation,
                    (lo, hi) => (lo + hi) / 2,
                    (mean, _) => mean);

                var runtime = new SourcePvpBotRuntime(
                    arena, 1, navigation, strategy,
                    (lo, hi) => (lo + hi) / 2);

                bool reached = false;

                for (long now = 1050; now <= 61000 && !reached; now += 50)
                {
                    arena.Advance(now);
                    runtime.Tick();

                    reached = SourceBattleMap.Distance(
                        arena.Actor(1)!.PositionAt(now),
                        definition.Script!.Flags[0].Position) <= 60;

                    arena.Drain();
                }

                check(
                    reached,
                    $"bot capture {mapId}/{tank}: authored navigation reaches capture radius");

                runtime.Stop();
            }
    }
}