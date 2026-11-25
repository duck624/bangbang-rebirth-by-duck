using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotBaseModeChecks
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

        // 1. Kiểm base_mode.goal & targets trên map 12 thật:
        // phòng thủ nhà chính khi địch < 660 px; bỏ qua trụ bị khóa; ưu tiên đẩy trụ mở khóa; không đuổi tank xa.
        {
            var def12 = maps.Get(12);
            SourcePvpBotMapScope.Require(new(def12));

            SourceActorInfo[] actors =
            [
                new(1, 30000001, "Bot", 10000077, 6, 1, def12.Spawns[1][0], Human: false),
                new(2, 30000002, "Human", 10000064, 6, 2, def12.Spawns[2][0])
            ];

            var arena = new SourceBattleArena(
                new(def12), data, actors, 1000,
                SourceKitRegistry.Create,
                () => .5,
                value => new SourcePkController(
                    value,
                    def12.Script!.Flags,
                    def12.Script.Portals,
                    installObjects: true));

            arena.Advance(4100);
            arena.Drain();

            var home = arena.Actors.Single(a =>
                a.Info.MapNpc?.Base == true && a.Camp == 1);
            var enemyHome = arena.Actors.Single(a =>
                a.Info.MapNpc?.Base == true && a.Camp == 2);
            var objects = ((SourcePkController)arena.Match!).Objects!;

            var nav = new SourceNpcNavigation(arena.Map);
            var firing = new SourcePvpBotFiringPosition(arena.Map, nav);
            var bot = arena.Actor(1)!;

            // Khi có địch quan sát được áp sát nhà chính (< 660 px) => chuyển sang base_defend.
            var homeThreat = new SourcePvpBotTargetObservation(
                2, 0, new(home.Position.X + 200, home.Position.Y), new(0, 0),
                1, 1000, arena.Now, false, false, true, false, false, false);

            var defendPlan = SourcePvpBotBaseObjective.Goal(
                arena, bot, [homeThreat], firing, 336);

            check(
                defendPlan?.Kind == "base_defend" &&
                defendPlan.Position == homeThreat.Position,
                "bot base: defends home base when observed enemy approaches within 660px");

            // Khi không có đe dọa nhà chính => đẩy trụ/công trình đã mở khóa (không chọn nhà chính khi đang bị khóa).
            var pushPlan = SourcePvpBotBaseObjective.Goal(
                arena, bot, [], firing, 336);

            check(
                pushPlan is not null &&
                pushPlan.Kind is "base_push" or "clear_path" &&
                (!objects.IsLocked(enemyHome.Info.MapNpc!) ||
                 pushPlan.SiegeTargetId != enemyHome.Id),
                "bot base: pushes unlocked enemy structure and skips locked base");

            // Bộ lọc targets: không đuổi tank địch ở xa (> 360px), ưu tiên công trình siegeTargetId.
            var botPos = bot.PositionAt(arena.Now);
            var farTank = new SourcePvpBotTargetObservation(
                2, 0, new(botPos.X + 700, botPos.Y), new(0, 0),
                1, 1000, arena.Now, false, false, true, false, false, false);
            var siegeTower = new SourcePvpBotTargetObservation(
                999, 0, new(botPos.X + 300, botPos.Y), new(0, 0),
                1, 1000, arena.Now, false, true, false, false, false, false,
                Structure: true);

            var chosen = SourcePvpBotBaseObjective.Targets(
                arena, bot, [farTank, siegeTower], [farTank],
                new("base_push", siegeTower.Position), 999);

            check(
                chosen.Count == 1 && chosen[0].Id == 999,
                "bot base: targets siege structure instead of chasing distant enemy tank");

            // Khi tank địch áp sát <= 360px => chuyển sang đánh tank địch ngay.
            var closeTank = farTank with { Position = new(botPos.X + 250, botPos.Y) };

            var closeChosen = SourcePvpBotBaseObjective.Targets(
                arena, bot, [closeTank, siegeTower], [closeTank],
                new("base_push", siegeTower.Position), 999);

            check(
                closeChosen.Count == 1 && closeChosen[0].Id == 2,
                "bot base: engages close enemy tank within 360px before siege structure");
        }

        // 2. Kiểm Preflight và chạy thực địa hình cả 4 map Base (12, 14, 50, 169) cho Zoro và Ichigo.
        foreach (int mapId in new[] { 12, 14, 50, 169 })
            foreach (int tank in new[] { 10000077, 10000064 })
            {
                var definition = maps.Get(mapId);
                SourcePvpBotMapScope.Require(new(definition));

                var owned = new OwnedTank
                {
                    Uuid = $"base-host-{mapId}-{tank}",
                    TankId = 10000077,
                    Level = 6,
                    ExternalId = SourceRules.Require(
                        tables, "TankUpTemplate_table",
                        ("nTankId", 10000077), ("nLevel", 6)).Int("nExternal")
                };

                var botTank = new OwnedTank
                {
                    Uuid = $"base-bot-{mapId}-{tank}",
                    TankId = tank,
                    Level = 6,
                    ExternalId = SourceRules.Require(
                        tables, "TankUpTemplate_table",
                        ("nTankId", tank), ("nLevel", 6)).Int("nExternal")
                };

                var room = new MatchRoom(
                    654800 + mapId, "Base bot", mapId, 3, 2, 30000001);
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
                var strategy = new SourcePvpRoboStrategy(
                    arena, 1, navigation,
                    (lo, hi) => (lo + hi) / 2,
                    (mean, _) => mean);
                var runtime = new SourcePvpBotRuntime(
                    arena, 1, navigation, strategy,
                    (lo, hi) => (lo + hi) / 2);

                var start = arena.Actor(1)!.PositionAt(arena.Now);
                bool moved = false;

                for (long now = 1050; now <= 21000; now += 50)
                {
                    arena.Advance(now);
                    runtime.Tick();
                    moved |= arena.Actor(1)!.PositionAt(now) != start;
                    arena.Drain();
                }

                check(
                    moved && arena.Now == 21000,
                    $"bot base {mapId}/{tank}: authored map navigates cleanly");

                runtime.Stop();
            }
    }
}