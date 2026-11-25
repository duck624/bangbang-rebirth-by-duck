using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotEscortSurvivalChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(
            Path.Combine(root, "content/templates"));
        var data = new SourceCombatData(tables);
        var builds = new FrozenBuildRules(
            tables, new CrystalRules(tables), new HelperRules(tables));
        var maps = new SourceMaps(
            Path.Combine(root, "client/reference/battle-maps-source.json"),
            tables);

        OwnedTank Tank(int id) => new()
        {
            Uuid = "es-" + id,
            TankId = id,
            Level = 6,
            ExternalId = SourceRules.Require(
                tables, "TankUpTemplate_table",
                ("nTankId", id), ("nLevel", 6)).Int("nExternal")
        };

        // 1. Map 70 (Hộ Tống Bom): chia đội hình escort/intercept và lọc mục tiêu gần xe bom.
        {
            var def70 = maps.Get(70);
            SourceActorInfo[] actors =
            [
                new(1, 30000001, "Bot1", 10000077, 6, 1, def70.Spawns[1][0], Human: false),
                new(2, 30000002, "Bot2", 10000064, 6, 1, def70.Spawns[1][1], Human: false),
                new(3, 30000003, "Bot3", 10000077, 6, 1, def70.Spawns[1][2], Human: false),
                new(4, 30000004, "Enemy", 10000064, 6, 2, def70.Spawns[2][0])
            ];

            var arena = new SourceBattleArena(
                new(def70), data, actors, 1000,
                SourceKitRegistry.Create, () => .5,
                value => new SourcePkController(
                    value, def70.Script!.Flags, def70.Script.Portals,
                    installObjects: true));

            arena.Advance(4500);
            arena.Drain();

            var nav = new SourceNpcNavigation(arena.Map);
            var plans = new[] { 1, 2, 3 }
                .Select(id => SourcePvpBotEscortObjective.Goal(
                    arena, arena.Actor(id)!, [], nav))
                .ToArray();

            check(
                plans.Count(p => p?.Kind == "bomb_escort") == 2 &&
                plans.Count(p => p?.Kind == "bomb_intercept") == 1,
                "bot escort: 3 bots without opposition split 2 bomb_escort and 1 bomb_intercept");

            var bot1 = arena.Actor(1)!;
            var botPos = bot1.PositionAt(arena.Now);
            var objective = plans[0]!;

            var farTank = new SourcePvpBotTargetObservation(
                4, 0, new(botPos.X + 800, botPos.Y), new(0, 0), 1, 1000, arena.Now,
                false, false, true, false, false, false);
            var cartTarget = new SourcePvpBotTargetObservation(
                99, 0, new(botPos.X + 200, botPos.Y), new(0, 0), 1, 7500, arena.Now,
                false, true, false, false, false, false, BombCart: true);

            var onlyCart = SourcePvpBotEscortObjective.Targets(
                bot1, [farTank, cartTarget], [farTank], objective);

            check(
                onlyCart.Count == 1 && onlyCart[0].BombCart,
                "bot escort: ignores distant tank and targets visible bomb cart");

            var closeTank = farTank with { Position = new(botPos.X + 200, botPos.Y) };
            var preferTank = SourcePvpBotEscortObjective.Targets(
                bot1, [closeTank, cartTarget], [closeTank], objective);

            check(
                preferTank.Count == 1 && preferTank[0].Id == 4,
                "bot escort: prioritizes close enemy tank over bomb cart");
        }

        // 2. Map 30 (Sinh Tồn Mỏ): survival_goal và constrain_goal khi sụp mỏ.
        {
            var def30 = maps.Get(30);
            SourceActorInfo[] actors =
            [
                new(1, 30000001, "Bot1", 10000077, 6, 1, def30.Spawns[1][0], Human: false),
                new(2, 30000002, "Enemy", 10000064, 6, 2, def30.Spawns[2][0])
            ];

            var arena = new SourceBattleArena(
                new(def30), data, actors, 1000,
                SourceKitRegistry.Create, () => .5,
                value => new SourcePkController(
                    value, def30.Script!.Flags, def30.Script.Portals,
                    installObjects: true));

            var pk = (SourcePkController)arena.Match!;
            var bot1 = arena.Actor(1)!;
            var goal = SourcePvpBotSurvivalObjective.Goal(arena, bot1);

            check(
                goal is { Kind: "survive" } &&
                SourceBattleMap.Distance(goal.Position, pk.Survival!.SafeCenter) <= 135d,
                "bot survival 30: survival_goal anchors inside safe zone");

            arena.Advance(pk.Survival!.CollapseAt - 4000);
            arena.Drain();

            var dummyTank = new SourcePvpBotTargetObservation(
                2, 0, new(100, 100), new(0, 0), 1, 1000, arena.Now,
                false, false, true, false, false, false);

            var constrained = SourcePvpBotSurvivalObjective.ConstrainGoal(
                arena, bot1, new(100, 100), [dummyTank]);

            check(
                SourceBattleMap.Distance(constrained, pk.Survival.SafeCenter) <= 205d,
                "bot survival 30: constrain_goal pulls goal back inside collapsing safe zone");
        }

        // 3. Map 40 (Sinh Tồn Thành Phố): giới hạn tầm nhìn 600px và né địa hỏa.
        {
            var openA = new MapPoint(1092, 840);
            var openNear = new MapPoint(1092 + 500, 840);
            var openFar = new MapPoint(1092 + 700, 840);

            var openSpawns = new Dictionary<int, IReadOnlyList<MapPoint>>
            {
                [1] = [openA],
                [2] = [openFar]
            };

            var openDef40 = new SourceMapDefinition(
                40, 2400, 1600, new(36, 36, 2364, 1564),
                [], [], [], openSpawns, openSpawns,
                new([], [], [], []));

            SourceActorInfo[] actors =
            [
                new(1, 30000001, "Bot40", 10000077, 6, 1, openA, Human: false),
                new(2, 30000002, "Enemy40", 10000064, 6, 2, openFar)
            ];

            var openArena = new SourceBattleArena(
                new(openDef40), data, actors, 1000,
                SourceKitRegistry.Create, () => .5,
                value => new SourcePkController(value, [], [], installObjects: true));

            openArena.Advance(4500);
            openArena.Drain();

            var perception = new SourcePvpBotPerception(openArena, 1);
            var farFrame = perception.Capture();

            openArena.Actor(2)!.StopAt(openNear, openArena.Now);
            var nearFrame = perception.Capture();

            check(
                farFrame.Targets.All(t => t.Id != 2) &&
                nearFrame.Targets.Any(t => t.Id == 2),
                "bot survival 40: perception enforces 600px sight cap");

            var def40 = maps.Get(40);
            var arena = new SourceBattleArena(
                new(def40), data, actors, 1000,
                SourceKitRegistry.Create, () => .5,
                value => new SourcePkController(
                    value, def40.Script!.Flags, def40.Script.Portals,
                    installObjects: true));

            arena.Advance(4500);
            arena.Drain();

            var vent = new SourcePvpBotVentObservation(
                new(openA.X + 40, openA.Y), arena.Now, arena.Now + 5000);

            var evade = SourcePvpBotSurvivalObjective.EvadeVents(
                arena,
                openA,
                openA,
                [vent],
                arena.Now,
                (start, end) => arena.Map.WalkEnd(start, end) == end);

            check(
                evade is { ForceRepath: true } &&
                SourceBattleMap.Distance(evade.Goal, vent.Position) >= 160d,
                "bot survival 40: vent hazard triggers repath outside 160px radius");
        }

        // 4. BO3 Sinh Tồn: chuyển vòng ResetRound vẫn tái gắn bot và chạy tiếp ở vòng 2.
        {
            const long hostId = 30000091;
            const long botId = 88900091;
            var owned = Tank(10000077);
            var state = new PlayerState
            {
                Name = "Survival host",
                SelectedTankId = owned.TankId,
                Tanks = [owned]
            };
            state.Bag(10);

            var profiles = new Dictionary<long, PlayerProfileSnapshot>
            {
                [hostId] = new(hostId, "survival_host", state)
            };

            var room = new MatchRoom(654470, "Survival BO3", 30, 3, 2, hostId);
            room.Add(new(hostId, state.Name, 0, owned, 1), 1);
            room.Add(new(botId, "Bot", 0, Tank(10000064), 2, Bot: true), 2);
            NativeBattleSession.Preflight(room);

            var session = new NativeBattleSession(
                room, profiles, maps, data, builds, 1000);
            session.Loaded(hostId, 0, 100);
            session.Enter(hostId, 1000);

            var world = session.World!;
            var round1Map = world.Map;
            long round1Deadline = world.Match!.Deadline;

            // Kết thúc vòng 1 bằng hết giờ (hòa vòng) và vượt qua 5 giây chờ sang vòng 2.
            session.Advance(round1Deadline);
            world.Drain();
            session.Advance(round1Deadline + 5000);
            world.Drain();

            var round2Map = world.Map;
            var round2Bot = world.Actors.Single(a =>
                !a.Info.Human && a.Info.Summon is null);
            var round2Start = round2Bot.PositionAt(world.Now);
            bool movedInRound2 = false;

            long round2Intro = ((SourcePkController)world.Match!).IntroUntil;

            for (long now = round2Intro; now <= round2Intro + 8000; now += 50)
            {
                session.Advance(now);
                movedInRound2 |= round2Bot.PositionAt(world.Now) != round2Start;
                world.Drain();
            }

            check(
                !ReferenceEquals(round1Map, round2Map) && movedInRound2,
                "bot survival BO3: round reset rebinds bot runtime and moves in round 2");

            session.Stop();
        }

        // 5. Smoke 3 map thật (70, 30, 40) với cả Zoro và Ichigo.
        foreach (int mapId in new[] { 70, 30, 40 })
            foreach (int tank in new[] { 10000077, 10000064 })
            {
                const long hostId = 30000092;
                const long botId = 88900092;
                var owned = Tank(10000077);
                var state = new PlayerState
                {
                    Name = "Escort/Survival host",
                    SelectedTankId = owned.TankId,
                    Tanks = [owned]
                };
                state.Bag(10);

                var profiles = new Dictionary<long, PlayerProfileSnapshot>
                {
                    [hostId] = new(hostId, "es_host", state)
                };

                var room = new MatchRoom(
                    654500 + mapId, $"Bot map {mapId}", mapId, 3, 2, hostId);
                room.Add(new(hostId, state.Name, 0, owned, 1), 1);
                room.Add(new(botId, "Bot", 0, Tank(tank), 2, Bot: true), 2);
                NativeBattleSession.Preflight(room);

                var session = new NativeBattleSession(
                    room, profiles, maps, data, builds, 1000);
                session.Loaded(hostId, 0, 100);
                session.Enter(hostId, 1000);

                var world = session.World!;
                var botActor = world.Actors.Single(a =>
                    !a.Info.Human && a.Info.Summon is null);
                var start = botActor.PositionAt(world.Now);
                bool moved = false;

                for (long now = 1050; now <= 16000; now += 50)
                {
                    session.Advance(now);
                    moved |= botActor.PositionAt(world.Now) != start;
                    world.Drain();
                }

                check(
                    moved && world.Now == 16000,
                    $"bot escort/survival {mapId}/{tank}: authored map moves cleanly");

                session.Stop();
            }
    }
}