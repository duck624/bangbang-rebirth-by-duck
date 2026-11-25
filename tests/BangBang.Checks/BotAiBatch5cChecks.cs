using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotAiBatch5cChecks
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
            Uuid = "b5c-" + id,
            TankId = id,
            Level = 6,
            ExternalId = SourceRules.Require(
                tables, "TankUpTemplate_table",
                ("nTankId", id), ("nLevel", 6)).Int("nExternal")
        };

        int[] batchTanks =
        [
            10000034, 10000036, 10000046, 10000066, 10000103,
            10000067, 10000075, 10000081, 10000096, 10000099,
            10000045, 10000074, 10000107, 10000086, 10000106, 10000079
        ];

        check(
            batchTanks.All(SourcePvpBotTankRegistry.Supports) &&
            SourcePvpBotTankRegistry.SupportedTankIds.Count >= 37,
            "bot batch 5c: all 16 ai04..06 tanks registered");

        // 1. Kiểm ca biên thuần ý định của các nhóm Ai04 / Ai05 / Ai06.
        var bounds = new MapRectangle(36, 36, 2364, 1164);
        var selfPos = new MapPoint(500, 500);
        var enemyClose = new SourcePvpBotTargetObservation(
            2, 0, new(600, 500), new(0, 0), .8, 800, 4000,
            false, false, true, false, false, false);
        var enemyMid = enemyClose with { Position = new(800, 500) };

        SourcePvpBotSkillContext MakeContext(
            int tankId,
            int mp = 100,
            double hp = .8,
            int fireRange = 360,
            HashSet<int>? buffs = null,
            bool attackBlocked = false) =>
            new(
                new(1, 1, tankId, selfPos, hp, mp, fireRange,
                    buffs ?? [], attackBlocked),
                bounds,
                [new(1, 1, selfPos)],
                (_, end) => end);

        check(
            SourcePvpBotSkillPolicy.BasicRange(
                MakeContext(10000036, buffs: [310111])) == 192 &&
            SourcePvpBotSkillPolicy.BasicRange(
                MakeContext(10000075, buffs: [349111])) == 480 &&
            SourcePvpBotSkillPolicy.DesiredRange(
                MakeContext(10000075, buffs: [349204])) == 130,
            "bot batch 5c: dynamic basic/desired range for Wukong and LuBu buffs");

        var edwinaOn = SourcePvpBotSkillPolicy.SupportChoices(
            MakeContext(10000066, mp: 50), [enemyClose]);
        var swordCleanse = SourcePvpBotSkillPolicy.SupportChoices(
            MakeContext(10000081, attackBlocked: true), [enemyMid]);

        check(
            edwinaOn.Count == 1 && edwinaOn[0].Slot == 1 &&
            swordCleanse.Count == 1 && swordCleanse[0].Slot == 10,
            "bot batch 5c: Edwina toggles E in melee and Sword God cleanses CC with R");

        var elsaChoices = SourcePvpBotSkillPolicy.Choices(
            MakeContext(10000106),
            enemyMid,
            [enemyMid],
            [],
            enemyMid.Position,
            retreat: false,
            blocked: false,
            now: 4000);

        check(
            elsaChoices.Any(c => c.Slot == 10 && c.Destination.X > enemyMid.Position.X + 80),
            "bot batch 5c: Elsa R aims past target into outer freezing ring");

        var frozenTarget = enemyMid with { Marks = 1 };
        var ttChoices = SourcePvpBotSkillPolicy.Choices(
            MakeContext(10000079),
            frozenTarget,
            [frozenTarget],
            [],
            frozenTarget.Position,
            retreat: false,
            blocked: false,
            now: 4000);

        check(
            ttChoices.Count > 0 && ttChoices[0].Slot == 10,
            "bot batch 5c: Thuy Tinh prioritizes R on frozen target");

        // 2. Chạy thật từng tank trong 16 tank mới trên map Robo (19) với NativeBattleSession.
        const long hostId = 30000511;
        const long botId = 88900511;
        var owned = Tank(10000077);
        var state = new PlayerState
        {
            Name = "Batch5c host",
            SelectedTankId = owned.TankId,
            Tanks = [owned]
        };
        state.Bag(10);

        var profiles = new Dictionary<long, PlayerProfileSnapshot>
        {
            [hostId] = new(hostId, "batch5c_host", state)
        };

        foreach (int tankId in batchTanks)
        {
            var room = new MatchRoom(
                655100 + (tankId % 1000), $"Bot5c {tankId}", 19, 3, 2, hostId);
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
                $"bot batch 5c ({tankId}): runs native session cleanly");

            session.Stop();
        }
    }
}