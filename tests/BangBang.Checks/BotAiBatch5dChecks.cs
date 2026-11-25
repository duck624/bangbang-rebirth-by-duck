using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotAiBatch5dChecks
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
            Uuid = "b5d-" + id,
            TankId = id,
            Level = 6,
            ExternalId = SourceRules.Require(
                tables, "TankUpTemplate_table",
                ("nTankId", id), ("nLevel", 6)).Int("nExternal")
        };

        int[] batchTanks =
        [
            10000105, 10000112, 10000058, 10000088, 10000098,
            10000008, 10000100, 10000078, 10000110, 10000111,
            10000048, 10000030, 10000071, 10000114, 10000108
        ];

        check(
            batchTanks.All(SourcePvpBotTankRegistry.Supports) &&
            SourcePvpBotTankRegistry.SupportedTankIds.Count >= 52,
            "bot batch 5d: all 15 ai07..09 tanks registered");

        // 1. Kiểm ý định & ca biên của Ai07 / Ai08 / Ai09.
        var bounds = new MapRectangle(36, 36, 2364, 1164);
        var selfPos = new MapPoint(500, 500);
        var lowEnemy = new SourcePvpBotTargetObservation(
            2, 0, new(1500, 500), new(0, 0), .3, 300, 4000,
            false, false, true, false, false, false);
        var midEnemy = lowEnemy with { Position = new(850, 500), HpRatio = .8, HpRaw = 800 };

        SourcePvpBotSkillContext MakeContext(
            int tankId,
            int mp = 100,
            double hp = .8,
            HashSet<int>? buffs = null) =>
            new(
                new(1, 1, tankId, selfPos, hp, mp, 360, buffs ?? []),
                bounds,
                [new(1, 1, selfPos)],
                (_, end) => end);

        var chuDuGlobal = SourcePvpBotSkillPolicy.SupportChoices(
            MakeContext(10000112), [lowEnemy]);

        check(
            SourcePvpBotSkillPolicy.NeedsFullSeenForSupport(10000112) &&
            chuDuGlobal.Count == 1 && chuDuGlobal[0].Slot == 2,
            "bot batch 5d: Chu Du triggers global Space on low-HP shared sighting");

        check(
            SourcePvpBotSkillPolicy.HoldStealth(
                MakeContext(10000048, buffs: [322201]), midEnemy, retreat: false) &&
            !SourcePvpBotSkillPolicy.HoldStealth(
                MakeContext(10000048, buffs: [322201]),
                midEnemy with { Position = new(650, 500) },
                retreat: false),
            "bot batch 5d: Assassin holds stealth at range and opens up close");

        var stealthDefense = SourcePvpBotSkillPolicy.SupportChoices(
            MakeContext(10000030), [midEnemy], recovering: false, bullets: []);

        check(
            stealthDefense.Count == 1 && stealthDefense[0].Slot == 1,
            "bot batch 5d: Dark Knight activates stealth E when enemy is in 300..600px");

        // 2. Chạy thật từng tank trong 15 tank mới trên map Robo (19) với NativeBattleSession.
        const long hostId = 30000521;
        const long botId = 88900521;
        var owned = Tank(10000077);
        var state = new PlayerState
        {
            Name = "Batch5d host",
            SelectedTankId = owned.TankId,
            Tanks = [owned]
        };
        state.Bag(10);

        var profiles = new Dictionary<long, PlayerProfileSnapshot>
        {
            [hostId] = new(hostId, "batch5d_host", state)
        };

        foreach (int tankId in batchTanks)
        {
            var room = new MatchRoom(
                655200 + (tankId % 1000), $"Bot5d {tankId}", 19, 3, 2, hostId);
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
                $"bot batch 5d ({tankId}): runs native session cleanly");

            session.Stop();
        }
    }
}