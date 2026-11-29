using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class PveAmbushMissionChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates"));
        var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures/pve-201-mission-source.json")));
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            var mission = new SourcePveAmbushMission(maps.Get(201).Script!.Pve!, 1000);
            check(mission.IntroUntil == 4000 && mission.Deadline == 904000, "PvE201: source intro3s then900s mission limit");
            var ops = c.GetProperty("ops").EnumerateArray().ToArray(); var states = c.GetProperty("states").EnumerateArray().ToArray();
            for (int i = 0; i < ops.Length; i++)
            {
                var op = ops[i]; long now = op.GetProperty("now").GetInt64();
                switch (op.GetProperty("kind").GetString())
                {
                    case "ambush": mission.Ambush(); break;
                    case "tick": var p = op.GetProperty("position"); mission.Tick(now, new(p[0].GetDouble(), p[1].GetDouble()), op.GetProperty("alive").GetBoolean(), op.GetProperty("stasis").GetBoolean()); break;
                    case "npc-death": mission.NpcDied(op.GetProperty("point").GetInt32(), op.GetProperty("template").GetInt32(), now); break;
                    case "player-death": mission.PlayerDied(now); break;
                    case "timeout": mission.Timeout(now); break;
                    default: throw new InvalidDataException("Thao tác nhiệm vụ không hợp lệ.");
                }
                var s = states[i]; var pending = s.GetProperty("pending").EnumerateArray().ToArray();
                check(mission.Stage == s.GetProperty("stage").GetString() && mission.Triggered == s.GetProperty("triggered").GetBoolean() &&
                    mission.Lives == s.GetProperty("lives").GetInt32() && mission.Deaths == s.GetProperty("deaths").GetInt32() && mission.Kills == s.GetProperty("kills").GetInt32() &&
                    mission.Finished == s.GetProperty("finished").GetBoolean() && mission.Won == s.GetProperty("won").GetBoolean() && mission.ElapsedSeconds == s.GetProperty("elapsed").GetInt32() &&
                    mission.Pending.Count == pending.Length && mission.Pending.Zip(pending).All(t => t.First.Point == t.Second.GetProperty("point").GetInt32() &&
                        t.First.Template == t.Second.GetProperty("template").GetInt32() && t.First.Due == t.Second.GetProperty("spawn_due_at").GetInt64()),
                    $"PvE201 mission {c.GetProperty("name").GetString()}: source state step{i}");
                var changes = mission.Drain(); var expected = s.GetProperty("changes").EnumerateArray().ToArray();
                bool Equal(SourcePveMissionChange a, JsonElement e) => a switch
                {
                    SourcePveSpawnChange spawn => e.GetProperty("kind").GetString() == "spawn" && spawn.Point == e.GetProperty("point").GetInt32() && spawn.Template == e.GetProperty("template").GetInt32(),
                    SourcePveRemoveChange remove => e.GetProperty("kind").GetString() == "remove" && remove.Instance == e.GetProperty("instance").GetInt32(),
                    SourcePveLifeChange life => e.GetProperty("kind").GetString() == "life" && life.Lives == e.GetProperty("lives").GetInt32(),
                    SourcePveFinishChange finish => e.GetProperty("kind").GetString() == "finish" && finish.Won == e.GetProperty("won").GetBoolean() && finish.Seconds == e.GetProperty("seconds").GetInt32() && finish.Lives == e.GetProperty("lives").GetInt32(),
                    _ => false
                };
                check(changes.Count == expected.Length && changes.Zip(expected).All(t => Equal(t.First, t.Second)),
                    $"PvE201 mission {c.GetProperty("name").GetString()}: source ordered actor/door/life/finish effects step{i}");
            }
        }
    }
}
