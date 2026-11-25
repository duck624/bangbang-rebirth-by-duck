using System.Numerics;
namespace BangBang.Domain;

public sealed record MatchRoundFact(long Begin, int Number) : SourceBattleFact;
public sealed record MatchRoundWinnerFact(int Camp) : SourceBattleFact;
public sealed record MatchAliveFact(int Camp1, int Camp2) : SourceBattleFact;
public sealed record MatchRoundResetFact(IReadOnlyList<uint> Objects, IReadOnlyList<(int Owner, uint Instance)> Buffs) : SourceBattleFact;
public sealed record SourceSurvivalVentStatus(MapPoint Position, long End);

/// <summary>death_mode/death_city: two trophies,5s results, fresh kits/geometry per round.</summary>
public sealed class SourceSurvivalController
{
    private readonly SourceBattleArena _arena;
    private readonly SourcePkController _mode;
    public long MatchStarted { get; }
    public int Round => _mode.Score(1) + _mode.Score(2) + 1;
    public bool Waiting { get; private set; }
    private long _resetAt, _collapse, _collapseTick, _ventDue;
    private bool _warned, _collapsed;
    private readonly List<(int Owner, uint Instance, int Template)> _locks = [];
    private readonly List<Vent> _vents = [];
    private readonly Dictionary<int, int> _steps = [];
    private bool City => _arena.Map.Id == 40;
    private MapPoint Center => City ? new(1092, 840) : new(1092, 852);
    public MapPoint SafeCenter => Center;
    public long CollapseAt => _collapse;
    public IReadOnlyList<SourceSurvivalVentStatus> VentStates =>
        _vents.Select(v => new SourceSurvivalVentStatus(v.Position, v.End)).ToArray();
    private sealed class Vent(uint id, MapPoint pos, long now) { public uint Id = id; public readonly MapPoint Position = pos; public long Burst = now + 2000, End = now + 7000, Tick = now + 2500; public bool Active; }
    public SourceSurvivalController(SourceBattleArena arena, SourcePkController mode, long now) { _arena = arena; _mode = mode; MatchStarted = now; NewRound(now); }
    internal void NewRound(long now) { Waiting = false; _locks.Clear(); _vents.Clear(); _steps.Clear(); _warned = _collapsed = false; _collapse = _mode.IntroUntil + 60000; _collapseTick = _collapse + (City ? 1000 : 500); _ventDue = _mode.IntroUntil + 30000; }
    private SourceActorState[] Tanks() => _arena.Actors.Where(a => a.Info.Summon is null).ToArray();
    private MatchAliveFact Alive() { var a = Tanks(); return new(a.Count(a => a.Alive && a.Camp == 1), a.Count(a => a.Alive && a.Camp == 2)); }
    public IReadOnlyList<SourceBattleFact> Snapshot(long now)
    {
        var list = new List<SourceBattleFact> { new MatchRoundFact(_mode.IntroUntil, _roundNumber), Alive() };
        if (Waiting) foreach (var b in _locks) list.Add(new BuffAddedFact(b.Owner, b.Template, b.Instance, 1, b.Owner, (int)Math.Max(0, _resetAt - now)));
        return list;
    }
    private readonly record struct Rational(BigInteger N, BigInteger D)
    {
        public static Rational From(SourceDecimal n, SourceDecimal d) { var numerator = n.Coefficient; var denominator = d.Coefficient; int shift = d.Scale - n.Scale; if (shift >= 0) numerator *= BigInteger.Pow(10, shift); else denominator *= BigInteger.Pow(10, -shift); return new(numerator, denominator); }
        public static Rational operator +(Rational a, Rational b) { var n = a.N * b.D + b.N * a.D; var d = a.D * b.D; var g = BigInteger.GreatestCommonDivisor(n, d); return new(n / g, d / g); }
        public int Compare(Rational b) => (N * b.D).CompareTo(b.N * D);
    }
    private int _roundNumber = 1;
    public void CheckRound(long now)
    {
        if (Waiting || _mode.Finished || now < _mode.IntroUntil) return; var tanks = Tanks(); var groups = new[] { tanks.Where(a => a.Alive && a.Camp == 1).ToArray(), tanks.Where(a => a.Alive && a.Camp == 2).ToArray() };
        if (groups.All(g => g.Length > 0) && now < _mode.Deadline) return;
        var hp = groups.Select(g => g.Aggregate(new Rational(0, 1), (sum, a) => sum + Rational.From(a.Hp, a.MaxHp))).ToArray(); int compare = groups[0].Length.CompareTo(groups[1].Length); if (compare == 0) compare = hp[0].Compare(hp[1]); int winner = compare > 0 ? 1 : compare < 0 ? 2 : 0;
        Waiting = true; _resetAt = now + 5000; _mode.RoundPoint(winner);
        foreach (var a in tanks) { a.StopAt(a.PositionAt(now), now); foreach (int t in new[] { 50353, 336302, 4083 }) { uint id = _arena.NewId(6); _locks.Add((a.Id, id, t)); _arena.Emit(new BuffAddedFact(a.Id, t, id, 1, a.Id, 5000)); } }
        if (winner > 0) _arena.Emit(new MatchRoundWinnerFact(winner)); else _arena.Emit(new BattleNoticeFact("Hòa vòng — không cộng cúp. Vòng này sẽ đấu lại sau 5 giây.")); _arena.Emit(Alive());
    }
    public void Transition(long now)
    {
        if (!Waiting || now < _resetAt) return;
        if (Math.Max(_mode.Score(1), _mode.Score(2)) >= 2) { _mode.Finish(now); return; }
        var removed = _arena.Actors.Select(a => (uint)a.Id).Concat(_arena.Objects.Keys).Concat(_arena.PresentationSnapshot().Select(e => e.Fact).OfType<ProjectileFact>().Select(f => f.Id)).Distinct().Order().ToArray();
        var buffs = _arena.Actors.SelectMany(a => a.Buffs.All().Select(b => (a.Id, (uint)b.Instance))).Concat(_locks.Select(b => (b.Owner, b.Instance))).ToArray();
        _roundNumber = Round; _arena.ResetRound(now); _arena.Emit(new MatchRoundResetFact(removed, buffs));
    }
    private uint Scene(int template, MapPoint pos) { uint id = _arena.NewId(4); var f = new ObjectAddedFact(id, 0, template, pos, 0); _arena.AddStaticObject(f); _arena.Emit(f); return id; }
    private void Remove(uint id) => _arena.RemoveObject(id, true);
    private static void Refresh(SourceActorState a, int template, long now, int duration = 1500, int threshold = 500, bool inclusive = true)
    { long end = a.Buffs.GetRaw(template)?.End ?? 0; if (inclusive ? end - now <= threshold : end - now < threshold) a.Buff(template, now, duration: duration, refresh: true, stacks: 1); }
    public void Hazards(long now)
    {
        if (Waiting || _mode.Finished) return; var tanks = Tanks();
        if (City)
        {
            foreach (var a in tanks.Where(a => a.Alive)) foreach (int t in new[] { 108001, 108002, 108003 }) if (!a.HasBuff(t, now)) a.Buff(t, now, duration: -1, stacks: 1);
            if (now >= _ventDue)
            {
                var cells = (from x in Enumerable.Range(0, Math.Max(0, (_arena.Map.Width - 217) / 48 + 1)) from y in Enumerable.Range(0, Math.Max(0, (_arena.Map.Height - 217) / 48 + 1)) select new MapPoint(108 + x * 48, 108 + y * 48)).Where(_arena.Map.CanWalkTo).ToArray(); var chosen = new List<MapPoint>();
                for (int i = 0; i < 2; i++) { var options = cells.Where(p => chosen.All(q => SourceBattleMap.Distance(p, q) >= 240)).ToArray(); if (options.Length == 0) break; var pos = options[Math.Min(options.Length - 1, (int)(_arena.Random() * options.Length))]; chosen.Add(pos); _vents.Add(new(Scene(10301001, pos), pos, now)); }
                _ventDue += 20000;
            }
            foreach (var v in _vents.ToArray())
            {
                if (now > v.End) { Remove(v.Id); _vents.Remove(v); continue; }
                if (now < v.Burst) continue;
                var contacts = tanks.Where(a => a.Alive && a.Kit.AreaTargetable && SourceBattleMap.Distance(a.PositionAt(now), v.Position) <= 120).ToArray();
                if (!v.Active) { Remove(v.Id); v.Id = Scene(10301002, v.Position); v.Active = true; foreach (var a in contacts) { a.EnvironmentHit(50, now); if (a.Alive && !a.Kit.CcImmune(false) && !_arena.Controls.CcImmune(a.ControlState(), now)) a.Buff(10301004, now, duration: 1000); } }
                if (now >= v.Tick) { v.Tick += 500; foreach (var a in contacts) a.EnvironmentHit(25, now); }
                if (now == v.End) { Remove(v.Id); _vents.Remove(v); }
            }
            foreach (var a in tanks.Where(a => a.Alive && !a.Stasis)) { bool hot = _vents.Any(v => v.Active && SourceBattleMap.Distance(a.PositionAt(now), v.Position) <= 120); foreach (int t in new[] { 10301006, 10301007 }) { if (hot) Refresh(a, t, now, 550, 100); else if (a.HasBuff(t, now)) a.RemoveBuff(t, now); } }
        }
        if (now >= _collapse - 5000 && !_warned) { _warned = true; Scene(9000030, Center); _arena.Emit(new BattleNoticeFact(City ? "Phóng xạ lan rộng sau 5 giây! Về vùng bảo vệ giữa bản đồ; vẫn phải né địa hỏa." : "Sụp mỏ sau 5 giây! Về vùng bảo vệ giữa bản đồ (bán kính 250).")); }
        if (now < _collapse) return;
        if (!_collapsed) { _collapsed = true; _arena.Emit(new BattleNoticeFact(City ? "Ngoài vùng bảo vệ: mất5–10% HP tối đa mỗi giây. Vào vùng xóa mức tăng và làm lộ tàng hình." : "Mỏ đang sụp: ngoài vùng giữa mất4% HP tối đa mỗi giây. Trong vùng không thể tàng hình.")); }
        bool due = now >= _collapseTick; if (due) _collapseTick += City ? 1000 : 500;
        foreach (var a in tanks.Where(a => a.Alive))
        {
            bool safe = SourceBattleMap.Distance(a.PositionAt(now), Center) <= 250; if (City && safe) _steps[a.Id] = 0; if (a.Stasis) continue;
            int[] required = City ? (safe ? [10301021, 10301023] : [10301022]) : safe ? [10300061, 10300063] : [10300062];
            foreach (int t in City ? new[] { 10301021, 10301022, 10301023 } : new[] { 10300061, 10300062, 10300063 }) { if (!required.Contains(t) && a.HasBuff(t, now)) a.RemoveBuff(t, now); else if (required.Contains(t)) Refresh(a, t, now, inclusive: City); }
            if (due && !safe) { int step = _steps.GetValueOrDefault(a.Id); a.EnvironmentHit(a.MaxHp * (City ? SourceDecimal.Parse(Math.Min(10, 5 + step).ToString()) / 100 : SourceDecimal.Parse(".02")), now); if (City) _steps[a.Id] = Math.Min(5, step + 1); }
        }
    }
}
