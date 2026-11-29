using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class PveChapterOneWaveChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates"));
        var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        var data = new SourceCombatData(tables);
        var config = SourcePveBalanceConfig.Read(Path.Combine(root, "content/maps/pve-balance-source.json"));
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures/pve-chapter1-waves-source.json")));
        foreach (var c in fixture.RootElement.GetProperty("cases").EnumerateArray())
        {
            int map = c.GetProperty("map").GetInt32(); var removed = new List<int>(); var taken = new List<SourcePveSpawnTicket>();
            var definition = maps.Get(map).Script!.Pve!;
            var planner = new SourcePveChapterOneWaves(map, definition, removed.Add);
            var balance = new SourcePveBalance(data, map, config);
            var ops = c.GetProperty("ops").EnumerateArray().ToArray(); var states = c.GetProperty("states").EnumerateArray().ToArray();
            for (int i = 0; i < ops.Length; i++)
            {
                var op = ops[i]; long now = op.GetProperty("now").GetInt64(); var arg = op.GetProperty("arg");
                IReadOnlyList<SourcePveSpawnTicket> spawned = [];
                switch (op.GetProperty("kind").GetString())
                {
                    case "start": planner.Start(now); break;
                    case "stage": planner.BeginStage(arg.GetInt32(), now); break;
                    case "zone": planner.EnterZone(arg.GetInt32(), now); break;
                    case "bridge": planner.ReleaseBridge(now); break;
                    case "commands": planner.Commands(arg.EnumerateArray().Select(x => new SourcePveCommand(x[0].GetInt32(), x[1].GetInt32(), x[2].GetDouble(), x[3].GetString()!)).ToArray(), now); break;
                    case "due": spawned = planner.TakeDue(now); taken.AddRange(spawned); break;
                    case "death": planner.Died(taken[arg.GetInt32()], now); break;
                    default: throw new InvalidDataException("Thao tác fixture không được hỗ trợ.");
                }
                var s = states[i];
                bool Tickets(IReadOnlyList<SourcePveSpawnTicket> actual, JsonElement expected)
                {
                    var rows = expected.EnumerateArray().ToArray();
                    return actual.Count == rows.Length && actual.Zip(rows).All(p => p.First.Rule == p.Second.GetProperty("rule").GetInt32() &&
                        p.First.Template == p.Second.GetProperty("template").GetInt32() && p.First.Remaining == p.Second.GetProperty("remaining").GetInt32() &&
                        p.First.Loop == p.Second.GetProperty("loop").GetBoolean() && p.First.Due == p.Second.GetProperty("spawn_due_at").GetInt64());
                }
                check(planner.Stage == s.GetProperty("stage").GetInt32() && planner.Bridge == s.GetProperty("bridge").GetBoolean() && planner.BossDead == s.GetProperty("bossDead").GetBoolean() &&
                    planner.Active.SequenceEqual(s.GetProperty("active").EnumerateArray().Select(x => x.GetInt32())) &&
                    planner.Zones.Order().SequenceEqual(s.GetProperty("zones").EnumerateArray().Select(x => x.GetInt32())) &&
                    removed.SequenceEqual(s.GetProperty("removed").EnumerateArray().Select(x => x.GetInt32())) &&
                    Tickets(planner.Pending, s.GetProperty("pending")) && Tickets(spawned, s.GetProperty("spawned")) &&
                    planner.DamageTotal(balance) == SourceDecimal.Parse(s.GetProperty("damageTotal").GetString()!),
                    $"PvE{map}: original chapter1 wave state step{i} {op.GetProperty("kind").GetString()}");
            }
            var fresh = new SourcePveChapterOneWaves(map, definition, _ => { });
            check(fresh.Stage == 0 && fresh.Active.Count == 0 && fresh.Pending.Count == 0 && fresh.Zones.Count == 0,
                $"PvE{map}: next run uses clean state and never mutates cached source definitions");
        }
    }
}
