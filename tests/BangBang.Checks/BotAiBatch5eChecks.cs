using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotAiBatch5eChecks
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
            Uuid = "b5e-" + id,
            TankId = id,
            Level = 6,
            ExternalId = SourceRules.Require(
                tables, "TankUpTemplate_table",
                ("nTankId", id), ("nLevel", 6)).Int("nExternal")
        };

        int[] batchTanks =
        [
            10000038, 10000059, 10000070, 10000076,
            10000051, 10000042, 10000062, 10000082,
            10000061, 10000092, 10000044, 10000093
        ];

        check(
            batchTanks.All(SourcePvpBotTankRegistry.Supports) &&
            SourcePvpBotTankRegistry.SupportedTankIds.Count >= 64,
            "bot batch 5e: all 12 ai10..12 tanks registered");

        // 1. Kiểm ý định & ca biên của Ai10 / Ai11 / Ai12.
        var bounds = new MapRectangle(36, 36, 2364, 1164);
        var selfPos = new MapPoint(500, 500);
        var closeEnemy = new SourcePvpBotTargetObservation(
            2, 0, new(660, 500), new(0, 0), .8, 800, 4000,
            false, false, true, false, false, false);
        var midEnemy = closeEnemy with { Position = new(800, 500) };

        SourcePvpBotSkillContext MakeContext(
            int tankId,
            int mp = 100,
            double hp = .8,
            HashSet<int>? buffs = null,
            bool attackBlocked = false) =>
            new(
                new(1, 1, tankId, selfPos, hp, mp, 360, buffs ?? [], attackBlocked),
                bounds,
                [new(1, 1, selfPos)],
                (_, end) => end);

        var kanekiLow = SourcePvpBotSkillPolicy.Choices(
            MakeContext(10000076, hp: .15),
            closeEnemy,
            [closeEnemy],
            [],
            closeEnemy.Position,
            retreat: false,
            blocked: false,
            now: 4000);

        check(
            kanekiLow.Count == 0,
            "bot batch 5e: Kaneki withholds HP-spending spells below 20% HP without Space buff");

        var kanekiCleanse = SourcePvpBotSkillPolicy.SupportChoices(
            MakeContext(10000076, hp: .8, attackBlocked: true),
            [closeEnemy],
            recovering: false,
            bullets: []);

        check(
            kanekiCleanse.Count == 1 && kanekiCleanse[0].Slot == 2,
            "bot batch 5e: Kaneki uses Space to break attack CC under threat");

        var gokuNoUlt = !SourcePvpBotSkillPolicy.PrefersSlot10LastStand(10000042);
        var gokuForm = SourcePvpBotSkillPolicy.SupportChoices(
            MakeContext(10000042, hp: .5),
            [closeEnemy],
            recovering: false,
            bullets: []);

        check(
            gokuNoUlt && gokuForm.Count == 1 && gokuForm[0].Slot == 2,
            "bot batch 5e: Songoku avoids missing R and triggers Space form under pressure");

        check(
            SourcePvpBotSkillPolicy.HoldStealth(
                MakeContext(10000093, buffs: [368403]), midEnemy, retreat: true) &&
            !SourcePvpBotSkillPolicy.HoldStealth(
                MakeContext(10000093, buffs: [368403]), midEnemy, retreat: false),
            "bot batch 5e: Sasuke holds stealth while retreating and breaks when engaging");

        // 2. Chạy thật từng tank trong 12 tank mới trên map Robo (19) với NativeBattleSession.
        const long hostId = 30000531;
        const long botId = 88900531;
        var owned = Tank(10000077);
        var state = new PlayerState
        {
            Name = "Batch5e host",
            SelectedTankId = owned.TankId,
            Tanks = [owned]
        };
        state.Bag(10);

        var profiles = new Dictionary<long, PlayerProfileSnapshot>
        {
            [hostId] = new(hostId, "batch5e_host", state)
        };

        foreach (int tankId in batchTanks)
        {
            var room = new MatchRoom(
                655300 + (tankId % 1000), $"Bot5e {tankId}", 19, 3, 2, hostId);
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
                $"bot batch 5e ({tankId}): runs native session cleanly");

            session.Stop();
        }
    }
}