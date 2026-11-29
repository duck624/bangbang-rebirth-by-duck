using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class Pve201ControllerChecks
{
    private sealed class DeadlineProbe(SourceActorState actor, Action<long, bool> observed) : SourceBattleKit(actor)
    {
        public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>();
        public override void Update(long now) => observed(now, Arena.Match!.Finished);
        public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { }
        public override void Event(SourceKitEvent value, long now) { }
        public override bool Piercing(SourceFlight flight) => false;
        public override void Hit(SourceFlight flight, SourceActorState target, long now) { }
    }
    private static MapPoint Point(JsonElement e) => new(e[0].GetDouble(), e[1].GetDouble());
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates")); var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        var balance = new SourcePveBalance(data, 201, SourcePveBalanceConfig.Read(Path.Combine(root, "content/maps/pve-balance-source.json")));
        var grading = SourcePveGradingProfile.Freeze(balance, 0, data.Row("MapTemplate_table", ("nMapId", 201)).Int("nPassTime"));
        var humanInfo = new SourceActorInfo(1, 30000001, "Player", 10000019, 6, 1, new(684, 2316));
        SourceBattleArena Create() => SourceBattleArena.CreatePve201(new(maps.Get(201)), data, humanInfo, 1000, a => new GundamSourceKit(a), () => .9, balance, grading);
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures/pve-201-controller-source.json")));
        foreach (var c in fixture.RootElement.GetProperty("cases").EnumerateArray())
        {
            var world = Create(); var mission = (SourcePve201Controller)world.Match!; var player = world.Actor(1)!;
            check(world.Actors.Count(a => a.Info.Human) == 1 && world.Actor(2) is null, "PvE201 real solo arena has no fake second player");
            check(!world.InputAllowed && world.PresentationSnapshot().Select(f => f.Fact).OfType<BuffAddedFact>().Count() == 3,
                "PvE201 intro locks input and reconnect preserves three actual intro IDs");
            var ops = c.GetProperty("ops").EnumerateArray().ToArray(); var traces = c.GetProperty("traces").EnumerateArray().ToArray();
            for (int i = 0; i < ops.Length; i++)
            {
                var op = ops[i]; long now = op.GetProperty("now").GetInt64(); string kind = op.GetProperty("kind").GetString()!; var value = op.GetProperty("value");
                world.Advance(now);
                if (kind == "place") { player.Position = Point(value); player.Motion = null; }
                if (kind == "kill") player.Damage(world.Actors.First(a => a.Info.PveNpc?.Template == value.GetInt32() && a.Alive), 10000000, now, "true");
                if (kind == "scenery") for (int j = 0; j < 4; j++) player.Damage(world.Actor((3 << 26) | 27)!, 10000000, now, "true");
                if (kind == "death") world.Actors.First(a => a.Info.PveNpc is not null).Damage(player, 10000000, now, "true");
                var e = traces[i]; var p = e.GetProperty("player"); var npcs = world.Actors.Where(a => a.Info.PveNpc is not null).ToArray();
                var enpcs = e.GetProperty("npcs").EnumerateArray().ToArray(); var s = mission.Mission;
                bool match = s.Stage == e.GetProperty("stage").GetString() && s.Triggered == e.GetProperty("triggered").GetBoolean() &&
                    s.Lives == e.GetProperty("lives").GetInt32() && s.Finished == e.GetProperty("finished").GetBoolean() &&
                    s.Won == (e.GetProperty("winner").GetInt32() == 1) && s.ElapsedSeconds == e.GetProperty("elapsed").GetInt32() &&
                    player.Hp == SourceDecimal.Parse(p.GetProperty("hp").GetString()!) && player.PositionAt(now) == Point(p.GetProperty("pos")) &&
                    player.Generation == p.GetProperty("generation").GetInt32() && player.Mp == p.GetProperty("mp").GetInt32() &&
                    mission.PlayerRow.Stats.SequenceEqual(e.GetProperty("stats").EnumerateArray().Select(x => x.GetInt32())) && npcs.Length == enpcs.Length &&
                    npcs.Zip(enpcs).All(pair => pair.First.Id == pair.Second.GetProperty("id").GetInt32() && pair.First.Info.PveNpc!.Template == pair.Second.GetProperty("template").GetInt32() &&
                        pair.First.Hp == SourceDecimal.Parse(pair.Second.GetProperty("hp").GetString()!) && pair.First.PositionAt(now) == Point(pair.Second.GetProperty("pos")) &&
                        pair.First.Cooldowns[0] == pair.Second.GetProperty("next").GetInt64()) &&
                    new[] { 22, 23, 24 }.Select(n => world.Actor((3 << 26) | n)!.Alive).SequenceEqual(e.GetProperty("gates").EnumerateArray().Select(x => x.GetBoolean()));
                if (!match) throw new Exception($"PvE201 {c.GetProperty("name")}@{now}: playerHP={player.Hp},position={player.PositionAt(now)},stats={string.Join(',', mission.PlayerRow.Stats)}, NPCs={JsonSerializer.Serialize(npcs.Select(a => new { a.Id, a.Hp, Position=a.PositionAt(now), CD=a.Cooldowns[0] }))}; expected={e}");
                check(true, $"PvE201 {c.GetProperty("name")} @{now}: actual source mission/NPC/AI/geometry/lifecycle state");
                if (mission.Result is { } result)
                    check(result.Evaluation.Grades.SequenceEqual(e.GetProperty("grades").EnumerateArray().Select(x => x.GetInt32())) &&
                        result.Evaluation.Damage == SourceDecimal.Parse(e.GetProperty("damage").GetString()!) && result.Evaluation.TotalHp == SourceDecimal.Parse(e.GetProperty("total").GetString()!),
                        "PvE201 freezes actual source spawned-HP grades at finish");
                world.Drain();
            }
            var frozen = mission.Result; var health = player.Hp;
            world.Advance(2000000); player.Damage(player, 10000000, world.Now, "true", allowFriendly: true);
            check(frozen is not null && ReferenceEquals(frozen, mission.Result) && health == player.Hp && !world.Drain().Any(),
                "PvE201 terminal is immutable; late ticks/HP cannot replay result, spawn or death");
            check(world.PresentationSnapshot().Select(f => f.Fact).OfType<SourcePveResultFact>().Count() == 1,
                "PvE201 reconnect snapshots one frozen result without settling again");
        }
        bool updatedAtDeadline = false;
        var probeWorld = SourceBattleArena.CreatePve201(new(maps.Get(201)), data, humanInfo, 1000,
            actor => new DeadlineProbe(actor, (at, finished) => { if (at == 904000 && !finished) updatedAtDeadline = true; }), () => .9, balance, grading);
        probeWorld.Advance(904000);
        check(updatedAtDeadline && probeWorld.Match!.Finished, "PvE timeout preserves source actor.update before finalization at the deadline");
        bool rejects = false;
        try { _ = new SourceBattleArena(new(maps.Get(201)), data, [humanInfo], 1000, a => new GundamSourceKit(a), () => .9, a => throw new Exception("should fail earlier")); }
        catch (ArgumentException) { rejects = true; }
        check(rejects, "PvE201 solo factory does not relax ordinary arena participant guard");
        rejects = false;
        try { _ = SourceBattleArena.CreatePve201(new(maps.Get(204)), data, humanInfo, 1000, a => new GundamSourceKit(a), () => .9, balance, grading); }
        catch (ArgumentException) { rejects = true; }
        check(rejects, "PvE201 factory rejects other maps rather than generic fallback");
    }
}
