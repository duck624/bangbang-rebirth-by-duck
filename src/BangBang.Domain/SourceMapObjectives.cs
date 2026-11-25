namespace BangBang.Domain;

/// <summary>Vật tổ map18 và bò/xe mỏ map20/36 theo định nghĩa tuyến nguồn.</summary>
public sealed class SourceMapObjectives
{
    private readonly SourceBattleArena _arena;
    private readonly SourceActorState[] _actors;
    public IReadOnlyList<SourceActorState> Actors => Array.AsReadOnly(_actors);
    public SourceMapObjectives(SourceBattleArena arena, SourcePkController mode, IReadOnlyList<SourceObjectiveDefinition> definitions)
    {
        _arena = arena;
        _actors = definitions.Select(d => arena.AddObjective(d, a => d.Kind switch { SourceObjectiveKind.Totem => new SourceTotemKit(a, d), SourceObjectiveKind.Energy or SourceObjectiveKind.Electric => new SourceEnergyKit(a, d), SourceObjectiveKind.BombCart => new SourceBombCartKit(a, d), _ => new SourceCowKit(a, d, mode) })).ToArray();
    }
    public void Tick(long now)
    {
        foreach (var actor in _actors) { if (actor.Kit is SourceCowKit cow) cow.Tick(now); else if (actor.Kit is SourceEnergyKit energy) energy.Tick(now); else if (actor.Kit is SourceBombCartKit cart) cart.Tick(now); if (_arena.Match?.Finished == true) break; }
        var carts = _actors.Where(a => a.Kit is SourceBombCartKit).ToArray(); if (carts.Any(c => ((SourceBombCartKit)c.Kit).Progress(now) >= 1)) ((SourcePkController)_arena.Match!).FinishEscort(now);
    }
}
public class SourceTotemKit : SourceBattleKit
{
    protected readonly int Color;
    public SourceTotemKit(SourceActorState self, SourceObjectiveDefinition definition) : base(self)
    {
        var row = Arena.Data.Row("AINpcTemplate_table", ("nTemplateId", definition.Template));
        Color = Arena.Data.Row("AINpcArmsTemplate_table", ("nTemplateId", row.Int("nArmsId"))).Int("iBuffId1");
    }
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>();
    public override MapPoint? PositionOverride(long now) => Self.Info.Spawn;
    public override bool CcImmune(bool slow) => true;
    public override bool HealingSuppressed => true;
    public override bool ShieldsSuppressed => true;
    public override bool RejectBuff(SourceActorState caster, int template) => caster.Camp == Self.Camp && !(caster == Self && template == Color);
    public override SourceDecimal HealthBeforeCommit(SourceDecimal hp, long now) => !Self.Alive || hp >= Self.Hp ? Self.Hp : hp;
    public override ObjectAddedFact? NpcSnapshot(long now) => new((uint)Self.Id, 0, Self.Info.Summon!.Template, Self.Info.Spawn, Self.Camp, Hp: (int)Self.Hp.CeilingInt64(), MaxHp: (int)Self.MaxHp.CeilingInt64());
    public override void Spawn(long now) { Arena.Emit(NpcSnapshot(now)!); Self.Buff(Color, now, duration: -1); }
    public override bool Respawn(ActorLife life, long now)
    {
        if (Self.Alive || Self.Life != life) return true; Self.RestoreObjective(now); Spawn(now); return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { }
    public override void Event(SourceKitEvent value, long now) { }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) { }
}
public sealed class SourceCowKit : SourceBattleKit
{
    private readonly SourceObjectiveDefinition _definition;
    private readonly SourcePkController _mode;
    private readonly MapPoint[] _route;
    private readonly HashSet<int> _herders = [];
    private int _routeIndex = 1, _speed;
    private long _respawnAt;
    public bool HasRoute => _route.Length > 0;
    public MapPoint NextWaypoint => _route[Math.Min(_routeIndex, _route.Length - 1)];
    public SourceCowKit(SourceActorState self, SourceObjectiveDefinition definition, SourcePkController mode) : base(self)
    {
        _definition = definition; _mode = mode;
        var raw = definition.Route; var route = raw.Take(1).ToList();
        for (int i = 1; i < raw.Count - 1; i++) if (raw[i].X - raw[i - 1].X != raw[i + 1].X - raw[i].X || raw[i].Y - raw[i - 1].Y != raw[i + 1].Y - raw[i].Y) route.Add(raw[i]);
        if (raw.Count > 0) route.Add(raw[^1]); _route = route.ToArray();
    }
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>();
    public override bool CcImmune(bool slow) => true;
    public override bool HealingSuppressed => true;
    public override bool ShieldsSuppressed => true;
    public override bool ExtraUntargetable(long now) => true;
    public override bool DamageImmune(string school, long now, bool periodic) => true;
    public override SourceDecimal HealthBeforeCommit(SourceDecimal hp, long now) => Self.Hp;
    public override bool RejectBuff(SourceActorState caster, int template) => caster != Self || template != 50315;
    public override ObjectAddedFact? NpcSnapshot(long now) => new((uint)Self.Id, 0, _definition.Template, Self.PositionAt(now), Self.Camp, Hp: -1, MaxHp: -1);
    public override IReadOnlyList<BattleFactEnvelope> Presentation(long now) => Self.Alive && Self.Motion is { } motion && motion.End > now ? [new(new PositionFact(Self.Id, motion.Destination, _speed, 3))] : [];
    public override void Spawn(long now) => Arena.Emit(NpcSnapshot(now)!);
    public override bool Respawn(ActorLife life, long now) => true;
    private void Herders(IReadOnlyList<SourceActorState> actors, long now)
    {
        var ids = actors.Select(a => a.Id).ToHashSet();
        foreach (int id in _herders.Except(ids)) { var actor = Arena.Actor(id)!; if (actor.Buffs.LastCaster(50313) == Self.Id) actor.RemoveBuff(50313, now); }
        foreach (var actor in actors) if (!actor.HasBuff(50313, now)) Self.Buff(50313, now, actor, duration: -1);
        _herders.Clear(); _herders.UnionWith(ids);
    }
    private void Stop(long now)
    {
        if (Self.Motion.HasValue) Self.StopAt(Self.PositionAt(now), now); _speed = 0; Self.RemoveBuff(50315, now);
    }
    public void Tick(long now)
    {
        if (_route.Length == 0) return;
        if (!Self.Alive)
        {
            if (now < _respawnAt) return; Self.RestoreObjective(now); _routeIndex = 1; _respawnAt = 0; Arena.Emit(NpcSnapshot(now)!); return;
        }
        if (Self.Motion is { } motion && now >= motion.End)
        {
            Self.Position = motion.Destination; Self.Motion = null; _routeIndex++;
            if (_routeIndex == _route.Length)
            {
                Herders([], now); Self.RemoveBuff(50315, now); Self.SetSummonHealth(0); _speed = 0; _respawnAt = now + 3000; Arena.Emit(new ObjectRemovedFact((uint)Self.Id, true)); _mode.AddObjectivePoint(_definition.BarnCamp, now); return;
            }
        }
        var pos = Self.PositionAt(now);
        var herders = Arena.Actors.Where(a => a.Info.Summon is null && a.Alive && !a.Untargetable && !Arena.Controls.Types(a.ControlState(), now).Contains(26) && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 240).ToArray();
        Herders(herders, now); int speed = herders.Length > 0 ? 100 + 12 * (herders.Length - 1) : 0;
        if (speed == 0) { Stop(now); return; }
        if (Self.Motion.HasValue && speed == _speed) return;
        if (Self.Motion.HasValue) Stop(now);
        var start = Self.PositionAt(now); var dest = _route[_routeIndex]; _speed = speed;
        Self.Motion = SourceMotion.Create(start, dest, speed, now, 3); if (!Self.HasBuff(50315, now)) Self.Buff(50315, now, duration: -1);
        Arena.Emit(new PositionFact(Self.Id, dest, speed, 3));
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { }
    public override void Event(SourceKitEvent value, long now) { }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) { }
}
