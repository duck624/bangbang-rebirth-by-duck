using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotAiBatch5fChecks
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
            Uuid = "b5f-" + id,
            TankId = id,
            Level = 6,
            ExternalId = SourceRules.Require(
                tables, "TankUpTemplate_table",
                ("nTankId", id), ("nLevel", 6)).Int("nExternal")
        };

        int[] batchTanks =
        [
            10000049, 10000053, 10000090, 10000104, 10000102,
            10000033, 10000101, 10000052, 10000060, 10000095,
            10000035, 10000040, 10000072, 10000087
        ];

        check(
            batchTanks.All(SourcePvpBotTankRegistry.Supports) &&
            SourcePvpBotTankRegistry.SupportedTankIds.Count >= 78,
            "bot batch 5f: all 14 ai13..15 tanks registered");

        // 1. Kiểm ý định & ca biên của Ai13 / Ai14 / Ai15.
        var bounds = new MapRectangle(36, 36, 2364, 1164);
        var selfPos = new MapPoint(500, 500);
        var farEnemy = new SourcePvpBotTargetObservation(
            2, 0, new(1100, 500), new(0, 0), .8, 800, 4000,
            false, false, true, false, false, false, Marks: 4);

        SourcePvpBotSkillContext MakeContext(
            int tankId,
            int mp = 100,
            double hp = .8,
            HashSet<int>? buffs = null) =>
            new(
                new(1, 1, tankId, selfPos, hp, mp, 480, buffs ?? []),
                bounds,
                [new(1, 1, selfPos)],
                (_, end) => end);

        var transformerCombo = SourcePvpBotSkillPolicy.Choices(
            MakeContext(10000049),
            farEnemy,
            [farEnemy],
            [],
            farEnemy.Position,
            retreat: false,
            blocked: false,
            now: 4000);

        check(
            transformerCombo.Count > 0 && transformerCombo[0].Slot == 2,
            "bot batch 5f: Transformer prioritizes Space beam on combo-marked enemy");

        check(
            !SourcePvpBotSkillPolicy.PrefersSlot10LastStand(10000053),
            "bot batch 5f: Superman omits missing R from last stand");

        check(
            SourcePvpBotSkillPolicy.BasicRange(MakeContext(10000101, buffs: [376142])) == 960,
            "bot batch 5f: Sniper extends basic range to 960 while aimed");

        var apocBurst = SourcePvpBotSkillPolicy.Choices(
            MakeContext(10000072, buffs: [346121]),
            farEnemy with { Position = new(800, 500) },
            [farEnemy with { Position = new(800, 500) }],
            [],
            new(800, 500),
            retreat: false,
            blocked: false,
            now: 4000);

        check(
            apocBurst.Count == 1 && apocBurst[0].Slot == 0,
            "bot batch 5f: Apocalypse spends passive burst basic attack before skills");

        // 2. Chạy thật từng tank trong 14 tank mới trên map Robo (19) với NativeBattleSession.
        const long hostId = 30000541;
        const long botId = 88900541;
        var owned = Tank(10000077);
        var state = new PlayerState
        {
            Name = "Batch5f host",
            SelectedTankId = owned.TankId,
            Tanks = [owned]
        };
        state.Bag(10);

        var profiles = new Dictionary<long, PlayerProfileSnapshot>
        {
            [hostId] = new(hostId, "batch5f_host", state)
        };

        foreach (int tankId in batchTanks)
        {
            var room = new MatchRoom(
                655400 + (tankId % 1000), $"Bot5f {tankId}", 19, 3, 2, hostId);
            room.Add(new(hostId, state.Name, 0, owned, 1), 1);
            room.Add(new(botId, "Bot", 0, Tank(tankId), 2, Bot: true), 2);
            NativeBattleSession.Preflight(room);

            var session = new NativeBattleSession(
                room, profiles, maps, data, builds, 1000);
            session.Loaded(hostId, 0, 100);
            session.Enter(hostId, 1000);

            var world = session.World!;
            var bot = world.Actors.Single(a =>
                !a.Info.Human && a.Info.Summon is null);
            var start = bot.PositionAt(world.Now);
            bool movedOrActed = false;

            for (long now = 1050; now <= 9000; now += 50)
            {
                session.Advance(now);
                movedOrActed |=
                    bot.PositionAt(world.Now) != start ||
                    world.Drain().Any(e =>
                        (e.Fact is SkillFact s && s.Owner == bot.Id) ||
                        (e.Fact is ProjectileFact p && p.Owner == bot.Id));
            }

            check(
                movedOrActed && world.Now == 9000,
                $"bot batch 5f ({tankId}): runs native session cleanly");

            session.Stop();
        }
    }
}