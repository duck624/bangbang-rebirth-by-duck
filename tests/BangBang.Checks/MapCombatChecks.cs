using BangBang.Application;
using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class MapCombatChecks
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
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures/map-combat-source.json")));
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
                    case "place": actor.Position = Point(action.GetProperty("value")); actor.Motion = null; break;
                    case "escort": var cow = w.Actors.First(a => a.Info.Objective?.Kind == SourceObjectiveKind.Cow); actor.Position = cow.PositionAt(now); actor.Motion = null; break;
                    case "buff": var buff = action.GetProperty("value"); actor.Buff(buff.GetProperty("template").GetInt32(), now, w.Actor(buff.GetProperty("target").GetInt32()), duration: buff.GetProperty("duration").GetInt32()); break;
                    case "stealth": actor.Buff(358902, now, duration: 2000); break;
                    case "vanish": actor.Hidden = true; actor.Immune = true; break;
                    case "damage": var damage = action.GetProperty("value"); actor.Damage(w.Actor(damage.GetProperty("target").GetInt32())!, SourceDecimal.Parse(damage.GetProperty("raw").GetString()!), now, "true", allowFriendly: true); break;
                    case "kill_turret": w.Actor(3 - actor.Id)!.Damage(w.Actor((3 << 26) | c.GetProperty("turret").GetInt32())!, 10000000, now, "true", allowFriendly: true); break;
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
                var actualFlags = mode.Snapshot(now).OfType<MatchFlagsFact>().SingleOrDefault()?.Flags ?? []; var expectedFlags = trace.GetProperty("flags").EnumerateArray().ToArray(); Equal(actualFlags.Count == expectedFlags.Length, "flags count");
                for (int n = 0; n < actualFlags.Count; n++) { var f = actualFlags[n]; var e = expectedFlags[n]; Equal(f.Index == e[0].GetInt32() && f.Camp == e[1].GetInt32() && f.Locked == e[2].GetInt32() && f.Progress == e[3].GetInt32(), $"flag{n} state"); }
                w.Drain();
            }
            check(true, $"{name}: {actions.Length} actual Python projectile/HP/target-life/streak/capture checkpoints match");
        }
        var builds = new FrozenBuildRules(tables, new CrystalRules(tables), new HelperRules(tables));
        foreach (int map in new[] { 9, 10, 18, 20, 36, 37, 12, 14, 35, 50, 169, 170, 1, 17, 19, 21, 70 })
        {
            var room = new MatchRoom(123456, "Map flow", map, 3, 2, 30000001);
            var profiles = new Dictionary<long, PlayerProfileSnapshot>();
            for (int i = 1; i <= 10; i++)
            {
                long account = 30000000 + i; int camp = i <= 5 ? 1 : 2; var tank = new OwnedTank { Uuid = "map-" + i, TankId = 10000019, Level = 6, ExternalId = 102 };
                var state = new PlayerState { Name = "Map " + i, Tanks = [tank], SelectedTankId = tank.TankId }; profiles[account] = new(account, "map_" + i, state);
                room.Add(new(account, state.Name, 0, tank, i), camp); if (i > 1) room.Ready(account, true);
            }
            foreach (var account in profiles.Keys) room.Ready(account, true);
            room.Begin(30000001, 1000); foreach (var account in profiles.Keys) room.Lock(account);
            var match = new NativeBattleSession(room, profiles, maps, data, builds, 1000); room.Start(1000);
            int entered = 0;
            foreach (var account in profiles.Keys) { match.Loaded(account, 0, 100); entered += match.Enter(account, 1000).Count; }
            check(entered == 10 && match.World!.Actors.Count(a => a.Info.Summon is null) == 10, $"Map{map}: ten-human barrier binds all independent actor identities");
            var world = match.World!; world.Advance(4050); var entry = match.Entry(30000001);
            foreach (var objective in world.Actors.Where(a => a.Info.Objective is not null))
            {
                int addIndex = entry.ToList().FindIndex(f => f.MessageId == 1556 && System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(f.Payload.AsSpan(4)) == (uint)objective.Id);
                int buffIndex = entry.ToList().FindIndex(f => f.MessageId == 1558 && System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(f.Payload) == (uint)objective.Id);
                check(addIndex >= 0 && (buffIndex < 0 || addIndex < buffIndex), $"Map{map}: reconnect creates objective before its buff references");
            }
            check(entry.Any(f => f.MessageId == 1561) && entry.Any(f => f.MessageId == 1556), $"Map{map}: entry carries real stats and map NPCs");
            world.Advance(world.Match!.Deadline); var result = world.Drain().Select(e => e.Fact).OfType<MatchResultFact>().Single();
            check(world.Match.Finished && result.MapId == map && match.Entry(30000001).Any(f => f.MessageId == 1708), $"Map{map}: source deadline commits one result and reconnect restores it");
            var hp = world.Actor(1)!.Hp; world.Actor(2)!.Damage(world.Actor(1)!, 100000, world.Now + 1, "true"); world.Advance(world.Now + 10000);
            check(world.Actor(1)!.Hp == hp && !world.Drain().Any(e => e.Fact is MatchResultFact), $"Map{map}: finished result never runs damage or settles twice");
            room.End(); foreach (var account in profiles.Keys.Where(a => a != room.Owner)) room.Ready(account, true); room.Begin(room.Owner, 1000000); foreach (var account in profiles.Keys) room.Lock(account);
            var next = new NativeBattleSession(room, profiles, maps, data, builds, 1000000); room.Start(1000000); foreach (var account in profiles.Keys) { next.Loaded(account, 0, 100); next.Enter(account, 1000000); }
            check(next.World is not null && next.World.Match?.Finished == false && next.World.Actor(1)!.Hp == next.World.Actor(1)!.MaxHp, $"Map{map}: next match constructs clean state without restarting server");
        }
        foreach (var (mode, map) in new[] { ("occupy_tomb", 9), ("occupy_freight", 10), ("occupy_military", 37), ("pk_totem", 18), ("pk_cow", 20), ("pk_mine", 36), ("base_mineral", 12), ("base_ruins", 14), ("pk_fortress", 35), ("base_town", 50), ("base_polar", 169), ("occupy_quicksand", 170), ("pk_maya", 1), ("pk_fastfood", 17), ("pk_robo", 19), ("pk_lightning", 21), ("escort_bomb", 70) })
        {
            var records = new Dictionary<string, PlayerProfileSnapshot>();
            for (int i = 1; i <= 2; i++)
            {
                var tank = new OwnedTank { Uuid = "flow-" + i, TankId = 10000019, ExternalId = 102, Level = 6 };
                var state = new PlayerState { Name = "Flow " + i, SelectedTankId = tank.TankId, Tanks = [tank], BotSetup = new() { Mode = mode, Allies = [], Enemies = [] } };
                records["flow" + i] = new(30000000 + i, "flow" + i, state);
            }
            var hub = new NativeRooms(new MemoryProfiles(records), new FileCatalog(Path.Combine(root, "content/catalog.json")), tables, maps, data, builds); long now = 1000;
            var host = hub.Connect("flow1", now); var guest = hub.Connect("flow2", now);
            BangBang.Contracts.SixcubeFrame[] Read(NativePeer peer) { var frames = new List<BangBang.Contracts.SixcubeFrame>(); while (peer.Output.Reader.TryRead(out var frame)) frames.Add(frame); return frames.ToArray(); }
            void Clear() { Read(host); Read(guest); }
            void Send(NativePeer peer, ushort id, Action<BangBang.Contracts.NativeWriter> body) { using var w = new BangBang.Contracts.NativeWriter(); body(w); hub.Handle(peer, new(id, w.Bytes()), now); }
            int Start()
            {
                Clear(); Send(host, 600, w => w.U8(1).U8(3).U32(map).U32(0).String("Source flow").U32(0)); var enter = Read(host).Single(f => f.MessageId == 1700); int scene = new BangBang.Contracts.NativeReader(enter.Payload).Id();
                Send(guest, 601, w => w.U32(scene).U8(2).U8(3).U32(map).U32(0).U32(0)); Clear(); Send(guest, 602, w => w.U8(2).U32(0)); Clear(); Send(host, 610, w => w.U8(2)); Clear();
                Send(host, 614, w => w.U32(scene)); Send(guest, 614, w => w.U32(scene)); Clear();
                Send(host, 605, w => w.U32(scene).U32(host.Id).U32(0).U32(100)); Send(guest, 605, w => w.U32(scene).U32(guest.Id).U32(0).U32(100)); Clear();
                Send(host, 552, w => w.U32(scene)); Send(guest, 552, w => w.U32(scene));
                check(Read(host).Any(f => f.MessageId == 1561) && Read(guest).Any(f => f.MessageId == 1561), $"Map{map}: real NativeRooms load barrier publishes source scene to both peers"); return scene;
            }
            int old = Start(); Send(host, 613, _ => { }); check(Read(host).Any(f => f.MessageId == 1501), $"Map{map}: result acknowledgement rejected while match is active"); Clear();
            bool hostResult = false, guestResult = false;
            long deadline = now + SourcePkRules.For(map).Seconds * 1000;
            while (now < deadline)
            {
                now = Math.Min(deadline, now + 50); hub.Tick(now, e => throw new Exception("Map flow tick failed", e)); hostResult |= Read(host).Any(f => f.MessageId == 1708); guestResult |= Read(guest).Any(f => f.MessageId == 1708);
            }
            check(hostResult && guestResult, $"Map{map}: native room broadcasts committed settlement to both connected humans");
            Send(host, 613, _ => { }); check(Read(host).Any(f => f.MessageId == 1017) && !hub.Presence("flow1").InRoom, $"Map{map}: C613 returns host to lobby after source result");
            Send(guest, 613, _ => { }); check(Read(guest).Any(f => f.MessageId == 1017) && !hub.Presence("flow2").InRoom, $"Map{map}: C613 returns guest and releases the old match");
            now += 1000; int next = Start(); check(next != old, $"Map{map}: same peers create, join and enter a new room after results"); hub.Logout("flow1"); hub.Logout("flow2");
        }
    }
}
