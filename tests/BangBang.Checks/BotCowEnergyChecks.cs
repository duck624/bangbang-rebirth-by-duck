using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotCowEnergyChecks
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

        // 1. Kiểm cow_objectives.goal trên map 20 thật:
        // người thật ở xa không chiếm slot hộ tống; tối đa 2 hộ tống; người thứ 3 phòng thủ khi địch gần bò nhà.
        {
            var def20 = maps.Get(20);
            SourcePvpBotMapScope.Require(new(def20));

            SourceActorInfo[] actors =
            [
                new(1, 30000001, "Bot1", 10000077, 6, 1, def20.Spawns[1][0], Human: false),
                new(2, 30000002, "Bot2", 10000064, 6, 1, def20.Spawns[1][0], Human: false),
                new(3, 30000003, "Bot3", 10000077, 6, 1, def20.Spawns[1][0], Human: false),
                new(4, 30000004, "HumanAlly", 10000064, 6, 1, def20.Spawns[1][0], Human: true),
                new(5, 30000005, "Enemy", 10000064, 6, 2, def20.Spawns[2][0])
            ];

            var arena = new SourceBattleArena(
                new(def20), data, actors, 1000,
                SourceKitRegistry.Create,
                () => .5,
                value => new SourcePkController(
                    value,
                    def20.Script!.Flags,
                    def20.Script.Portals,
                    installObjects: true));

            arena.Advance(4100);
            arena.Drain();

            var enemyCow = arena.Actors.Single(a =>
                a.Kit is SourceCowKit { HasRoute: true } && a.Camp == 2);
            var homeCow = arena.Actors.Single(a =>
                a.Kit is SourceCowKit { HasRoute: true } && a.Camp == 1);

            var cowPos = enemyCow.PositionAt(arena.Now);
            var homePos = homeCow.PositionAt(arena.Now);

            // Đặt Bot1, Bot2 gần bò địch; Bot3 ở xa hơn; HumanAlly đứng xa hẳn (> 240).
            arena.Actor(1)!.StopAt(cowPos, arena.Now);
            arena.Actor(2)!.StopAt(cowPos, arena.Now);
            arena.Actor(3)!.StopAt(homePos, arena.Now);
            arena.Actor(4)!.StopAt(homePos, arena.Now);

            var escort1 = SourcePvpBotMapObjectives.CowGoal(arena, arena.Actor(1)!, []);
            var escort2 = SourcePvpBotMapObjectives.CowGoal(arena, arena.Actor(2)!, []);
            var idle3 = SourcePvpBotMapObjectives.CowGoal(arena, arena.Actor(3)!, []);

            check(
                escort1?.Kind == "escort" &&
                escort2?.Kind == "escort" &&
                escort1.Position != escort2.Position &&
                idle3 is null,
                "bot cow: two closest bots escort on opposite flanks and third stays free when home cow is safe");

            // Khi quan sát thấy địch gần bò nhà (< 480), bot thứ 3 chuyển sang phòng thủ bò nhà.
            var enemyNearHome = new SourcePvpBotTargetObservation(
                5, 0, homePos, new(0, 0), 1, 1000, arena.Now,
                false, false, true, false, false, false);

            var defend3 = SourcePvpBotMapObjectives.CowGoal(
                arena, arena.Actor(3)!, [enemyNearHome]);

            check(
                defend3?.Kind == "defend",
                "bot cow: third bot defends home cow when enemy is observed nearby");

            // Khi người thật đứng sát bò địch (<= 240), người thật chiếm 1 slot hộ tống => chỉ còn 1 bot gần nhất hộ tống.
            arena.Actor(4)!.StopAt(cowPos, arena.Now);
            arena.Actor(2)!.StopAt(homePos, arena.Now);

            var afterHuman = SourcePvpBotMapObjectives.CowGoal(
                arena, arena.Actor(2)!, [enemyNearHome]);

            check(
                afterHuman?.Kind == "defend",
                "bot cow: human within 240px occupies an escort slot and frees extra bot");
        }

        // 2. Kiểm lightning_map.goal trên map 21 thật:
        // ưu tiên trụ nhà khi hồi xong và chưa có buff 10001321; sau khi nhận buff chuyển sang trụ địch.
        {
            var def21 = maps.Get(21);
            SourcePvpBotMapScope.Require(new(def21));

            SourceActorInfo[] actors =
            [
                new(1, 30000001, "Bot", 10000077, 6, 1, def21.Spawns[1][0], Human: false),
                new(2, 30000002, "Human", 10000064, 6, 2, def21.Spawns[2][0])
            ];

            var arena = new SourceBattleArena(
                new(def21), data, actors, 1000,
                SourceKitRegistry.Create,
                () => .5,
                value => new SourcePkController(
                    value,
                    def21.Script!.Flags,
                    def21.Script.Portals,
                    installObjects: true));

            arena.Advance(4100);
            arena.Drain();

            var ownTower = arena.Actors.Single(a =>
                a.Kit is SourceEnergyKit { IsEnergyTower: true } && a.Camp == 1);
            var enemyTower = arena.Actors.Single(a =>
                a.Kit is SourceEnergyKit { IsEnergyTower: true } && a.Camp == 2);

            var takeBuff = SourcePvpBotMapObjectives.EnergyGoal(arena, arena.Actor(1)!);

            check(
                takeBuff == new SourcePvpBotCapturePlan("totem", ownTower.Info.Spawn),
                "bot energy: targets ready own energy tower when missing buff 10001321");

            // Đặt bot tới gần trụ nhà để trụ nhà phát buff 10001321 và vào cooldown 30s.
            arena.Actor(1)!.StopAt(ownTower.Info.Spawn, arena.Now);
            arena.Advance(4400);
            arena.Drain();

            var pushEnemy = SourcePvpBotMapObjectives.EnergyGoal(arena, arena.Actor(1)!);

            check(
                arena.Actor(1)!.HasBuff(10001321, arena.Now) &&
                pushEnemy == new SourcePvpBotCapturePlan("totem", enemyTower.Info.Spawn),
                "bot energy: switches to enemy energy tower once energy buff is active");
        }

        // 3. Kiểm Preflight và chạy thực địa hình map 20, 36 và 21 cho cả Zoro và Ichigo.
        foreach (int mapId in new[] { 20, 36, 21 })
            foreach (int tank in new[] { 10000077, 10000064 })
            {
                var definition = maps.Get(mapId);
                SourcePvpBotMapScope.Require(new(definition));

                var owned = new OwnedTank
                {
                    Uuid = $"ce-host-{mapId}-{tank}",
                    TankId = 10000077,
                    Level = 6,
                    ExternalId = SourceRules.Require(
                        tables, "TankUpTemplate_table",
                        ("nTankId", 10000077), ("nLevel", 6)).Int("nExternal")
                };

                var botTank = new OwnedTank
                {
                    Uuid = $"ce-bot-{mapId}-{tank}",
                    TankId = tank,
                    Level = 6,
                    ExternalId = SourceRules.Require(
                        tables, "TankUpTemplate_table",
                        ("nTankId", tank), ("nLevel", 6)).Int("nExternal")
                };

                var room = new MatchRoom(
                    654700 + mapId, "Cow Energy", mapId, 3, 2, 30000001);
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

                bool achieved = false;
                var cowStart = mapId is 20 or 36
                    ? arena.Actors.Single(a =>
                        a.Kit is SourceCowKit { HasRoute: true } && a.Camp == 2).Info.Spawn
                    : default;

                for (long now = 1050; now <= 61000 && !achieved; now += 50)
                {
                    arena.Advance(now);
                    runtime.Tick();

                    if (mapId is 20 or 36)
                    {
                        var cow = arena.Actors.Single(a =>
                            a.Kit is SourceCowKit { HasRoute: true } && a.Camp == 2);
                        achieved = cow.PositionAt(now) != cowStart ||
                                   arena.Actor(1)!.HasBuff(50313, now);
                    }
                    else
                    {
                        achieved = arena.Actor(1)!.HasBuff(10001321, now);
                    }

                    arena.Drain();
                }

                check(
                    achieved,
                    $"bot cow/energy {mapId}/{tank}: authored navigation engages map objective");

                runtime.Stop();
            }
    }
}