using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class PveNpc201Checks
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
    private sealed class WeaponsOnly(SourceBattleArena a) : SourceMatchController(a)
    {
        public override bool Finished => false;
        public override long Deadline => 1000000;
        public override bool InputAllowed(long now) => true;
        public override void Start(long now) { }
        public override void Tick(long now) { }
        public override void HealthCommitted(SourceActorState victim, SourceDecimal before, ActorLife? credit, long now) { }
        public override void Died(SourceActorState victim, ActorLife? credit, long now) { }
        public override int? RespawnDelay(SourceActorState actor, long now) => actor.Info.Human ? 5000 : null;
        public override IReadOnlyList<SourceBattleFact> Snapshot(long now) => [];
    }
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates")); var data = new SourceCombatData(tables);
        var balance = new SourcePveBalance(data, 201, SourcePveBalanceConfig.Read(Path.Combine(root, "content/maps/pve-balance-source.json")));
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures/pve-npc201-weapons-source.json")));
        foreach (var c in fixture.RootElement.GetProperty("cases").EnumerateArray())
        {
            int template = c.GetProperty("template").GetInt32(); string kind = c.GetProperty("kind").GetString()!;
            var walls = kind == "wall" ? new[] { new MapRectangle(690, 36, 710, 1964) } : [];
            var spawn = new Dictionary<int, IReadOnlyList<MapPoint>> { [1] = new[] { new MapPoint(800, 600) }, [2] = new[] { new MapPoint(600, 600) } };
            var map = new SourceMapDefinition(201, 2000, 2000, new(36, 36, 1964, 1964), walls, [], [], spawn, spawn);
            int point = template == 1109 ? 27 : template == 1120 ? 6 : 10;
            SourceActorInfo[] actors = [new(1, 30000001, "Target", 10000019, 6, 1, kind == "range" ? new(1050, 600) : new(800, 600)),
                SourcePveNpc201Kit.CreateInfo(data, balance, NpcId, template, point, new(600, 600))];
            var world = new SourceBattleArena(new(map), data, actors, 1000,
                a => a.Info.PveNpc is null ? new Target(a) : new SourcePveNpc201Kit(a, balance), () => .9, a => new WeaponsOnly(a));
            var npc = world.Actor(NpcId)!; var target = world.Actor(1)!;
            var ops = c.GetProperty("ops").EnumerateArray().ToArray(); var traces = c.GetProperty("traces").EnumerateArray().ToArray();
            for (int i = 0; i < ops.Length; i++)
            {
                var op = ops[i]; long now = op.GetProperty("now").GetInt64(); var value = op.GetProperty("value"); world.Advance(now);
                switch (op.GetProperty("op").GetString())
                {
                    case "cast": npc.Kit.Cast(0, npc.PositionAt(now), target.PositionAt(now), target.Id, now); break;
                    case "buff": var actor = world.Actor(value.GetProperty("actor").GetInt32())!; actor.Buff(value.GetProperty("template").GetInt32(), now, duration: value.GetProperty("duration").GetInt32()); break;
                    case "place": target.Position = new(value[0].GetDouble(), value[1].GetDouble()); target.Motion = null; break;
                    case "damage": target.Damage(npc, SourceDecimal.Parse(value.GetProperty("raw").GetString()!), now, value.GetProperty("school").GetString()!); break;
                    case "advance": break;
                    default: throw new InvalidDataException("Thao tác fixture vũ khí không hợp lệ.");
                }
                var expected = traces[i];
                var flights = world.PresentationSnapshot().Select(f => f.Fact).OfType<ProjectileFact>().OrderBy(f => f.Template).ThenBy(f => f.Destination.X).ThenBy(f => f.Destination.Y).ThenBy(f => f.Speed).ToArray();
                var ef = expected.GetProperty("flights").EnumerateArray().ToArray();
                check(target.Hp == SourceDecimal.Parse(expected.GetProperty("hp")[0].GetString()!) && npc.Hp == SourceDecimal.Parse(expected.GetProperty("hp")[1].GetString()!) &&
                    npc.Cooldowns[0] == expected.GetProperty("next").GetInt64() && flights.Length == ef.Length &&
                    flights.Zip(ef).All(p => p.First.Template == p.Second.GetProperty("template").GetInt32() && p.First.Speed == p.Second.GetProperty("speed").GetInt32() &&
                        p.First.Destination == new MapPoint(p.Second.GetProperty("end")[0].GetDouble(), p.Second.GetProperty("end")[1].GetDouble())),
                    $"PvE NPC{template} {kind}: actual source HP/iK/flight/cooldown checkpoint{i}");
            }
        }
    }
}
