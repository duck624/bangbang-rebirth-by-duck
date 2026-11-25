namespace BangBang.Domain;

/// <summary>Source Chopper: passive shield, allied heal/aura and two charged wave casts.</summary>
public sealed class ChopperSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 304100, [1] = 304201, [2] = 304301, [10] = 304401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 10 };
    private sealed record ShieldReturn(int Generation, int Epoch) : SourceKitEvent;
    private sealed record HealAura(int Generation, long End, SourceDecimal Power) : SourceKitEvent;
    private int _rCount = 2, _shieldEpoch;
    private long _rNextCharge;
    private HealAura? _aura;
    internal bool BotAura => _aura is not null;
    public override IReadOnlyList<SourceStockState> StockState() => [new(10, _rCount, _rNextCharge)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks) { foreach (var s in stocks) { if (s.Slot == 10) { _rCount = s.Count; _rNextCharge = s.NextCharge; } } }
    public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 10 ? _rCount : -1, Self.Cooldowns[slot], slot == 10 ? _rNextCharge : 0);
    public override void Spawn(long now) { _shieldEpoch++; Self.AddShield(304111, Self.MaxHp * D(".25"), now); }
    public override void ShieldBroken(int template, long now)
    {
        if (template != 304111 || !Self.Alive) return;
        _shieldEpoch++; Arena.Schedule(now + 15000, new KitTickEvent(Self.Id, new ShieldReturn(Self.Generation, _shieldEpoch))); Self.Buff(304121, now);
    }
    public override void Interrupt(long now)
    {
        if (Self.Alive || _aura is null) return;
        _aura = null; Self.Cooldowns[2] = now + Self.SkillCooldown(25000, 2); Cooldown(2, now);
    }
    public override void Died(long now) { _aura = null; _shieldEpoch++; }
    public override void Update(long now)
    {
        if (_rNextCharge == 0 || now < _rNextCharge) return;
        while (_rCount < 2 && now >= _rNextCharge) { _rCount++; _rNextCharge += Self.SkillCooldown(8000); }
        if (_rCount == 2) _rNextCharge = 0;
        Cooldown(10, now);
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case ShieldReturn shield:
                if (Self.Alive && Self.Generation == shield.Generation && _shieldEpoch == shield.Epoch) Spawn(now);
                break;
            case HealAura aura:
                if (!ReferenceEquals(_aura, aura) || !Self.Alive || Self.Generation != aura.Generation) return;
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp == Self.Camp && SourceBattleMap.Distance(Self.PositionAt(now), a.PositionAt(now)) <= 300).ToArray())
                { target.RestoreHp(aura.Power * D(".7"), now); Self.Buff(304312, now, target); }
                if (now == aura.End) { _aura = null; Self.Cooldowns[2] = now + Self.SkillCooldown(25000, 2); Cooldown(2, now); }
                break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: flight.School,
        basic: flight.Basic, sourceLife: flight.SourceLife, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; if (path.Template != 304401) return false;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        double? wall = Arena.Map.WallContact(start, end);
        foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !flight.ObjectHits.Contains(a.Id)).ToArray())
        {
            double? hit = SourceProjectileRules.ActorContact(start, end, target.ProjectileView(path.Previous, now), 134);
            if (hit is null || wall.HasValue && hit.Value >= wall.Value) continue;
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now)) { target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            if (new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now))) { Arena.EndFlight(flight.Id, false); return true; }
            flight.ObjectHits.Add(target.Id); Self.Buff(304401, now, target);
            if (!target.Kit.CcImmune(false) && !Arena.Controls.CcImmune(target.ControlState(), now))
            {
                int generation = target.Generation;
                var (origin, _) = SourceMeleeRules.PrepareDisplacement(target, now);
                if (!target.Alive || target.Generation != generation) continue;
                double dx = path.Destination.X - path.Start.X, dy = path.Destination.Y - path.Start.Y, distance = Math.Sqrt(dx * dx + dy * dy);
                var dest = Arena.Map.Clamp(new(origin.X + dx / distance * 240, origin.Y + dy / distance * 240));
                double? contact = Arena.Map.WallContact(origin, dest, 36);
                if (contact.HasValue) dest = SourceGeometry.PointAt(origin, dest, Math.Max(0, contact.Value - .001));
                dest = new(Math.Round(dest.X, MidpointRounding.ToEven), Math.Round(dest.Y, MidpointRounding.ToEven));
                target.SetMotion(origin, dest, 480, now, 3); target.ForcedUntil = target.Motion!.Value.End;
                Arena.Emit(new PositionFact(target.Id, target.Motion.Value.Destination, 480, 3));
            }
            Self.Damage(target, flight.Raw, now, school: "energy", sourceLife: flight.SourceLife);
        }
        if (wall.HasValue || now >= path.Finish) Arena.EndFlight(flight.Id, false);
        else { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (slot == 2 && _aura is not null || slot == 10 && _rCount == 0) return;
        if (slot is 0 or 10 && (!Arena.Map.Inside(dest) || start == dest)) return;
        var target = Arena.Actor(targetId);
        if (slot == 1 && (target is null || !target.Alive || target.Camp != Self.Camp || SourceBattleMap.Distance(start, target.PositionAt(now)) > 480)) return;
        var power = Self.Stat("iEgAtk", now);
        Self.Cooldowns[slot] = now + (slot switch { 0 => Self.FireInterval(now), 1 => Self.SkillCooldown(6000, 1), 2 => 6000, _ => Self.SkillCooldown(4000, 10) });
        if (slot is 0 or 10)
        {
            if (slot == 10) { _rCount--; if (_rNextCharge == 0) _rNextCharge = now + Self.SkillCooldown(8000); }
            Arena.Shoot(Self, skill, start, dest, power * (slot == 10 ? D("2.26") : 1), "energy", basic: slot == 0);
        }
        else if (slot == 1)
        {
            Arena.Emit(new SkillFact(Self.Id, skill, start, target!.PositionAt(now), target.Id));
            target.RestoreHp(power * D("2.6"), now); Self.Buff(304202, now, target);
        }
        else
        {
            _aura = new(Self.Generation, now + 6000, power); Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id));
            foreach (int t in new[] { 304301, 304302, 304303, 304304 }) Self.Buff(t, now);
            for (int offset = 500; offset <= 6000; offset += 500) Arena.Schedule(now + offset, new KitTickEvent(Self.Id, _aura));
        }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
