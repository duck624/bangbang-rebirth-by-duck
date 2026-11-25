using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BotPkMapChecks
{
    private sealed class TrialMaps : ISourceMaps
    {
        public IReadOnlyList<int> Ids { get; } = new[] { 4, 17, 19 };

        public SourceMapDefinition Get(int id)
        {
            SourcePvpBotMapScope.Require(new SourceBattleMap(Build(id)));
            return Build(id);
        }

        private static SourceMapDefinition Build(int id)
        {
            var spawns = new Dictionary<int, IReadOnlyList<MapPoint>>
            {
                [1] = new[] { new MapPoint(180, 600) },
                [2] = new[] { new MapPoint(420, 600) }
            };

            return new(
                id, 2400, 1200, new(36, 36, 2364, 1164),
                [], [], [], spawns, spawns,
                new([], [], [], []));
        }
    }

    private static bool Rejects<T>(Action action) where T : Exception
    {
        try { action(); return false; }
        catch (T) { return true; }
    }

    public static void Run(string root, Action<bool, string> check)
    {
        const long hostId = 30000001;
        const long botId = 88900001;

        var tables = new SourceTables(
            Path.Combine(root, "content/templates"));
        var data = new SourceCombatData(tables);
        var builds = new FrozenBuildRules(
            tables, new CrystalRules(tables), new HelperRules(tables));

        var authored = new SourceMaps(
            Path.Combine(root, "client/reference/battle-maps-source.json"),
            tables);

        OwnedTank Tank(int id) => new()
        {
            Uuid = "pk-map-" + id,
            TankId = id,
            Level = 6,
            ExternalId = SourceRules.Require(
                tables, "TankUpTemplate_table",
                ("nTankId", id), ("nLevel", 6)).Int("nExternal")
        };

        var owned = Tank(10000077);
        var state = new PlayerState
        {
            Name = "PK map host",
            SelectedTankId = owned.TankId,
            Tanks = [owned]
        };

        state.Bag(10);

        var profiles = new Dictionary<long, PlayerProfileSnapshot>
        {
            [hostId] = new(hostId, "pk_map_host", state)
        };

        MatchRoom Room(int map, int tank, int camp)
        {
            var room = new MatchRoom(
                654322, "Bot PK maps", map, 3, 2, hostId);

            room.Add(new(hostId, state.Name, 0, owned, 1), camp);
            room.Add(
                new(botId, "Bot", 0, Tank(tank), 2, Bot: true),
                3 - camp);

            return room;
        }

        foreach (int map in new[] { 4, 17 })
            foreach (int tank in new[] { 10000077, 10000064 })
                foreach (int camp in new[] { 1, 2 })
                {
                    var room = Room(map, tank, camp);
                    NativeBattleSession.Preflight(room);

                    var session = new NativeBattleSession(
                        room, profiles, new TrialMaps(), data, builds, 1000);

                    session.Loaded(hostId, 0, 100);
                    session.Enter(hostId, 1000);

                    var world = session.World!;
                    var actor = world.Actors.Single(row =>
                        !row.Info.Human && row.Info.Summon is null);

                    long intro = ((SourcePkController)world.Match!).IntroUntil;
                    world.Drain();
                    session.Advance(intro - 1);

                    check(
                        world.Actors.Where(row => row.Info.Summon is null)
                            .All(row => row.Hp == row.MaxHp) &&
                        !world.Drain().Any(row =>
                            row.Fact is SkillFact skill && skill.Owner == actor.Id ||
                            row.Fact is ProjectileFact shot && shot.Owner == actor.Id),
                        $"bot PK {map}/{tank}/camp{camp}: intro blocks attack");

                    bool fired = false;

                    for (long now = intro; now <= intro + 6000; now += 50)
                    {
                        session.Advance(now);

                        fired |= world.Drain().Any(row =>
                            row.Fact is SkillFact skill && skill.Owner == actor.Id ||
                            row.Fact is ProjectileFact shot && shot.Owner == actor.Id);
                    }

                    check(fired,
                        $"bot PK {map}/{tank}/camp{camp}: real kit attacks after intro");

                    session.Stop();

                    // Dùng toàn bộ địa hình và NPC thật của map.
                    var live = new NativeBattleSession(
                        room, profiles, authored, data, builds, 1000);

                    live.Loaded(hostId, 0, 100);
                    live.Enter(hostId, 1000);

                    var arena = live.World!;
                    var playerBot = arena.Actors.Single(row =>
                        !row.Info.Human && row.Info.Summon is null);

                    var start = playerBot.PositionAt(arena.Now);
                    bool moved = false;

                    for (long now = 1050; now <= 21000; now += 50)
                    {
                        live.Advance(now);
                        moved |= playerBot.PositionAt(arena.Now) != start;
                        arena.Drain();
                    }

                    check(
                        moved && arena.Now == 21000 &&
                        arena.Actors.Count(row => row.Info.Summon is null) == 2,
                        $"bot PK {map}/{tank}/camp{camp}: authored map moves without NPC AI takeover");

                    live.Stop();
                }

        foreach (int map in new[] { 101 })
        {
            check(
                !SourcePvpBotMapScope.Supports(map) &&
                Rejects<InvalidOperationException>(() =>
                    NativeBattleSession.Preflight(Room(map, 10000077, 1))),
                $"bot PK guard {map}: unaccepted map remains closed");
        }
    }
}