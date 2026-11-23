using BangBang.Application;
using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class MapNextChecks
{
    private sealed class Probe(SourceActorState actor) : SourceBattleKit(actor)
    {
        public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { { 0, 1 }, { 1, 2 }, { 2, 3 }, { 10, 4 } };
        public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { }
        public override void Event(SourceKitEvent value, long now) { }
        public override bool Piercing(SourceFlight flight) => false;
        public override void Hit(SourceFlight flight, SourceActorState target, long now) { }
    }
    private sealed class MemoryProfiles(IReadOnlyDictionary<string, PlayerProfileSnapshot> rows) : IPlayerProfiles
    {
        public PlayerProfileSnapshot Get(string username) => rows[username];
        public IReadOnlyList<BangBang.Contracts.NativeNotification>? Receipt(string username, string operationId) => null;
        public ProfileCommandResult Execute(string username, BangBang.Contracts.ProfileCommand request, string fingerprint, Func<PlayerState, IReadOnlyList<BangBang.Contracts.NativeNotification>> mutate) => throw new InvalidOperationException("No account writes in map flow tests");
    }
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates")); var data = new SourceCombatData(tables); var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures/map-next-source.json")));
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
                    case "cast": var cast = action.GetProperty("value"); actor.Kit.Cast(cast.GetProperty("slot").GetInt32(), actor.PositionAt(now), Point(cast.GetProperty("dest")), cast.GetProperty("target").GetInt32(), now); break;
                    case "grant": SourceBattleLevels.Grant(actor, action.GetProperty("value").GetInt32(), now); break;
                    case "followwind": actor.Position = w.Actors.First(a => a.Info.Wind is not null).PositionAt(now); actor.Motion = null; break;
                    case "place": actor.Position = Point(action.GetProperty("value")); actor.Motion = null; break;
                    case "escort": var cow = w.Actors.First(a => a.Info.Objective?.Kind == SourceObjectiveKind.Cow); actor.Position = cow.PositionAt(now); actor.Motion = null; break;
                    case "buff": var buff = action.GetProperty("value"); actor.Buff(buff.GetProperty("template").GetInt32(), now, w.Actor(buff.TryGetProperty("target", out var buffTarget) ? buffTarget.GetInt32() : actor.Id), duration: buff.GetProperty("duration").GetInt32()); break;
                    case "stealth": actor.Buff(358902, now, duration: 2000); break;
                    case "vanish": actor.Hidden = true; actor.Immune = true; break;
                    case "damage": var damage = action.GetProperty("value"); actor.Damage(w.Actor(damage.GetProperty("target").GetInt32())!, SourceDecimal.Parse(damage.GetProperty("raw").GetString()!), now, "true"); break;
                    case "kill_turret": w.Actor(3 - actor.Id)!.Damage(w.Actor((3 << 26) | c.GetProperty("turret").GetInt32())!, 10000000, now, "true"); break;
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
                    Equal(actual.MaxHp == SourceDecimal.Parse(row.GetProperty("maximum").GetString()!), $"actor{id} maximum {actual.MaxHp} != {row.GetProperty("maximum")}");
                    Equal(actual.BaseStat("iAttack") == SourceDecimal.Parse(row.GetProperty("attack").GetString()!), $"actor{id} attack {actual.BaseStat("iAttack")} != {row.GetProperty("attack")}");
                    Equal(actual.BattleLevel == row.GetProperty("level").GetInt32() && actual.BattleExperience == row.GetProperty("exp").GetInt32(), $"actor{id} battle level/experience");
                    foreach (var cd in row.GetProperty("cooldowns").EnumerateObject()) Equal(actual.Cooldowns[int.Parse(cd.Name)] == cd.Value.GetInt64(), $"actor{id} cooldown{cd.Name}");
                    Equal(actual.Generation == row.GetProperty("generation").GetInt32(), $"actor{id} generation"); Equal(SourceBattleMap.Distance(actual.PositionAt(now), Point(row.GetProperty("position"))) < 1e-8, $"actor{id} position");
                }
                foreach (var row in trace.GetProperty("turrets").EnumerateArray())
                {
                    int id = row.GetProperty("id").GetInt32(); var status = ((SourceMapObjectKit)w.Actor(id)!.Kit).TurretState!;
                    Equal(status.Hits == row.GetProperty("hits").GetInt32() && status.Next == row.GetProperty("next").GetInt64() && status.Serial == row.GetProperty("serial").GetInt32(), $"turret{id} counters actual={status}");
                    var target = row.GetProperty("target"); Equal(target.ValueKind == JsonValueKind.Null ? status.Target is null : status.Target == new ActorLife(target[0].GetInt32(), target[1].GetInt32()), $"turret{id} target life");
                }
                var shots = w.PresentationSnapshot().Select(e => e.Fact).OfType<ProjectileFact>().OrderBy(f => f.Id).ToArray(); var expectedShots = trace.GetProperty("projectiles").EnumerateArray().ToArray(); Equal(shots.Length == expectedShots.Length, $"projectile count {shots.Length}!={expectedShots.Length}");
                for (int n = 0; n < shots.Length; n++) { var s = shots[n]; var e = expectedShots[n]; Equal(s.Id == e.GetProperty("id").GetUInt32() && s.Owner == e.GetProperty("owner").GetInt32() && s.Template == e.GetProperty("template").GetInt32() && s.Destination == Point(e.GetProperty("end")) && s.Speed == e.GetProperty("speed").GetInt32(), $"projectile{n} source identity/aim/speed"); }
                foreach (var row in mode.Rows) Equal(row.Stats.SequenceEqual(trace.GetProperty("stats").GetProperty(row.Actor.ToString()).EnumerateArray().Select(v => v.GetInt32())), $"actor{row.Actor} score stats");
                Equal(mode.Score(1) == trace.GetProperty("scores")[0].GetInt32() && mode.Score(2) == trace.GetProperty("scores")[1].GetInt32(), "camp scores");
                var samples = trace.GetProperty("cooldown_samples"); var sampleActor = w.Actor(1)!;
                Equal(sampleActor.SkillCooldown(8000, 0) == samples[0].GetInt64() && sampleActor.SkillCooldown(8000, 1) == samples[1].GetInt64() && sampleActor.SkillCooldown(8000) == samples[2].GetInt64() && SourceBattleLevels.Cooldown(sampleActor, 8000, SourceDecimal.Parse("-.1")) == samples[3].GetInt64(), "source battle cooldown combines level and equipped rate additively");
                Equal(mode.Finished == trace.GetProperty("finished").GetBoolean(), "finished");
                if (mode.Finished) Equal(mode.Result!.Winner == trace.GetProperty("winner").GetInt32(), "winner");
                var actualFlags = mode.Snapshot(now).OfType<MatchFlagsFact>().SingleOrDefault()?.Flags ?? []; var expectedFlags = trace.GetProperty("flags").EnumerateArray().ToArray(); Equal(actualFlags.Count == expectedFlags.Length, "flags count");
                for (int n = 0; n < actualFlags.Count; n++) { var f = actualFlags[n]; var e = expectedFlags[n]; Equal(f.Index == e[0].GetInt32() && f.Camp == e[1].GetInt32() && f.Locked == e[2].GetInt32() && f.Progress == e[3].GetInt32(), $"flag{n} state"); }
                w.Drain();
            }
            check(true, $"{name}: {actions.Length} actual Python projectile/HP/target-life/streak/capture checkpoints match");
        }

        SourceBattleArena ContractWorld(int tank = 10000019)
        {
            var d = maps.Get(12); var m = new SourceBattleMap(d);
            SourceActorInfo[] actors = [new(1, 30000001, "Progression", tank, 6, 1, m.Spawn(1)), new(2, 30000002, "Opponent", 10000019, 6, 2, m.Spawn(2))];
            return new(m, data, actors, 1000, SourceKitRegistry.Create, () => .9, a => new SourcePkController(a, d.Script!.Flags, d.Script.Portals, installObjects: true));
        }
        var levelWorld = ContractWorld(); levelWorld.Advance(4000); var player = levelWorld.Actor(1)!; var garage = player.Info.TankLevel;
        player.Position = levelWorld.Map.Script!.AirDrops[^1]; levelWorld.Advance(61000); check(player.BattleLevel == 1, "Base EXP air drop cannot be collected on its spawn tick");
        levelWorld.Advance(61050); check(player.BattleExperience > 0 || player.BattleLevel > 1, "Base30110 air drop grants actual battle experience on the next map tick");
        check(player.Info.TankLevel == garage, "Battle progression never changes owned garage level");
        var facts = levelWorld.Drain(); check(facts.Any(e => e.Fact is BattleExperienceFact && e.OnlyViewer == 1) && !NativeBattlePresentation.ForViewer(levelWorld, 2, 1001, facts).Any(f => f.MessageId == 1585), "Battle experience remains viewer-private");
        check(NativeBattlePresentation.Actor(player, levelWorld.Now).BattleLevel == player.BattleLevel && NativeBattlePresentation.Actor(player, levelWorld.Now).BattleExp == player.BattleExperience, "Entry and reconnect expose current battle level and EXP");
        var charged = ContractWorld(10000077); charged.Advance(4000); SourceBattleLevels.Grant(charged.Actor(1)!, 20000, 4000);
        check(charged.Actor(1)!.SkillCooldown(8000, 2) == 8000 && charged.Actor(1)!.SkillCooldown(8000) < 8000, "Battle cooldown reduction changes refills but preserves a charged slot's use lock");
        var form = ContractWorld(10000082); form.Advance(4000); var nezha = form.Actor(1)!; var origin = nezha.MaxHp; var pos = nezha.PositionAt(4000);
        nezha.Kit.Cast(2, pos, new(pos.X + 24, pos.Y), 0, 4001); form.Advance(5101); var before = nezha.MaxHp;
        SourceBattleLevels.Grant(nezha, 150, 5101); var scaled = nezha.MaxHp;
        check(scaled > before && nezha.Kit.Status(0, 5101).Skill == 356601, "Nezha can gain a battle level while transformed");
        form.Advance(17101); check(nezha.MaxHp == scaled && nezha.MaxHp > origin, "Nezha form ending preserves the leveled untransformed health baseline");

        var queue = new NativeOutputQueue(); var initial = Enumerable.Range(1, 400).Select(i => new BangBang.Contracts.SixcubeFrame((ushort)i, new byte[32])).ToArray();
        check(queue.TryWriteBatch(initial) && queue.TryWrite(new(700, [])), "A400-frame map entry is queued atomically without exhausting the128batch slots");
        var received = new List<int>(); while (queue.Reader.TryRead(out var packet)) received.Add(packet.MessageId);
        check(received.SequenceEqual(Enumerable.Range(1, 400).Append(700)) && queue.PendingBytes == 0, "Atomic map entry preserves every NPC/packet and order, and releases its byte budget");
        check(queue.TryWrite(new(1, new byte[1024 * 1024])) && !queue.TryWriteBatch([new(2, new byte[1024 * 1024])]) && queue.PendingBytes <= NativeOutputQueue.ByteLimit, "Slow-client queue remains bounded by pending bytes without partial batch publication");
        while (queue.Reader.TryRead(out _)) { }
        queue.TryComplete(); check(queue.Reader.Completion.IsCompleted && queue.PendingBytes == 0, "Drained completed output releases all pending memory");
    }
}
