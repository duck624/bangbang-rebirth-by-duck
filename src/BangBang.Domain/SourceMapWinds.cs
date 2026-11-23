namespace BangBang.Domain;

/// <summary>quicksand_map.Tornado: authored loops, spawn clocks and contact-only control; no damage.</summary>
public sealed class SourceWindKit : SourceBattleKit
{
    private readonly SourceWindDefinition _definition;
    private readonly MapPoint[] _route;
    private readonly long _spawnAt;
    private int _index = 1;
    private bool _warned;
    private long _nextTick;
    public SourceWindKit(SourceActorState self, SourceWindDefinition definition, long spawnAt) : base(self)
    {
        _definition = definition; _spawnAt = spawnAt; var raw = definition.Route; var route = raw.Take(1).ToList();
        for (int i = 1; i < raw.Count - 1; i++) if (raw[i].X - raw[i - 1].X != raw[i + 1].X - raw[i].X || raw[i].Y - raw[i - 1].Y != raw[i + 1].Y - raw[i].Y) route.Add(raw[i]);
        route.Add(raw[^1]); _route = route.ToArray();
    }
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>();
    public override bool CcImmune(bool slow) => true;
    public override bool HealingSuppressed => true;
    public override bool ShieldsSuppressed => true;
    public override bool ExtraUntargetable(long now) => true;
    public override bool DamageImmune(string school, long now, bool periodic) => true;
    public override SourceDecimal HealthBeforeCommit(SourceDecimal hp, long now) => Self.Hp;
    public override bool RejectBuff(SourceActorState caster, int template) => caster != Self || template != 10400192;
    public override ObjectAddedFact? NpcSnapshot(long now) => new((uint)Self.Id, 0, _definition.Template, Self.PositionAt(now), 0, Hp: -1, MaxHp: -1);
    public override IReadOnlyList<BattleFactEnvelope> Presentation(long now) => Self.Alive && Self.Motion is { } m && m.End > now ? [new(new PositionFact(Self.Id, m.Destination, 100, 3))] : [];
    public void Tick(long now)
    {
        if (!Self.Alive)
        {
            if (now < _spawnAt) { if (!_warned && now >= _spawnAt - 3000) { _warned = true; Arena.Emit(new BattleNoticeFact("Lốc xoáy mới xuất hiện sau 3 giây!")); } return; }
            Self.SetSummonHealth(1); _warned = true; Arena.Emit(NpcSnapshot(now)!);
            Arena.Emit(new BattleNoticeFact(_definition.SpawnMs == 0 ? "Lốc đầu đã xuất hiện: né lốc để tránh hất 1,5s và chậm dần; không gây sát thương." : "Lốc xoáy đã xuất hiện — chú ý né tránh!"));
            Self.Buff(10400192, now, duration: -1);
        }
        if (Self.Motion is { } motion && now >= motion.End) { Self.Position = motion.Destination; Self.Motion = null; _index++; if (_index >= _route.Length) _index = 1; }
        if (Self.Motion is null) { Self.Motion = SourceMotion.Create(Self.Position, _route[_index], 100, now, 3); Arena.Emit(new PositionFact(Self.Id, _route[_index], 100, 3)); }
        if (now < _nextTick) return; _nextTick = now + 200; var pos = Self.PositionAt(now);
        foreach (var a in Arena.Actors.Where(a => a.Info.Summon is null && a.Alive && a.Kit.AreaTargetable && !a.HasBuff(10400196, now) && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 120).ToArray())
        { if (a.Kit.CcImmune(false) || Arena.Controls.CcImmune(a.ControlState(), now)) continue; foreach (int t in new[] { 10400191, 10400193, 10400196 }) Self.Buff(t, now, a); }
    }
    public override bool Respawn(ActorLife life, long now) => true;
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { }
    public override void Event(SourceKitEvent e, long now) { }
    public override bool Piercing(SourceFlight f) => false;
    public override void Hit(SourceFlight f, SourceActorState target, long now) { }
}
