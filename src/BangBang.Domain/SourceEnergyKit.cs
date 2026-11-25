namespace BangBang.Domain;

/// <summary>lightning_map energy pulse and versioned delayed lightning chain.</summary>
public sealed class SourceEnergyKit : SourceTotemKit
{
    private readonly SourceObjectiveDefinition definition;
    public SourceEnergyKit(SourceActorState self, SourceObjectiveDefinition definition) : base(self, definition) { this.definition = definition; }

    private long _next, _ready;
    private bool Electric => definition.Kind == SourceObjectiveKind.Electric;
    public bool IsEnergyTower => !Electric;
    public long EnergyReadyAt => _ready;
    private sealed record Strike(ActorLife Target, int Version) : SourceKitEvent;
    public override bool ExtraUntargetable(long now) => Electric;
    public override bool DamageImmune(string school, long now, bool periodic) => Electric;
    public override SourceDecimal HealthBeforeCommit(SourceDecimal hp, long now) => Electric ? Self.Hp : base.HealthBeforeCommit(hp, now);
    public override bool RejectBuff(SourceActorState caster, int template) => Electric ? caster != Self || template != Color : !(caster == Self && template == 10001323) && base.RejectBuff(caster, template);
    public override ObjectAddedFact? NpcSnapshot(long now) => Electric ? new((uint)Self.Id, 0, definition.Template, Self.Info.Spawn, Self.Camp, Hp: -1, MaxHp: -1) : base.NpcSnapshot(now);
    public override void Spawn(long now) { if (!Electric) _next = _ready = now; base.Spawn(now); }
    private bool Present(SourceActorState a) => a.Info.Summon is null && a.Alive && a.Kit.AreaTargetable;
    private bool Clear(MapPoint from, MapPoint to, long now) => Arena.Map.WallContact(from, to) is null && SourceGeometry.RectangleContact(from, to, Arena.WaterRectangles(now)) is null;
    private SourceActorState[] Candidates(MapPoint from, double radius, IReadOnlySet<ActorLife> visited, long now) => Arena.Actors.Where(a => Present(a) && a.Camp != Self.Camp && !visited.Any(v => v.ObjectId == a.Id) && (!Arena.Controls.Types(a.ControlState(), now).Contains(26) || Arena.Controls.Types(a.ControlState(), now).Contains(32)) && SourceBattleMap.Distance(from, a.PositionAt(now)) <= radius && Clear(from, a.PositionAt(now), now)).OrderBy(a => SourceBattleMap.Distance(from, a.PositionAt(now))).ThenBy(a => a.Id).ToArray();
    public void Tick(long now)
    {
        if (!Self.Alive || now < _next || now < _ready) return; _next = now + 200; var pos = Self.Info.Spawn;
        if (Electric) { var targets = Candidates(pos, 450, new HashSet<ActorLife>(), now); if (targets.Length == 0) return; _ready = now + 5000; Arena.Shoot(Self, 1000114, pos, targets[0].PositionAt(now), 0, "true", target: targets[0]); }
        else
        {
            var targets = Arena.Actors.Where(a => Present(a) && a.Camp == Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 300 && Clear(pos, a.PositionAt(now), now)).ToArray(); if (targets.Length == 0) return; _ready = now + 30000;
            Self.Buff(10001323, now); Arena.Emit(new SkillFact(Self.Id, 1000132, pos, pos, Self.Id)); foreach (var a in targets) { Self.Buff(10001321, now, a); Self.Buff(10001322, now, a); }
        }
    }
    public override bool FlightStep(SourceFlight f, long now)
    {
        if (!Electric || f.Path.Target is not { } life) return false; var a = Arena.Actor(life.ObjectId);
        if (a is null || a.Life != life || !Present(a) || Arena.Controls.Types(a.ControlState(), now).Contains(26) && !Arena.Controls.Types(a.ControlState(), now).Contains(32) || SourceGeometry.RectangleContact(f.Path.Position, a.PositionAt(now), Arena.WaterRectangles(now)) is not null) { Arena.EndFlight(f.Id, false); return true; }
        return false;
    }
    public override void Hit(SourceFlight f, SourceActorState target, long now)
    {
        int before = target.Buffs.Version(10001141); Self.Buff(10001141, now, target);
        if (target.Buffs.Version(10001141) != before) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Strike(target.Life, target.Buffs.Version(10001141))));
        if (f.Hits.Count >= 5) return; var next = Candidates(target.PositionAt(now), 360, f.Hits, now).FirstOrDefault(); if (next is not null) Arena.Shoot(Self, 1001114, target.PositionAt(now), next.PositionAt(now), 0, "true", target: next, sharedHits: f.Hits);
    }
    public override void Event(SourceKitEvent e, long now)
    { if (e is Strike s && Arena.Actor(s.Target.ObjectId) is { } a && a.Alive && a.Life == s.Target && a.Buffs.Version(10001141) == s.Version) Self.Damage(a, 150, now, "true", periodic: true); }
}
