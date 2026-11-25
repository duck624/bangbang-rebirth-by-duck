namespace BangBang.Domain;

/// <summary>Local source Thor: charged chains, interrupted hammer windup and persistent thunder fields.</summary>
public sealed class ThorSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 313100, [1] = 313201, [2] = 313301, [10] = 313401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 1 };
    private sealed record Hammer(int Generation, MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed record RemoveCue(uint Id) : SourceKitEvent;
    private sealed record Strike(uint Id, int Generation, MapPoint Position, SourceDecimal Power) : SourceKitEvent;
    private sealed record Field(uint Id, MapPoint Position, SourceDecimal Power);
    private sealed record FieldTick(uint Token) : SourceKitEvent;
    private sealed record FieldEnd(uint Token) : SourceKitEvent;
    private int _eCount = 2;
    private long _eNextCharge;
    private Hammer? _ready;
    private readonly Dictionary<uint, Field> _fields = [];
    public override bool CastLocked => _ready is not null;
    internal bool BotHasFields => _fields.Count > 0;

    public override IReadOnlyList<SourceStockState> StockState() => [new(1, _eCount, _eNextCharge)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks) { foreach (var s in stocks) { if (s.Slot == 1) { _eCount = s.Count; _eNextCharge = s.NextCharge; } } }
    public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 1 ? _eCount : -1, Self.Cooldowns[slot], slot == 1 ? _eNextCharge : 0);
    public override void Spawn(long now) => Self.Buff(313101, now);
    public override void Update(long now)
    {
        if (_eNextCharge == 0 || now < _eNextCharge) return;
        while (_eCount < 2 && now >= _eNextCharge) { _eCount++; _eNextCharge += Self.SkillCooldown(6000); }
        if (_eCount == 2) _eNextCharge = 0;
        Cooldown(1, now);
    }
    public override void Interrupt(long now)
    {
        if (_ready is null) return;
        _ready = null; Self.Cooldowns[2] = now + Self.SkillCooldown(10000, 2);
        Arena.Emit(new InterruptFact(Self.Id, 313301)); Cooldown(2, now);
    }
    private void LightningHit(SourceActorState target, SourceDecimal raw, long now, bool periodic = false)
    {
        if (Self.BorrowExecution is not null) { Self.Damage(target, raw, now, "energy", periodic: periodic); return; }
        int generation = target.Generation;
        bool lost = Self.Damage(target, raw, now, school: "energy", periodic: periodic);
        if (!lost || !target.Alive || target.Generation != generation) return;
        Self.Damage(target, target.MaxHp * D(".03"), now, school: "true", periodic: periodic);
        if (!target.Alive || target.HasBuff(313121, now)) return;
        int stage = target.HasBuff(313132, now) ? 2 : target.HasBuff(313131, now) ? 1 : 0;
        foreach (int buff in new[] { 313131, 313132 }) if (target.HasBuff(buff, now)) target.RemoveBuff(buff, now);
        if (stage == 2) { Self.Buff(313121, now, target); Self.Buff(313133, now, target); }
        else Self.Buff(313131 + stage, now, target);
    }
    private void AddField(MapPoint pos, SourceDecimal power, long now)
    {
        uint id = Arena.AddObject(Self, 313302, pos); _fields[id] = new(id, pos, power);
        foreach (int offset in new[] { 900, 1800, 2700, 3600 }) Arena.Schedule(now + offset, new KitTickEvent(Self.Id, new FieldTick(id)));
        Arena.Schedule(now + 4000, new KitTickEvent(Self.Id, new FieldEnd(id)));
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case RemoveCue cue: Arena.RemoveObject(cue.Id, true); break;
            case Hammer hammer:
                if (!ReferenceEquals(_ready, hammer) || !Self.Alive || Self.Generation != hammer.Generation) return;
                _ready = null; Arena.Shoot(Self, 313301, Self.PositionAt(now), hammer.Destination, hammer.Power * D("1.7"), "energy", power: hammer.Power); break;
            case Strike strike:
                Arena.RemoveObject(strike.Id, true);
                if (!Self.Alive || Self.Generation != strike.Generation) return;
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(strike.Position, a.PositionAt(now)) <= 120).ToArray())
                { LightningHit(target, strike.Power * D("2.29"), now); Self.Buff(313412, now, target); }
                break;
            case FieldTick tick:
                if (!_fields.TryGetValue(tick.Token, out var field)) return;
                // Source explicitly keeps an existing field alive across its owner's death.
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(field.Position, a.PositionAt(now)) <= 192).ToArray())
                { LightningHit(target, field.Power * D(".85"), now, true); Self.Buff(313312, now, target); }
                break;
            case FieldEnd end:
                if (_fields.Remove(end.Token, out var finished)) Arena.RemoveObject(finished.Id, true); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: flight.School,
        basic: flight.Basic, sourceLife: flight.SourceLife, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; if (path.Template is not (313201 or 313211 or 313301)) return false;
        bool chain = path.Template != 313301;
        MapPoint start, end, aim = path.Destination; IEnumerable<SourceActorState> candidates;
        if (chain)
        {
            var target = path.Target.HasValue ? Arena.Actor(path.Target.Value.ObjectId) : null;
            if (target is null || !target.Alive || target.Life != path.Target) { Arena.EndFlight(flight.Id, false); return true; }
            start = path.Position; aim = target.PositionAt(now);
            end = SourceGeometry.PointAt(start, aim, Math.Min(1, path.Speed * (now - path.Previous) / 1000d / Math.Max(1, SourceBattleMap.Distance(start, aim))));
            if (aim != path.Destination) Arena.Emit(new ProjectileAimFact(flight.Id, start, aim));
            candidates = [target];
        }
        else
        {
            start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
            end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
            candidates = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp);
        }
        var contact = candidates.Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous, now))))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).FirstOrDefault();
        if (contact.Actor is { } blocked && (blocked.Kit.AvoidProjectile(flight, now) || blocked.Kit.TryReflectProjectile(flight, now) || blocked.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => blocked.HasBuff(t, now))))
        { if (blocked.HasBuff(351401, now)) blocked.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
        if (contact.Actor is not null || now >= path.Finish)
        {
            var impact = SourceGeometry.PointAt(start, end, contact.Hit ?? 1);
            var pos = new MapPoint(Math.Round(impact.X, MidpointRounding.ToEven), Math.Round(impact.Y, MidpointRounding.ToEven));
            Arena.EndFlight(flight.Id, true);
            if (!chain)
            {
                foreach (var actor in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 192).ToArray()) LightningHit(actor, flight.Raw, now);
                if (Self.Alive && Self.Life == flight.SourceLife) AddField(pos, flight.Power, now);
            }
            else if (contact.Actor is { } target)
            {
                LightningHit(target, flight.Raw, now); flight.ObjectHits.Add(target.Id);
                var next = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !flight.ObjectHits.Contains(a.Id) && !a.Untargetable && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 336)
                    .OrderBy(a => SourceBattleMap.Distance(pos, a.PositionAt(now))).ThenBy(a => a.Id).FirstOrDefault();
                if (flight.ObjectHits.Count < 5 && next is not null && Self.Alive && Self.Life == flight.SourceLife)
                {
                    var bounce = Arena.Shoot(Self, 313211, pos, next.PositionAt(now), flight.Raw * D(".75"), "energy", target: next, power: flight.Power);
                    bounce?.ObjectHits.UnionWith(flight.ObjectHits);
                }
            }
        }
        else { flight.Path = path with { Position = end, Previous = now, Destination = aim }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (!Arena.Map.Inside(dest) || slot is 0 or 2 && start == dest) return;
        var target = Arena.Actor(targetId);
        if (slot == 1 && (_eCount == 0 || target is null || !target.Alive || target.Camp == Self.Camp || target.Untargetable || SourceBattleMap.Distance(start, target.PositionAt(now)) > 600)) return;
        if (slot == 10 && SourceBattleMap.Distance(start, dest) > 600) return;
        var power = Self.Stat("iEgAtk", now);
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 3000, 2 => 25000, _ => 8000 }, slot);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true);
        else if (slot == 1)
        {
            _eCount--; if (_eNextCharge == 0) _eNextCharge = now + Self.SkillCooldown(6000);
            Arena.Shoot(Self, skill, start, target!.PositionAt(now), power * D("1.93"), "energy", target: target, power: power);
        }
        else if (slot == 2)
        {
            _ready = new(Self.Generation, dest, power); Arena.Schedule(now + 150, new KitTickEvent(Self.Id, _ready));
            Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1));
        }
        else
        {
            uint cue = Arena.AddObject(Self, 313401, dest), strike = Arena.AddObject(Self, 313402, dest);
            Arena.Schedule(now + 500, new KitTickEvent(Self.Id, new RemoveCue(cue)));
            Arena.Schedule(now + 600, new KitTickEvent(Self.Id, new Strike(strike, Self.Generation, dest, power)));
        }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
