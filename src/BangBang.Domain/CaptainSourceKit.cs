namespace BangBang.Domain;

/// <summary>captain_actions.py: refreshed command aura, shield decay, charged outward/return shield and allied guard.</summary>
public sealed class CaptainSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override bool BorrowChainPending=>_ready is not null;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 323100, [1] = 323201, [2] = 323301, [10] = 323401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 1 };
    private sealed record Command(int Generation) : SourceKitEvent;
    private sealed record Courage(int Generation, SourceDecimal Power) : SourceKitEvent;
    private sealed record Decay(ActorLife Target, int Version, SourceDecimal Amount) : SourceKitEvent;
    private int _eCount = 2;
    private long _eNextCharge;
    private Courage? _ready;
    public override bool CastLocked => _ready is not null;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(1,_eCount,_eNextCharge)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==1){_eCount=s.Count;_eNextCharge=s.NextCharge;}}}
public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 1 ? _eCount : -1, Self.Cooldowns[slot], slot == 1 ? _eNextCharge : 0);
    public override void Spawn(long now) { Arena.Schedule(now, new KitTickEvent(Self.Id, new Command(Self.Generation))); Self.Buff(323101, now); }
    private IEnumerable<SourceActorState> Allies(long now, double radius) => Arena.Actors.Where(a => a.Alive && a.Camp == Self.Camp && SourceBattleMap.Distance(Self.PositionAt(now), a.PositionAt(now)) <= radius);
    private void Inspire(long now)
    { if(Self.BorrowExecution is not null)return; foreach (var ally in Allies(now, 480).ToArray()) foreach (int t in new[] { 323121, 323122 }) Self.Buff(t, now, ally, refresh: true); }
    public override void Interrupt(long now)
    {
        if (_ready is null) return;
        _ready = null; Self.Cooldowns[2] = now + Self.SkillCooldown(10000, 2); Arena.Emit(new InterruptFact(Self.Id, 323301)); Cooldown(2, now);
    }
    public override void Update(long now)
    {
        if (_eNextCharge == 0 || now < _eNextCharge) return;
        while (_eCount < 2 && now >= _eNextCharge) { _eCount++; _eNextCharge += Self.SkillCooldown(8000); }
        if (_eCount == 2) _eNextCharge = 0; Cooldown(1, now);
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Command command:
                if (!Self.Alive || Self.Generation != command.Generation) return;
                Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, command));
                foreach (var ally in Allies(now, 480).ToArray()) foreach (int t in new[] { 323102, 323103, 323104 }) Self.Buff(t, now, ally, refresh: true);
                break;
            case Courage cast:
                if (!ReferenceEquals(_ready, cast) || !Self.Alive || Self.Generation != cast.Generation) return;
                _ready = null; var start = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, 323301, start, start, Self.Id));
                foreach (var ally in Allies(now, 360).ToArray())
                {
                    int oldVersion = ally.Buffs.Version(323301); ally.AddShield(323301, cast.Power * D("7.2"), now); int version = ally.Buffs.Version(323301);
                    if (oldVersion == version) continue;
                    foreach (int t in new[] { 323302, 323303 }) Self.Buff(t, now, ally);
                    for (int offset = 500; offset <= 5000; offset += 500) Arena.Schedule(now + offset, new KitTickEvent(Self.Id, new Decay(ally.Life, version, cast.Power * D(".72"))));
                }
                break;
            case Decay decay:
                var target = Arena.Actor(decay.Target.ObjectId)!;
                if (target.Alive && target.Life == decay.Target && target.Buffs.Version(323301) == decay.Version) target.DecayShield(323301, decay.Amount, now);
                break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: flight.School,
        basic: flight.Basic, attackKey: flight.AttackKey, sourceLife: flight.SourceLife, attackerAttack: flight.AttackerAttack);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var p = flight.Path; bool returning = p.Template == 323211; if (p.Template != 323201 && !returning) return false;
        MapPoint start, end, dest = p.Destination; bool reached;
        if (returning)
        {
            if (!Self.Alive || Self.Life != flight.SourceLife) { Arena.EndFlight(flight.Id, false); return true; }
            start = p.Position; dest = Self.PositionAt(now); double distance = SourceBattleMap.Distance(start, dest);
            end = SourceGeometry.PointAt(start, dest, Math.Min(1, (double)p.Speed * (now - p.Previous) / 1000 / Math.Max(1, distance)));
            if (dest != p.Destination) Arena.Emit(new ProjectileAimFact(flight.Id, start, dest));
            reached = SourceBattleMap.Distance(end, dest) < 1;
        }
        else
        {
            start = SourceGeometry.PointAt(p.Start, p.Destination, (double)(p.Previous - p.Begin) / (p.Finish - p.Begin));
            end = SourceGeometry.PointAt(p.Start, p.Destination, Math.Min(1, (double)(now - p.Begin) / (p.Finish - p.Begin))); reached = now >= p.Finish;
        }
        foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !flight.Hits.Contains(a.Life)).ToArray())
        {
            if (SourceProjectileRules.ActorContact(start, end, target.ProjectileView(p.Previous,now), 72) is null) continue;
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now)) { target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            if (new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now))) { Arena.EndFlight(flight.Id, false); return true; }
            flight.Hits.Add(target.Life); Self.Damage(target, flight.Raw, now);
            Self.Buff(returning ? 323212 : 323202, now, target);
            if (returning && _eNextCharge != 0) { _eNextCharge = Math.Max(now, _eNextCharge - 1200); Update(now); Self.SyncSpeed(now); Cooldown(1, now); }
        }
        if (reached)
        {
            Arena.EndFlight(flight.Id, false);
            if (!returning && Self.Alive && Self.Life == flight.SourceLife)
            {
                var position = new MapPoint(Math.Round(end.X, MidpointRounding.ToEven), Math.Round(end.Y, MidpointRounding.ToEven)); dest = Self.PositionAt(now);
                var bonus = Arena.Controls.AttributeBonus(Self.ControlState(), new HashSet<int> { 37 }, now, Self.CrystalBonus(37));
                int speed = checked((int)Math.Round(800 * double.Parse((1 + bonus).ToString(), System.Globalization.CultureInfo.InvariantCulture), MidpointRounding.ToEven));
                if (speed <= 0) throw new UnresolvedFormulaException("Tốc độ khiên quay về không hợp lệ theo cấu hình nguồn.");
                long duration = Math.Max(1, checked((long)Math.Ceiling(SourceBattleMap.Distance(position, dest) * 1000 / speed)));
                var path = new SourceProjectilePath(323211, position, dest, now, now + duration, speed, now, position, Self.Life, true);
                Arena.RegisterSourceFlight(Self, path, flight.Power * D("1.59"), "physical", flight.Power);
            }
        }
        else
        {
            long finish = returning ? now + Math.Max(1, checked((long)Math.Ceiling(SourceBattleMap.Distance(end, Self.PositionAt(now)) * 1000 / p.Speed))) : p.Finish;
            flight.Path = p with { Position = end, Destination = dest, Previous = now, Finish = finish };
            Arena.Schedule(Math.Min(now + 20, finish), new ProjectileTickEvent(flight.Id));
        }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (slot is 0 or 1 && (start == dest || !Arena.Map.Inside(dest)) || slot == 1 && _eCount == 0) return;
        var target = Arena.Actor(targetId);
        if (slot == 10 && (target is null || !target.Alive || target.Camp != Self.Camp || SourceBattleMap.Distance(start, target.PositionAt(now)) > 600)) return;
        var power = Self.Stat("iAttack", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 4000, 2 => 30000, _ => 6000 }, slot);
        if (slot != 0) Inspire(now);
        if (slot is 0 or 1)
        {
            if (slot == 1) { _eCount--; if (_eNextCharge == 0) _eNextCharge = now + Self.SkillCooldown(8000); }
            Arena.Shoot(Self, skill, start, dest, power * (slot == 1 ? D(".76") : 1), "physical", basic: slot == 0, power: power);
        }
        else if (slot == 10)
        {
            Arena.Emit(new SkillFact(Self.Id, skill, start, target!.PositionAt(now), target.Id));
            foreach (var ally in new[] { Self, target }.Distinct()) foreach (int t in new[] { 323401, 323402 }) Self.Buff(t, now, ally, duration: 1250);
        }
        else
        {
            _ready = new(Self.Generation, power); Arena.Schedule(now + 500, new KitTickEvent(Self.Id, _ready)); Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id, 1));
        }
        Cooldown(slot, now);
    }
    public override IReadOnlyList<BattleFactEnvelope> Presentation(long now) => _ready is not null && Self.Alive
        ? [new(new SkillFact(Self.Id, 323301, Self.PositionAt(now), Self.PositionAt(now), Self.Id, 1))] : [];
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
