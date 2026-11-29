using System.Text.Json;
using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class PveNpc201AiChecks
{
    private const int NpcId = (5 << 26) | 1;
    private sealed class Target(SourceActorState a) : SourceBattleKit(a)
    {
        public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>();
        public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { }
        public override void Event(SourceKitEvent value, long now) { }
        public override bool Piercing(SourceFlight flight) => false;
        public override void Hit(SourceFlight flight, SourceActorState target, long now) { }
    }
    private sealed class AiOnly(SourceBattleArena a) : SourceMatchController(a)
    {
        public override bool Finished => false;
        public override long Deadline => 1000000;
        public override bool InputAllowed(long now) => true;
        public override void Start(long now) { }
        public override void Tick(long now) { }
        public override void HealthCommitted(SourceActorState victim, SourceDecimal before, ActorLife? credit, long now) { }
        public override void Died(SourceActorState victim, ActorLife? credit, long now) { }
        public override int? RespawnDelay(SourceActorState actor, long now) => null;
        public override IReadOnlyList<SourceBattleFact> Snapshot(long now) => [];
    }
    private static MapPoint Point(JsonElement e) => new(e[0].GetDouble(), e[1].GetDouble());
    private static bool Same(MapPoint? value, JsonElement e) => e.ValueKind == JsonValueKind.Null ? value is null : value == Point(e);
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates")); var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        var balance = new SourcePveBalance(data, 201, SourcePveBalanceConfig.Read(Path.Combine(root, "content/maps/pve-balance-source.json")));
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures/pve-npc201-ai-source.json")));
        foreach (var c in fixture.RootElement.GetProperty("cases").EnumerateArray())
        {
            int template = c.GetProperty("template").GetInt32(), point = c.GetProperty("point").GetInt32(); string kind = c.GetProperty("kind").GetString()!;
            SourceActorInfo[] infos = [new(1, 30000001, "Target", 10000019, 6, 1, Point(c.GetProperty("target"))),
                SourcePveNpc201Kit.CreateInfo(data, balance, NpcId, template, point, Point(c.GetProperty("start")))];
            var world = new SourceBattleArena(new(maps.Get(201)), data, infos, 1000,
                a => a.Info.PveNpc is null ? new Target(a) : new SourcePveNpc201Kit(a, balance), () => .9, a => new AiOnly(a));
            world.NewId(5); // Initial NPC already occupies the first native allocator serial.
            if (c.GetProperty("friend").ValueKind != JsonValueKind.Null)
                SourcePveNpc201Kit.Spawn(world, balance, 1102, point, Point(c.GetProperty("friend")));
            var npc = world.Actor(NpcId)!; var human = world.Actor(1)!;
            var brain = new SourcePveNpc201Brain(npc, new(world.Map));
            var ops = c.GetProperty("ops").EnumerateArray().ToArray(); var traces = c.GetProperty("traces").EnumerateArray().ToArray();
            for (int i = 0; i < ops.Length; i++)
            {
                var op = ops[i]; long now = op.GetProperty("now").GetInt64(); world.Advance(now);
                if (op.GetProperty("op").GetString() == "place") { human.Position = Point(op.GetProperty("value")); human.Motion = null; }
                if (op.GetProperty("op").GetString() == "stun") npc.Buff(50353, now, duration: op.GetProperty("value").GetInt32());
                brain.Tick(now);
                var expected = traces[i]; var s = brain.State;
                bool match = npc.PositionAt(now) == Point(expected.GetProperty("pos")) && human.Hp == SourceDecimal.Parse(expected.GetProperty("hp").GetString()!) &&
                    npc.Cooldowns[0] == expected.GetProperty("next").GetInt64() && s.NoticeAt == expected.GetProperty("notice").GetInt64() &&
                    s.PlanAt == expected.GetProperty("plan").GetInt64() && s.MemoryUntil == expected.GetProperty("memory").GetInt64() &&
                    s.Target?.ObjectId == (expected.GetProperty("target").ValueKind == JsonValueKind.Null ? (int?)null : expected.GetProperty("target").GetInt32()) &&
                    Same(s.LastSeen, expected.GetProperty("last")) && Same(s.Goal, expected.GetProperty("goal")) &&
                    s.Patrolling == expected.GetProperty("patrolling").GetBoolean() && s.Maneuvers == expected.GetProperty("maneuvers").GetInt32() && s.RoutePoint == expected.GetProperty("route").GetInt32();
                if (!match) throw new Exception($"NPC201 AI {template}/{kind}@{now}: got {JsonSerializer.Serialize(s)}, pos={npc.PositionAt(now)}, hp={human.Hp}, CD={npc.Cooldowns[0]}; expected {expected}");
                check(true, $"PvE AI{template} {kind}: source perception/patrol/walk/weapon checkpoint{i}");
            }
        }
        check(SourcePveCatalog.RequestIds.All(id => !NativeBattleSession.MapIds.Contains(id)), "PvE AI does not enable incomplete native maps");
    }
}
