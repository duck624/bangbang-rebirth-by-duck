using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotAiBatch5hChecks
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
            Uuid = "b5h-" + id,
            TankId = id,
            Level = 6,
            ExternalId = SourceRules.Require(
                tables, "TankUpTemplate_table",
                ("nTankId", id), ("nLevel", 6)).Int("nExternal")
        };

        int[] batchTanks = [10000055, 10000094, 10000097, 10000113];
        var kitIds = SourceKitRegistry.Capabilities.Select(c => c.TankId).OrderBy(id => id).ToArray();
        var botIds = SourcePvpBotTankRegistry.SupportedTankIds.OrderBy(id => id).ToArray();

        check(
            batchTanks.All(SourcePvpBotTankRegistry.Supports) &&
            botIds.Length == 91 &&
            kitIds.SequenceEqual(botIds),
            "bot batch 5h: all 91/91 source tanks registered 1:1 in SourcePvpBotTankRegistry");

        // 1. Kiểm ý định & ca biên của Ai19 / Ai20.
        var bounds = new MapRectangle(36, 36, 2364, 1164);
        var selfPos = new MapPoint(500, 500);
        var enemy = new SourcePvpBotTargetObservation(
            2, 0, new(800, 500), new(0, 0), .8, 800, 4000,
            false, false, true, false, false, false, TankId: 10000077);

        SourcePvpBotSkillContext MakeContext(
            int tankId,
            int mp = 100,
            double hp = .8,
            HashSet<int>? buffs = null) =>
            new(
                new(1, 1, tankId, selfPos, hp, mp, 420, buffs ?? []),
                bounds,
                [new(1, 1, selfPos)],
                (_, end) => end);

        check(
            SourcePvpBotSkillPolicy.HoldStealth(
                MakeContext(10000055, hp: .25, buffs: [330131]), enemy, retreat: false) &&
            SourcePvpBotSkillPolicy.BasicRange(MakeContext(10000055, buffs: [330111])) == 420,
            "bot batch 5h: Kakashi holds stealth at low HP and extends empowered basic range");

        var magnetoChoices = SourcePvpBotSkillPolicy.Choices(
            MakeContext(10000097),
            enemy,
            [enemy],
            [],
            enemy.Position,
            retreat: false,
            blocked: false,
            now: 4000);

        check(
            magnetoChoices.Any(c => c.Slot == 2) && magnetoChoices.Any(c => c.Slot == 1),
            "bot batch 5h: Magneto opens Space storm and E lift on visible tank");

        var timeGoddessBlocked = SourcePvpBotSkillPolicy.Choices(
            MakeContext(10000113, mp: 40),
            enemy,
            [enemy],
            [],
            enemy.Position,
            retreat: false,
            blocked: true,
            now: 4000);

        check(
            timeGoddessBlocked.Any(c => c.Slot == 0),
            "bot batch 5h: Time Goddess fires wall-crossing basic shot when line is blocked");

        check(
            SourcePvpBotSkillPolicy.BasicRange(MakeContext(10000094)) == 336 &&
            SourcePvpBotSkillPolicy.BasicRange(MakeContext(10000113)) == 720,
            "bot batch 5h: Lac Long Quan and Time Goddess report exact native basic ranges");

        // 2. Chạy thật từng tank trong 4 tank cuối trên map Robo (19) với NativeBattleSession.
        const long hostId = 30000561;
        const long botId = 88900561;
        var owned = Tank(10000077);
        var state = new PlayerState
        {
            Name = "Batch5h host",
            SelectedTankId = owned.TankId,
            Tanks = [owned]
        };
        state.Bag(10);

        var profiles = new Dictionary<long, PlayerProfileSnapshot>
        {
            [hostId] = new(hostId, "batch5h_host", state)
        };

        foreach (int tankId in batchTanks)
        {
            var room = new MatchRoom(
                655600 + (tankId % 1000), $"Bot5h {tankId}", 19, 3, 2, hostId);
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
                $"bot batch 5h ({tankId}): runs native session cleanly");

            session.Stop();
        }
    }
}
