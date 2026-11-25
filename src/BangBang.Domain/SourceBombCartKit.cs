namespace BangBang.Domain;

/// <summary>escort_mode: same-camp escorts, contested stop, immediate90% reduction and source route progress.</summary>
public sealed class SourceBombCartKit : SourceBattleKit
{
    private readonly SourceObjectiveDefinition _definition;
    private readonly MapPoint[] _route;
    private readonly double[] _lengths;
    private readonly HashSet<int> _herders = [];
    private readonly HashSet<int> _effects = [];
    private int _index = 1, _speed, _herderBuff;
    public SourceBombCartKit(SourceActorState self, SourceObjectiveDefinition definition) : base(self)
    {
        _definition = definition; var raw = definition.Route; var r = raw.Take(1).ToList(); for (int i = 1; i < raw.Count - 1; i++) if ((raw[i].X - raw[i - 1].X) * (raw[i + 1].Y - raw[i].Y) != (raw[i].Y - raw[i - 1].Y) * (raw[i + 1].X - raw[i].X)) r.Add(raw[i]); r.Add(raw[^1]); _route = r.ToArray(); _lengths = _route.Zip(_route.Skip(1), SourceBattleMap.Distance).ToArray();
    }
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>();
    public override bool CcImmune(bool slow) => true;
    public override bool HealingSuppressed => true;
    public override bool ShieldsSuppressed => true;
    public override bool RejectBuff(SourceActorState caster, int template) => caster != Self && caster.Camp == Self.Camp;
    public override SourceDecimal HealthBeforeCommit(SourceDecimal hp, long now) => !Self.Alive || hp >= Self.Hp ? Self.Hp : hp;
    public override ObjectAddedFact? NpcSnapshot(long now) => new((uint)Self.Id, 0, 1601, Self.PositionAt(now), Self.Camp, Hp: (int)Self.Hp.CeilingInt64(), MaxHp: 7500);
    public override IReadOnlyList<BattleFactEnvelope> Presentation(long now) => Self.Alive && Self.Motion is { } m && m.End > now ? [new(new PositionFact(Self.Id, m.Destination, _speed, 3))] : [];
    public override void Spawn(long now) => Arena.Emit(NpcSnapshot(now)!);
    public static bool Eligible(SourceActorState a, long now) => a.Info.Summon is null && a.Alive && !a.Untargetable && !a.Arena.Controls.Types(a.ControlState(), now).Contains(26);
    private SourceActorState[] Nearby(long now) => Arena.Actors.Where(a => Eligible(a, now) && SourceBattleMap.Distance(Self.PositionAt(now), a.PositionAt(now)) <= 200).ToArray();
    public bool Escorted(long now) => Nearby(now).Any(a => a.Camp == Self.Camp);
    public MapPoint NextWaypoint => _route[Math.Min(_index, _route.Length - 1)];
    public bool IsHerder(int actorId) => _herders.Contains(actorId);
    private void Effects(SourceActorState[] friends, bool contested, long now)
    {
        int count = Math.Min(5, friends.Length), buff = count > 0 ? 7000000 + count * 10 + 1 : 0; var ids = friends.Select(a => a.Id).ToHashSet();
        foreach (int id in _herders) if (!ids.Contains(id) || buff != _herderBuff) { var a = Arena.Actor(id)!; if (a.Buffs.LastCaster(_herderBuff) == Self.Id) a.RemoveBuff(_herderBuff, now); }
        foreach (var a in friends) if (!a.HasBuff(buff, now)) Self.Buff(buff, now, a, duration: -1); _herders.Clear(); _herders.UnionWith(ids); _herderBuff = buff;
        var desired = new HashSet<int>(); if (count > 0) desired.Add(7000000 + count * 10 + 3); if (count > 0 && !contested) { desired.Add(7000000 + count * 10 + 2); desired.Add(7000000 + count * 10 + 4); } else desired.Add(contested ? 7000056 : 7000055);
        foreach (int t in _effects.Except(desired).ToArray()) Self.RemoveBuff(t, now); foreach (int t in desired) if (!Self.HasBuff(t, now)) Self.Buff(t, now, duration: -1); _effects.Clear(); _effects.UnionWith(desired);
    }
    private void Stop(long now) { _speed = 0; if (Self.Motion.HasValue) Self.StopAt(Self.PositionAt(now), now); }
    public void Tick(long now)
    {
        if (!Self.Alive) return; if (Self.Motion is { } m && now >= m.End) { Self.Position = m.Destination; Self.Motion = null; _index++; }
        if (_index >= _route.Length) return;
        var nearby = Nearby(now); var friends = nearby.Where(a => a.Camp == Self.Camp).ToArray(); int enemies = nearby.Length - friends.Length; bool contested = enemies > 0 && enemies >= friends.Length;
        int[] speeds = [0, 50, 60, 70, 75, 80]; int speed = friends.Length > enemies ? speeds[Math.Min(5, friends.Length)] : 0; if (speed != _speed) Stop(now); Effects(friends, contested, now); if (speed == 0 || Self.Motion.HasValue) return;
        _speed = speed; Self.Motion = SourceMotion.Create(Self.PositionAt(now), _route[_index], speed, now, 3); Arena.Emit(new PositionFact(Self.Id, _route[_index], speed, 3));
    }
    public double Progress(long now)
    { if (!Self.Alive) return 0; if (_index >= _route.Length) return 1; return Math.Round(Math.Min(1, (_lengths.Take(_index - 1).Sum() + SourceBattleMap.Distance(_route[_index - 1], Self.PositionAt(now))) / _lengths.Sum()), 8, MidpointRounding.ToEven); }
    public override void Died(long now)
    {
        foreach (int id in _herders) { var a = Arena.Actor(id)!; if (a.Buffs.LastCaster(_herderBuff) == Self.Id) a.RemoveBuff(_herderBuff, now); }
        _herders.Clear(); _herderBuff = 0; _effects.Clear(); _speed = 0; _index = 1; Self.Position = Self.Info.Spawn; Self.Motion = null;
    }
    public override bool Respawn(ActorLife life, long now) { if (!Self.Alive && Self.Life == life) { Self.RestoreObjective(now); Spawn(now); } return true; }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { }
    public override void Event(SourceKitEvent e, long now) { }
    public override bool Piercing(SourceFlight f) => false;
    public override void Hit(SourceFlight f, SourceActorState target, long now) { }
}
