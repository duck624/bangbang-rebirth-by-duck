using BangBang.Application;
using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class MapLastChecks
{
    private sealed class Probe(SourceActorState actor) : SourceBattleKit(actor)
    {
        public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { { 0, 1 }, { 1, 2 }, { 2, 3 }, { 10, 4 } };
        public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { }
        public override void Event(SourceKitEvent value, long now) { }
        public override bool Piercing(SourceFlight flight) => false;
        public override void Hit(SourceFlight flight, SourceActorState target, long now) { }
    }
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates")); var data = new SourceCombatData(tables); var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures/map-last-source.json")));
        static MapPoint Point(JsonElement p) => new(p[0].GetDouble(), p[1].GetDouble());
        foreach (var c in fixture.RootElement.GetProperty("cases").EnumerateArray())
        {
            int map = c.GetProperty("map").GetInt32(); string name = c.GetProperty("name").GetString()!; var poses = c.GetProperty("positions");
            SourceActorInfo[] infos = [new(1, 30000001, "Map 1", 10000019, 6, 1, Point(poses[0])), new(2, 30000002, "Map 2", 10000019, 6, 2, Point(poses[1]))];
            var definition = maps.Get(map); var w = new SourceBattleArena(new(definition), data, infos, 1000, a => new Probe(a), () => .9, a => new SourcePkController(a, definition.Script!.Flags, installObjects: true));
            var mode = (SourcePkController)w.Match!; var actions = c.GetProperty("actions").EnumerateArray().ToArray(); var traces = c.GetProperty("traces").EnumerateArray().ToArray();
            for (int i = 0; i < actions.Length; i++)
            {
                var action = actions[i]; long now = action.GetProperty("now").GetInt64(); w.Advance(now); var actor = w.Actor(action.GetProperty("actor").GetInt32())!;
                switch (action.GetProperty("kind").GetString())
                {
                    case "escort": var cart = w.Actors.First(a => a.Kit is SourceBombCartKit && a.Camp == actor.Camp); actor.Position = cart.PositionAt(now); actor.Motion = null; break;
                    case "place": actor.Position = Point(action.GetProperty("value")); actor.Motion = null; break;

                    case "buff": var buff = action.GetProperty("value"); actor.Buff(buff.GetProperty("template").GetInt32(), now, w.Actor(buff.TryGetProperty("target", out var buffTarget) ? buffTarget.GetInt32() : actor.Id), duration: buff.GetProperty("duration").GetInt32()); break;
                    case "stealth": actor.Buff(358902, now, duration: 2000); break;
                    case "vanish": actor.Hidden = true; actor.Immune = true; break;
                    case "damage": var damage = action.GetProperty("value"); actor.Damage(w.Actor(damage.GetProperty("target").GetInt32())!, SourceDecimal.Parse(damage.GetProperty("raw").GetString()!), now, damage.TryGetProperty("school", out var school) ? school.GetString()! : "true", allowFriendly: damage.TryGetProperty("friendly", out var friendly) && friendly.GetBoolean()); break;
                }
                var trace = traces[i];
                void Equal(bool ok, string field) { if (!ok) throw new Exception($"Map combat {name} step{i} time{now}: {field}"); }
                var expectedActors = trace.GetProperty("actors").EnumerateArray().ToArray(); Equal(w.Actors.Count == expectedActors.Length, "actor count");
                foreach (var row in expectedActors)
                {
                    int id = row.GetProperty("id").GetInt32(); var actual = w.Actor(id); Equal(actual is not null, $"actor{id} exists");
                    Equal(actual!.Hp == SourceDecimal.Parse(row.GetProperty("hp").GetString()!), $"actor{id} HP {actual.Hp} != {row.GetProperty("hp")}");
                    var expectedBuffs = row.GetProperty("buffs").EnumerateArray().ToArray(); var actualBuffs = actual.Buffs.Active(now).OrderBy(b => b.Template).ToArray();
                    Equal(expectedBuffs.Length == actualBuffs.Length, $"actor{id} buff count actual={string.Join(',', actualBuffs.Select(b => b.Template))}");
                    for (int b = 0; b < actualBuffs.Length; b++) Equal(actualBuffs[b].Template == expectedBuffs[b].GetProperty("template").GetInt32() && actualBuffs[b].Caster == expectedBuffs[b].GetProperty("caster").GetInt32() && actualBuffs[b].End == expectedBuffs[b].GetProperty("end").GetInt64(), $"actor{id} buff identity/expiry");
                    Equal(actual.MaxHp == SourceDecimal.Parse(row.GetProperty("maximum").GetString()!), $"actor{id} maximum");
                    Equal(actual.Generation == row.GetProperty("generation").GetInt32(), $"actor{id} generation"); Equal(SourceBattleMap.Distance(actual.PositionAt(now), Point(row.GetProperty("position"))) < 1e-8, $"actor{id} position actual={actual.PositionAt(now)} expected={Point(row.GetProperty("position"))} motion={actual.Motion}");
                }
                foreach (var row in trace.GetProperty("turrets").EnumerateArray())
                {
                    int id = row.GetProperty("id").GetInt32(); var status = ((SourceMapObjectKit)w.Actor(id)!.Kit).TurretState!;
                    Equal(status.Hits == row.GetProperty("hits").GetInt32() && status.Next == row.GetProperty("next").GetInt64() && status.Serial == row.GetProperty("serial").GetInt32(), $"turret{id} counters actual={status}");
                    var target = row.GetProperty("target"); Equal(target.ValueKind == JsonValueKind.Null ? status.Target is null : status.Target == new ActorLife(target[0].GetInt32(), target[1].GetInt32()), $"turret{id} target life");
                }
                var shots = w.PresentationSnapshot().Select(e => e.Fact).OfType<ProjectileFact>().OrderBy(f => f.Id).ToArray(); var expectedShots = trace.GetProperty("projectiles").EnumerateArray().ToArray(); Equal(shots.Length == expectedShots.Length, $"projectile count {shots.Length}!={expectedShots.Length} actual={System.Text.Json.JsonSerializer.Serialize(shots)}");
                for (int n = 0; n < shots.Length; n++) { var s = shots[n]; var e = expectedShots[n]; Equal(s.Id == e.GetProperty("id").GetUInt32() && s.Owner == e.GetProperty("owner").GetInt32() && s.Template == e.GetProperty("template").GetInt32() && s.Destination == Point(e.GetProperty("end")) && s.Speed == e.GetProperty("speed").GetInt32(), $"projectile{n} source identity/aim/speed actual={System.Text.Json.JsonSerializer.Serialize(s)} expected={e}"); }
                foreach (var row in mode.Rows) Equal(row.Stats.SequenceEqual(trace.GetProperty("stats").GetProperty(row.Actor.ToString()).EnumerateArray().Select(v => v.GetInt32())), $"actor{row.Actor} score stats");
                Equal(mode.Score(1) == trace.GetProperty("scores")[0].GetInt32() && mode.Score(2) == trace.GetProperty("scores")[1].GetInt32(), "camp scores");
                Equal(mode.Finished == trace.GetProperty("finished").GetBoolean(), "finished");
                if (mode.Finished) Equal(mode.Result!.Winner == trace.GetProperty("winner").GetInt32(), "winner");
                if (mode.Survival is { } survival) Equal(survival.Waiting == (trace.GetProperty("round_phase").GetString() == "result"), "survival phase");
                if (trace.TryGetProperty("progress", out var progress)) { var carts = w.Actors.Where(a => a.Kit is SourceBombCartKit).ToArray(); for (int n = 0; n < carts.Length; n++) Equal(Math.Abs(((SourceBombCartKit)carts[n].Kit).Progress(now) - progress[n].GetDouble()) < 1e-9, "cart progress"); }
                var actualFlags = mode.Snapshot(now).OfType<MatchFlagsFact>().SingleOrDefault()?.Flags ?? []; var expectedFlags = trace.GetProperty("flags").EnumerateArray().ToArray(); Equal(actualFlags.Count == expectedFlags.Length, "flags count");
                for (int n = 0; n < actualFlags.Count; n++) { var f = actualFlags[n]; var e = expectedFlags[n]; Equal(f.Index == e[0].GetInt32() && f.Camp == e[1].GetInt32() && f.Locked == e[2].GetInt32() && f.Progress == e[3].GetInt32(), $"flag{n} state"); }
                w.Drain();
            }
            check(true, $"{name}: {actions.Length} actual Python projectile/HP/target-life/streak/capture checkpoints match");
        }
        var cartDefinition = maps.Get(70); var cartMap = new SourceBattleMap(cartDefinition);
        var people = Enumerable.Range(1, 10).Select(i => new SourceActorInfo(i, 30000000 + i, "Escort " + i, 10000019, 6, i <= 5 ? 1 : 2, new(36, 36))).ToArray();
        var convoy = new SourceBattleArena(cartMap, data, people, 1000, a => new Probe(a), () => .9, a => new SourcePkController(a, cartDefinition.Script!.Flags, installObjects: true));
        convoy.Advance(4000); convoy.Drain(); var car = convoy.Actors.First(a => a.Kit is SourceBombCartKit && a.Camp == 1);
        foreach (var a in convoy.Actors.Where(a => a.Info.Summon is null && a.Camp == 1)) a.Position = car.PositionAt(4000);
        convoy.Advance(4050); var movement = convoy.Drain();
        check(movement.Any(e => e.Fact is PositionFact p && p.Owner == car.Id && p.Speed == 80) && convoy.Actor(1)!.HasBuff(7000051, 4050), "Escort: five allied humans grant source capped80speed and exact herder buff");
        var hp = car.Hp; convoy.Actor(1)!.Damage(car, 1000000, 4051, "true"); check(car.Hp == hp, "Escort: allied damage cannot kill the cart");
        foreach (var a in convoy.Actors.Where(a => a.Info.Summon is null && a.Camp == 2)) a.Position = car.PositionAt(4051);
        convoy.Advance(4100); check(car.Motion is null && car.HasBuff(7000056, 4100), "Escort: five-versus-five contested cart stops and emits contested state");
        convoy.Actor(6)!.Damage(car, 1000000, 4101, "true"); convoy.Advance(14100); check(!car.Alive, "Escort: destroyed cart cannot respawn before its ten-second clock");
        convoy.Advance(14101); check(car.Alive && car.Hp == 7500 && car.Generation == 1 && ((SourceBombCartKit)car.Kit).Progress(14101) == 0, "Escort: exact ten-second respawn restores HP, route origin and independent life");
        var foodDefinition=maps.Get(17);
        var food=new SourceBattleArena(new(foodDefinition),data,people.Take(1).Concat([people[5] with{ObjectId=2}]).ToArray(),1000,a=>new Probe(a),()=>.9,a=>new SourcePkController(a,installObjects:true));
        food.Advance(4000);food.Drain();var mascot=food.Actors.First(a=>a.Info.Robot?.Role==SourceRobotRole.Mascot&&a.Camp==1);
        food.Actor(2)!.Damage(mascot,1000000,4001,"true");food.Drain();food.Advance(34001);var revived=food.Drain();
        check(revived.Count(e=>e.Fact is ObjectAddedFact f&&f.Id==(uint)mascot.Id)==1&&mascot.HasBuff(249,34001),"FastFood: respawn publishes mascot once before restoring its persistent color");
    }
}
