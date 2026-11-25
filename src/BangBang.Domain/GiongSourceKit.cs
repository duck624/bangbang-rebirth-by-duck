using System.Globalization;

namespace BangBang.Domain;

/// <summary>Local source Thánh Gióng: cast-count bamboo, radial falloff and interceptable homing Space.</summary>
public sealed class GiongSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 317100, [1] = 317201, [2] = 317301, [10] = 317401 };
    private sealed record Ready(int Slot, int Generation, MapPoint Destination, SourceDecimal Power, ActorLife? Target) : SourceKitEvent;
    private Ready? _ready;
    private int _shotCount, _enhancedCount;
    public override bool CastLocked => _ready is not null;
    internal bool BotHasEnhanced => _enhancedCount > 0;
    public override void Spawn(long now) { _shotCount = _enhancedCount = 0; Self.Buff(317101, now); }
    public override void Interrupt(long now)
    {
        var ready = _ready; _ready = null; if (ready is null) return;
        Arena.Emit(new InterruptFact(Self.Id, Slots[ready.Slot]));
        if (ready.Slot == 2) { Self.Cooldowns[2] = now + Self.SkillCooldown(6000, 2); Cooldown(2, now); }
    }
    private void Bamboo(MapPoint pos, SourceDecimal power, SourceActorState primary, long now)
    {
        foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp).ToArray())
        {
            double distance = SourceBattleMap.Distance(pos, target.PositionAt(now)); if (distance > 144) continue;
            var ratio = D("2.5") - D("1.25") * D(distance.ToString("R", CultureInfo.InvariantCulture)) / 144;
            Self.Damage(target, power * ratio, now, school: "physical", basic: true);
        }
        Self.Buff(317103, now, primary);
    }
    private void SpaceBlast(SourceFlight flight, MapPoint pos, long now)
    {
        var targets = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 168)
            .Select(a => (Actor: a, Missing: a.MaxHp - a.Hp)).ToArray();
        foreach (var (target, missing) in targets)
        {
            bool locked = target.Life == flight.Path.Target;
            Self.Damage(target, flight.Power * (locked ? 3 : 2), now, school: "physical");
            Self.Damage(target, missing * D(".2"), now, school: "true"); Self.Buff(317304, now, target);
        }
    }
    public override void Event(SourceKitEvent value, long now)
    {
        if (value is not Ready ready || !ReferenceEquals(_ready, ready) || !Self.Alive || Self.Generation != ready.Generation) return;
        var target = ready.Target.HasValue ? Arena.Actor(ready.Target.Value.ObjectId) : null;
        if (ready.Slot == 2 && (target is null || !target.Alive || target.Life != ready.Target)) { Interrupt(now); return; }
        _ready = null;
        Arena.Shoot(Self, Slots[ready.Slot], Self.PositionAt(now), target?.PositionAt(now) ?? ready.Destination, ready.Power, "physical",
            basic: ready.Slot == 10, target: target, speedMultiplier: ready.Slot == 10 ? 1.5 : 1, power: ready.Power, throughWalls: true);
    }
    public override void TargetDied(SourceActorState target, long now)
    { if (_ready?.Target?.ObjectId == target.Id) Interrupt(now); }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: "physical", basic: flight.Basic, attackKey: flight.AttackKey);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; int template = path.Template;
        if (template is not (317100 or 317102 or 317201 or 317301 or 317401)) return false;
        bool homing = template == 317301; MapPoint start, end, aim = path.Destination;
        if (homing)
        {
            var target = path.Target.HasValue ? Arena.Actor(path.Target.Value.ObjectId) : null;
            if (target is null || !target.Alive || target.Life != path.Target) { Arena.EndFlight(flight.Id, false); return true; }
            start = path.Position; aim = target.PositionAt(now);
            end = SourceGeometry.PointAt(start, aim, Math.Min(1, path.Speed * (now - path.Previous) / 1000d / Math.Max(1, SourceBattleMap.Distance(start, aim))));
            if (aim != path.Destination) Arena.Emit(new ProjectileAimFact(flight.Id, start, aim));
        }
        else
        {
            start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
            end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        }
        double? wall = path.ThroughWalls ? null : Arena.Map.WallContact(start, end);
        var contacts = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !flight.Hits.Contains(a.Life))
            .Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous, now), template == 317201 ? 72 : 36)))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).ToArray();
        foreach (var (target, hit) in contacts)
        {
            if (wall.HasValue && hit >= wall) break;
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)))
            { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            flight.Hits.Add(target.Life);
            if (template == 317100)
            { Self.Damage(target, flight.Raw, now, school: "physical", basic: true, attackKey: flight.AttackKey); Arena.EndFlight(flight.Id, true); return true; }
            if (template == 317201) { Self.Damage(target, flight.Power * D("2.15"), now, school: "physical"); Self.Buff(317211, now, target); }
            else
            {
                var pos = target.PositionAt(now); if (homing) SpaceBlast(flight, pos, now); else Bamboo(pos, flight.Power, target, now);
                Arena.EndFlight(flight.Id, true); return true;
            }
        }
        if (wall.HasValue) Arena.EndFlight(flight.Id, true);
        else if (now >= path.Finish) Arena.EndFlight(flight.Id, false);
        else { flight.Path = path with { Position = end, Previous = now, Destination = aim }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || !Arena.Map.Inside(dest) || start == dest) return;
        var target = slot == 2 ? Arena.Actor(targetId) : null;
        if (slot == 2 && (target is null || !target.Alive || target.Camp == Self.Camp || target.Untargetable || SourceBattleMap.Distance(start, target.PositionAt(now)) > 960)) return;
        var power = Self.Stat("iAttack", now);
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, 2 => 25000, _ => 6000 }, slot);
        if (slot == 0)
        {
            _shotCount = (_shotCount + 1) % 3; int template = _shotCount == 0 ? 317102 : 317100;
            bool enhanced = _enhancedCount > 0 && Self.HasBuff(317402, now);
            Arena.Shoot(Self, template, start, dest, power * D("1.5"), "physical", basic: true, speedMultiplier: 1.5, power: power, rangeMultiplier: enhanced ? D("1.25") : 1);
            if (enhanced && --_enhancedCount == 0) { Self.RemoveBuff(317402, now); Self.RemoveBuff(317403, now); }
        }
        else if (slot == 1) Arena.Shoot(Self, skill, start, dest, power * D("2.15"), "physical", power: power, throughWalls: true);
        else
        {
            var (origin, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false, cancelMotion: true);
            if (slot == 10)
            {
                Self.Cleanse(now); foreach (int buff in new[] { 317401, 317402, 317403 }) Self.Buff(buff, now); _enhancedCount = 3;
            }
            else Self.Buff(317311, now, target);
            _ready = new(slot, Self.Generation, dest, power, target?.Life); Self.Position = stopped ? origin : start; Self.Motion = null;
            Arena.Schedule(now + (slot == 2 ? 1000 : 50), new KitTickEvent(Self.Id, _ready));
            Arena.Emit(new SkillFact(Self.Id, skill, start, target?.PositionAt(now) ?? dest, target?.Id ?? 0, Ready: 1));
        }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
