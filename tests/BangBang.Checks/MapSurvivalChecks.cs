using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;

static class MapSurvivalChecks
{
    private sealed class Probe(SourceActorState actor) : SourceBattleKit(actor)
    {
        public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>();
        public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { }
        public override void Event(SourceKitEvent e, long now) { }
        public override bool Piercing(SourceFlight f) => false;
        public override void Hit(SourceFlight f, SourceActorState a, long now) { }
    }
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates")); var data = new SourceCombatData(tables); var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        SourceBattleArena World(int id, int count = 2, int kit = 0)
        {
            var d = maps.Get(id); var m = new SourceBattleMap(d);
            var actors = Enumerable.Range(1, count).Select(i => new SourceActorInfo(i, 30000000 + i, "Round " + i, i == 1 && kit > 0 ? kit : 10000019, 6, i <= count / 2 ? 1 : 2, m.Spawn(i <= count / 2 ? 1 : 2, (i - 1) % (count / 2)))).ToArray();
            return new(m, data, actors, 1000, a => a.Id == 1 && kit > 0 ? SourceKitRegistry.Create(a) : new Probe(a), () => .9, a => new SourcePkController(a, d.Script!.Flags, d.Script.Portals, installObjects: true));
        }
        var wire = new List<object>();
        foreach (int id in new[] { 30, 40 }) foreach (int count in new[] { 2, 10 })
        {
            var w = World(id, count); w.Advance(4000); w.Drain(); var mode = (SourcePkController)w.Match!; var old = w.Actor(1)!;
            var first = NativeBattlePresentation.Entry(w, 1, 1, 1001);
            foreach (var a in w.Actors.Where(a => a.Info.Summon is null && a.Camp == 2).ToArray()) old.Damage(a, 1000000, 4001, "true");
            w.Advance(4001); var win = w.Drain();
            check(mode.Survival!.Waiting && !w.InputAllowed && mode.Score(1) == 1 && mode.Score(2) == 0 && win.Count(e => e.Fact is MatchRoundWinnerFact) == 1, $"Survival{id}/{count}: last opponent awards exactly one trophy and locks inputs");
            var hp = old.Hp; var position = old.PositionAt(w.Now); w.Move(1, position, 3, 4002); w.Cast(1, 1, position, 0, 4003); w.Advance(9000);
            check(ReferenceEquals(old, w.Actor(1)) && old.Hp == hp && old.Motion is null && w.Drain().Count == 0, $"Survival{id}/{count}: five-second result freezes movement, events and duplicate settlement");
            old.Cooldowns[1] = 999999; old.Hidden = true; w.Advance(9001); var reset = w.Drain(); var fresh = w.Actor(1)!;
            check(!ReferenceEquals(old, fresh) && !ReferenceEquals(old.Kit, fresh.Kit) && fresh.Hp == fresh.MaxHp && !fresh.Hidden && fresh.Generation == 0 && fresh.Cooldowns[1] == 0, $"Survival{id}/{count}: reconstructs actors and kit state at next round");
            var frames = NativeBattlePresentation.ForViewer(w, 1, 1001, reset);
            check(reset.Count(e => e.Fact is MatchRoundResetFact) == 1 && frames.Any(f => f.MessageId == 1550) && frames.Any(f => f.MessageId == 1551) && frames.Any(f => f.MessageId == 1734) && !frames.Any(f => f.MessageId == 1586), $"Survival{id}/{count}: native reset restores self, opponents, map and round without re-entering scene");
            check(mode.Snapshot(w.Now).OfType<BuffAddedFact>().Count() == count * 3 && mode.Survival.Round == 2 && !w.InputAllowed, $"Survival{id}/{count}: next intro locks only player tanks and keeps trophy total");
            if (count == 2) wire.Add(new { map = id, initial = Frames(first), winner = Frames(NativeBattlePresentation.ForViewer(w, 1, 1001, win)), reset = Frames(frames), reconnect = Frames(NativeBattlePresentation.Entry(w, 1, 1, 1001)) });
            w.Advance(12001); w.Drain();
            check(w.InputAllowed && w.Actors.Count(a => a.Info.Summon is null && a.Alive) == count && mode.Rows.Sum(r => r.Stats[0]) == count / 2, $"Survival{id}/{count}: fresh round opens controls with full lives and retained match statistics");
            foreach (var a in w.Actors.Where(a => a.Info.Summon is null && a.Camp == 2).ToArray()) fresh.Damage(a, 1000000, 12002, "true");
            w.Advance(12002); w.Drain(); w.Advance(17002); var end = w.Drain();
            check(mode.Finished && mode.Result!.Winner == 1 && mode.Result.Camp1 == 2 && end.Count(e => e.Fact is MatchResultFact) == 1, $"Survival{id}/{count}: two trophies settle match once after result delay");
            w.Advance(999999); check(w.Drain().Count == 0, $"Survival{id}/{count}: settled match cannot restart a round");
        }
        foreach (int id in new[] { 30, 40 })
        {
            var draw = World(id); draw.Advance(4000); draw.Drain(); foreach (var a in draw.Actors.Where(a => a.Info.Summon is null).ToArray()) a.Damage(a, a.Hp + 1, 4001, "true", allowFriendly: true); draw.Advance(4001);
            var mode = (SourcePkController)draw.Match!; var facts = draw.Drain();
            check(mode.Survival!.Waiting && mode.Score(1) == 0 && mode.Score(2) == 0 && !facts.Any(e => e.Fact is MatchRoundWinnerFact), $"Survival{id}: simultaneous elimination draws without a trophy");
            draw.Advance(9001); check(!mode.Finished && mode.Survival.Round == 1 && mode.Snapshot(9001).OfType<MatchRoundFact>().Single().Number == 1, $"Survival{id}: drawn round replays same trophy number");
            var timeout = World(id); timeout.Advance(4000); timeout.Actor(1)!.Position = new(1092, id == 40 ? 840 : 852); timeout.Actor(2)!.Position = new(1092, id == 40 ? 840 : 852); timeout.Actor(1)!.Damage(timeout.Actor(1)!, 100, 4001, "true", allowFriendly: true); timeout.Advance(timeout.Match!.Deadline);
            check(((SourcePkController)timeout.Match).Score(2) == 1, $"Survival{id}: timeout compares exact HP fractions after equal alive count");
        }
        // Every kit is rebuilt by its own constructor, including transformations,
        // charged slots, borrowed skills and once-per-life passives.
        foreach (var cap in SourceKitRegistry.Capabilities)
        {
            var w = World(30, kit: cap.TankId); w.Advance(4000); var old = w.Actor(1)!; var pos = old.PositionAt(4000);
            if (old.Kit.Slots.ContainsKey(2)) w.Cast(1, 2, new(pos.X + 96, pos.Y), 0, 4001);
            w.Advance(4501); old.Cooldowns[0] = 999999; old.Cooldowns[1] = 999999; old.Hidden = true;
            w.Actor(2)!.Damage(w.Actor(2)!, 1000000, 4502, "true", allowFriendly: true); w.Advance(4502); w.Drain(); w.Advance(9502); var fresh = w.Actor(1)!; var clean = World(30, kit: cap.TankId).Actor(1)!;
            check(!ReferenceEquals(old.Kit, fresh.Kit) && fresh.Kit.GetType() == clean.Kit.GetType() && fresh.Hp == clean.Hp && fresh.MaxHp == clean.MaxHp && !fresh.Hidden && fresh.Cooldowns[0] == 0 && fresh.Cooldowns[1] == 0, $"Survival kit {cap.Name}: independent constructor restores health, form and cooldown state");
        }
        Directory.CreateDirectory(Path.Combine(root, ".run")); File.WriteAllText(Path.Combine(root, ".run/survival-wire.json"), JsonSerializer.Serialize(wire));
        static object[] Frames(IReadOnlyList<SixcubeFrame> frames) => frames.Select(f => (object)new { id = f.MessageId, payload = Convert.ToBase64String(f.Payload) }).ToArray();
    }
}
