using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class PveChapterWaveChecks
{
    private sealed record Actor(int Id, int Point, int Template) { public bool Alive { get; set; } = true; }
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates"));
        var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures/pve-chapter-waves-source.json")));
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            int map = c.GetProperty("map").GetInt32(); var definition = maps.Get(map).Script!.Pve!;
            var removed = new List<int>(); var retired = new List<(int Id, int Point, int Template)>(); var actors = new List<Actor>();
            var planner = new SourcePveChapterWaves(map, definition, removed.Add, (point, templates) =>
            {
                foreach (var actor in actors.Where(a => a.Alive && a.Point == point && templates.Contains(a.Template)))
                { actor.Alive = false; retired.Add((actor.Id, actor.Point, actor.Template)); }
            });
            var ops = c.GetProperty("ops").EnumerateArray().ToArray(); var states = c.GetProperty("states").EnumerateArray().ToArray();
            for (int i = 0; i < ops.Length; i++)
            {
                var op = ops[i]; long now = op.GetProperty("now").GetInt64(); var arg = op.GetProperty("arg");
                IReadOnlyList<SourcePveSpawnTicket> spawned = [];
                switch (op.GetProperty("kind").GetString())
                {
                    case "schedule": planner.Schedule(arg.GetInt32(), now, op.GetProperty("triggered").GetBoolean()); break;
                    case "stage": planner.BeginStage(arg.GetInt32(), now); break;
                    case "zone": planner.RememberZone(arg.GetInt32()); break;
                    case "escort": planner.SetEscortCount(arg.GetInt32()); break;
                    case "commands": planner.Commands(arg.EnumerateArray().Select(x => new SourcePveCommand(x[0].GetInt32(), x[1].GetInt32(), x[2].GetDouble(), x[3].GetString()!)).ToArray(), now); break;
                    case "due":
                        spawned = planner.TakeDue(now);
                        foreach (var s in spawned) actors.Add(new(actors.Count + 1, definition.Spawns[s.Rule].Point, s.Template));
                        break;
                    default: throw new InvalidDataException("Thao tác planner không hợp lệ.");
                }
                var s0 = states[i];
                bool Ints(string name, IEnumerable<int> values) => values.SequenceEqual(s0.GetProperty(name).EnumerateArray().Select(x => x.GetInt32()));
                bool Tickets(IReadOnlyList<SourcePveSpawnTicket> actual, string name)
                {
                    var expected = s0.GetProperty(name).EnumerateArray().ToArray();
                    return actual.Count == expected.Length && actual.Zip(expected).All(p => p.First.Rule == p.Second.GetProperty("rule").GetInt32() &&
                        p.First.Template == p.Second.GetProperty("template").GetInt32() && p.First.Remaining == p.Second.GetProperty("remaining").GetInt32() &&
                        p.First.Loop == p.Second.GetProperty("loop").GetBoolean() && p.First.Due == p.Second.GetProperty("spawn_due_at").GetInt64());
                }
                var expectedRetired = s0.GetProperty("retired").EnumerateArray().ToArray();
                check(planner.Stage == s0.GetProperty("stage").GetInt32() && Ints("active", planner.Active) && Ints("stopped", planner.Stopped) &&
                    Ints("disabled", planner.DisabledZones) && Ints("deferred", planner.DeferredBoss) && Ints("removed", removed) &&
                    Tickets(planner.Pending, "pending") && Tickets(spawned, "spawned") && retired.Count == expectedRetired.Length &&
                    retired.Zip(expectedRetired).All(p => p.First.Id == p.Second[0].GetInt32() && p.First.Point == p.Second[1].GetInt32() && p.First.Template == p.Second[2].GetInt32()),
                    $"PvE{map} chapter{planner.Chapter}: exact source phase state{i} {op.GetProperty("kind").GetString()}");
            }
            var fresh = new SourcePveChapterWaves(map, definition, _ => { }, (_, _) => { });
            check(fresh.Active.Count == 0 && fresh.Pending.Count == 0 && fresh.Stopped.Count == 0 && fresh.Stage == 0,
                $"PvE{map}: phase state is isolated between runs");
        }
    }
}
