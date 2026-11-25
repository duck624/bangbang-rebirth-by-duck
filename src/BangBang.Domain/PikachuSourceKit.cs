namespace BangBang.Domain;

/// <summary>Local source Pikachu: five-mark detonation, mobile contact, five-second discharge and charged piercing R.</summary>
public sealed class PikachuSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 321100, [1] = 321201, [2] = 321301, [10] = 321401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 10 };
    private static readonly int[] Marks = [321121, 321122, 321123, 321124];
    private sealed record Ready(int Slot, int Generation, MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed record Contact(SourceDecimal Power, long End) : SourceKitEvent
    { public long Previous; public readonly HashSet<ActorLife> Hits = []; }
    private sealed record Discharge(SourceDecimal Power, long End) : SourceKitEvent;
    private Ready? _ready;
    private Contact? _contact;
    private Discharge? _discharge;
    private int _rCount = 2;
    private long _rNextCharge;
    public override bool CastLocked => _ready is not null;
    internal bool BotDischarge => _discharge is not null;
    internal bool BotContact => _contact is not null;
    internal int BotRCount => _rCount;

    public override IReadOnlyList<SourceStockState> StockState() => [new(10, _rCount, _rNextCharge)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks) { foreach (var s in stocks) { if (s.Slot == 10) { _rCount = s.Count; _rNextCharge = s.NextCharge; } } }
    public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 10 ? _rCount : -1, Self.Cooldowns[slot], slot == 10 ? _rNextCharge : 0);
    public override void Update(long now)
    {
        if (_rNextCharge == 0 || now < _rNextCharge) return;
        while (_rCount < 2 && now >= _rNextCharge) { _rCount++; _rNextCharge += Self.SkillCooldown(6000); }
        if (_rCount == 2) _rNextCharge = 0;
        Cooldown(10, now);
    }
    public override void Interrupt(long now)
    {
        if (_ready is { } ready) { _ready = null; Arena.Emit(new InterruptFact(Self.Id, Slots[ready.Slot])); }
        if (!Self.Alive) { _contact = null; _discharge = null; }
    }
    private void Mark(SourceActorState target, int count, long now, bool periodic = false)
    {
        if (Self.BorrowExecution is not null) return;
        for (int i = 0; i < count && target.Alive; i++)
        {
            int stage = Marks.Select((t, index) => target.HasBuff(t, now) ? index + 1 : 0).Max();
            foreach (int mark in Marks) if (target.HasBuff(mark, now)) target.RemoveBuff(mark, now);
            if (stage < 4) Self.Buff(Marks[stage], now, target);
            else
            {
                Self.Buff(321111, now, target); Self.Damage(target, target.MaxHp * D(".1"), now, school: "energy", periodic: periodic);
                foreach (int buff in new[] { 321113, 321114, 321115 }) Self.Buff(buff, now, target);
            }
            Self.Buff(321102, now, target);
        }
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Ready ready:
                if (!ReferenceEquals(_ready, ready) || !Self.Alive || Self.Generation != ready.Generation) return;
                _ready = null; var start = Self.PositionAt(now);
                if (ready.Slot == 10)
                { Arena.Shoot(Self, 321401, start, ready.Destination, ready.Power * D("1.55"), "energy", power: ready.Power); return; }
                double distance = SourceBattleMap.Distance(start, ready.Destination); if (distance == 0) return;
                var end = SourceGeometry.PointAt(start, ready.Destination, 360 / distance);
                Self.SetMotion(start, end, 720, now, 3); Self.ForcedUntil = Self.Motion!.Value.End;
                _contact = new(ready.Power, now + 4000) { Previous = now }; Arena.Schedule(now + 20, new KitTickEvent(Self.Id, _contact));
                Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 720, 3)); Arena.Emit(new SkillFact(Self.Id, 321201, start, Self.Motion.Value.Destination));
                foreach (int buff in new[] { 321202, 321203, 321204, 321205, 321221 }) Self.Buff(buff, now);
                break;
            case Contact contact:
                if (!ReferenceEquals(_contact, contact) || !Self.Alive) return;
                if (now > contact.End) { _contact = null; return; }
                var previous = Self.PositionAt(contact.Previous); var current = Self.PositionAt(now);
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !contact.Hits.Contains(a.Life)).ToArray())
                {
                    if (SourceProjectileRules.ActorContact(previous, current, target.ProjectileView(contact.Previous, now), 73) is null) continue;
                    contact.Hits.Add(target.Life); Self.Damage(target, contact.Power * D("1.85"), now, school: "energy");
                    Mark(target, 2, now); Self.Buff(321213, now, target);
                }
                contact.Previous = now;
                if (now < contact.End) Arena.Schedule(Math.Min(now + 20, contact.End), new KitTickEvent(Self.Id, contact));
                else _contact = null;
                break;
            case Discharge discharge:
                if (!ReferenceEquals(_discharge, discharge) || !Self.Alive) return;
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(Self.PositionAt(now), a.PositionAt(now)) <= 240).ToArray())
                {
                    Self.Damage(target, discharge.Power * D(".75"), now, school: "energy", lifesteal: D(".3"), periodic: true); Mark(target, 1, now, true);
                }
                if (now < discharge.End) Arena.Schedule(now + 500, new KitTickEvent(Self.Id, discharge)); else _discharge = null;
                break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    {
        Self.Damage(target, flight.Raw, now, school: flight.School, basic: flight.Basic,
            sourceLife: flight.SourceLife, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
        if (flight.Path.Template == 321100 && Self.Alive && Self.Life == flight.SourceLife) Mark(target, 1, now);
    }
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; if (path.Template != 321401) return false;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        var contacts = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !flight.Hits.Contains(a.Life))
            .Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous, now), 84)))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).ToArray();
        foreach (var (target, _) in contacts)
        {
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)))
            { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            flight.Hits.Add(target.Life); Self.Damage(target, flight.Raw, now, school: "energy"); Self.Buff(321402, now, target);
            if (!Self.Alive || Self.Life != flight.SourceLife) continue;
            if (_rNextCharge != 0)
            {
                _rNextCharge = Math.Max(now, _rNextCharge - 1000);
                Self.ExpireStatLoans(now); Update(now); Self.SyncSpeed(now); Self.Regenerate(now); Cooldown(10, now);
            }
            Mark(target, 1, now);
        }
        if (now >= path.Finish) Arena.EndFlight(flight.Id, false);
        else { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (slot != 2 && (!Arena.Map.Inside(dest) || start == dest) || slot == 10 && _rCount == 0) return;
        var power = Self.Stat("iEgAtk", now);
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, 2 => 25000, _ => 1000 }, slot);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true);
        else if (slot is 1 or 10)
        {
            if (slot == 10) { _rCount--; if (_rNextCharge == 0) _rNextCharge = now + Self.SkillCooldown(6000); }
            _ready = new(slot, Self.Generation, dest, power); Arena.Schedule(now + 150, new KitTickEvent(Self.Id, _ready));
            Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1));
        }
        else
        {
            _discharge = new(power, now + 5000); Arena.Schedule(now + 500, new KitTickEvent(Self.Id, _discharge));
            Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id));
            foreach (int buff in new[] { 321301, 321302, 321303, 321304 }) Self.Buff(buff, now, duration: 5000);
        }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
