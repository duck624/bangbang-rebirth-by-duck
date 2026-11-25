using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotAiBatch5gChecks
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
            Uuid = "b5g-" + id,
            TankId = id,
            Level = 6,
            ExternalId = SourceRules.Require(
                tables, "TankUpTemplate_table",
                ("nTankId", id), ("nLevel", 6)).Int("nExternal")
        };

        int[] batchTanks =
        [
            10000050, 10000109, 10000083, 10000080,
            10000054, 10000057, 10000091, 10000115,
            10000084
        ];

        check(
            batchTanks.All(SourcePvpBotTankRegistry.Supports) &&
            SourcePvpBotTankRegistry.SupportedTankIds.Count >= 87,
            "bot batch 5g: all 9 ai16..18 tanks registered");

        // 1. Kiểm ý định & ca biên của Ai16 / Ai17 / Ai18.
        var bounds = new MapRectangle(36, 36, 2364, 1164);
        var selfPos = new MapPoint(500, 500);
        var enemy = new SourcePvpBotTargetObservation(
            2, 0, new(660, 500), new(0, 0), .8, 800, 4000,
            false, false, true, false, false, false);

        SourcePvpBotSkillContext MakeContext(
            int tankId,
            int mp = 100,
            double hp = .8,
            HashSet<int>? buffs = null,
            bool attackBlocked = false) =>
            new(
                new(1, 1, tankId, selfPos, hp, mp, 420, buffs ?? [], attackBlocked),
                bounds,
                [new(1, 1, selfPos)],
                (_, end) => end);

        check(
            SourcePvpBotSkillPolicy.HoldStealth(
                MakeContext(10000080, buffs: [354121]), enemy, retreat: true) &&
            !SourcePvpBotSkillPolicy.CanRecover(
                MakeContext(10000080, buffs: [354121])),
            "bot batch 5g: Doraemon holds flight while retreating and skips repair");

        var dareEmpowered = SourcePvpBotSkillPolicy.Choices(
            MakeContext(10000115, buffs: [391111]),
            enemy,
            [enemy],
            [],
            enemy.Position,
            retreat: false,
            blocked: false,
            now: 4000);

        check(
            dareEmpowered.Count == 1 && dareEmpowered[0].Slot == 0,
            "bot batch 5g: Daredevil fires empowered basic shot before spending another skill");

        var dareStunBreak = SourcePvpBotSkillPolicy.SupportChoices(
            MakeContext(10000115, hp: .7, attackBlocked: true),
            [enemy],
            recovering: false,
            bullets: []);

        check(
            dareStunBreak.Count == 1 && dareStunBreak[0].Slot == 2,
            "bot batch 5g: Daredevil uses Space to break stun under threat");

        check(
            SourcePvpBotSkillPolicy.HoldStealth(
                MakeContext(10000084, hp: .3, buffs: [358902]), enemy, retreat: false),
            "bot batch 5g: Zhuge holds fog stealth at low HP");

        // 2. Chạy thật từng tank trong 9 tank mới trên map Robo (19) với NativeBattleSession.
        const long hostId = 30000551;
        const long botId = 88900551;
        var owned = Tank(10000077);
        var state = new PlayerState
        {
            Name = "Batch5g host",
            SelectedTankId = owned.TankId,
            Tanks = [owned]
        };
        state.Bag(10);

        var profiles = new Dictionary<long, PlayerProfileSnapshot>
        {
            [hostId] = new(hostId, "batch5g_host", state)
        };

        foreach (int tankId in batchTanks)
        {
            var room = new MatchRoom(
                655500 + (tankId % 1000), $"Bot5g {tankId}", 19, 3, 2, hostId);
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
                $"bot batch 5g ({tankId}): runs native session cleanly");

            session.Stop();
        }
    }
}