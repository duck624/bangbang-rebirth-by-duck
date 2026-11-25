namespace BangBang.Domain;

/// <summary>Local source Hikari: projectile wards, finite wind marks and three mobile Space pulses.</summary>
public sealed class HikariSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 382100, [1] = 382201, [2] = 382301, [10] = 382401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 1 };
    private sealed record Temple(int Generation, SourceDecimal MaxHp);
    private sealed record TempleTick(Temple Cast, int Index) : SourceKitEvent;
    private sealed record Eye(MapPoint Position, SourceDecimal Power) : SourceKitEvent;
    private sealed record EyeTick(ActorLife Target, int Version) : SourceKitEvent;
    private sealed record Expire(uint Id) : SourceKitEvent;
    private Temple? _ready, _temple; private int _eCount = 2; private long _eNext;
    public override bool CastLocked => _ready is not null;
    public override bool WalkingLocked => _ready is not null;
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 2;
    internal bool BotTemple => _temple is not null;

    public override IReadOnlyList<SourceStockState> StockState() => [new(1, _eCount, _eNext)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks) { foreach (var s in stocks) { if (s.Slot == 1) { _eCount = s.Count; _eNext = s.NextCharge; } } }
    public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 1 ? _eCount : -1, slot == 2 && _temple is not null ? 0 : Self.Cooldowns[slot], slot == 1 ? _eNext : 0);
    public override void Spawn(long now) { Self.Buff(382101, now); Self.Buff(382102, now); }
    private SourceActorState[] Near(MapPoint center, int radius, long now, bool allied = false) => Arena.Actors.Where(a => a.Alive && (a.Camp == Self.Camp) == allied && (allied || !a.Untargetable) && SourceBattleMap.Distance(center, a.PositionAt(now)) <= radius).ToArray();
    private void Inspire(long now) { if (Self.BorrowExecution is not null) return; Self.Buff(382122, now); Self.Buff(382123, now); foreach (var target in Near(Self.PositionAt(now), 432, now, true)) Self.Buff(382121, now, target); }
    private void Mark(SourceActorState target, long now) { if (Self.BorrowExecution is not null) return; foreach (int buff in new[] { 382111, 382112, 382113 }) Self.Buff(buff, now, target); }
    private void Impact(SourceActorState target, SourceDecimal power, SourceDecimal ratio, long now)
    {
        var missing = target.MaxHp - target.Hp; bool lost = Self.Damage(target, power, now, school: "energy");
        if (target.Alive && ratio != 0) lost |= Self.Damage(target, missing * ratio, now, school: "true"); if (lost) Mark(target, now);
    }
    private void Object(int template, MapPoint pos, int lifetime, long now)
    { uint id = Arena.AddObject(Self, template, pos); Arena.Schedule(now + lifetime, new KitTickEvent(Self.Id, new Expire(id))); }
    private void EndTemple(long now)
    {
        if (_temple is null) return; _temple = null; Self.Cooldowns[2] = now + Self.SkillCooldown(30000, 2);
        foreach (int buff in new[] { 382301, 382302, 382303, 382304 }) Self.RemoveBuff(buff, now); Self.Buff(382331, now); Cooldown(2, now);
    }
    public override void Interrupt(long now)
    {
        if (_ready is not null) { _ready = null; Self.Cooldowns[2] = now + Self.SkillCooldown(8000, 2); Arena.Emit(new InterruptFact(Self.Id, 382301)); Cooldown(2, now); Self.RemoveBuff(382322, now); }
        if (!Self.Alive && _temple is not null) EndTemple(now); Self.SyncSpeed(now);
    }
    public override void Update(long now)
    {
        if (_ready is not null && Self.Sealed(2, now)) Interrupt(now);
        while (_eNext != 0 && _eNext <= now) { _eCount = Math.Min(2, _eCount + 1); _eNext = _eCount < 2 ? _eNext + Self.SkillCooldown(6000) : 0; Cooldown(1, now); }
    }
    private void Pull(SourceActorState target, MapPoint center, long now)
    {
        var current = target.PositionAt(now); if (current == center || target.Kit.CcImmune(false) || Arena.Controls.CcImmune(target.ControlState(), now)) return;
        var start = target.StopPosition(now); double distance = SourceBattleMap.Distance(start, center); var dest = distance > 0 ? SourceGeometry.PointAt(start, center, Math.Min(1, 120 / distance)) : start;
        if (start != current) { target.Position = start; target.Motion = null; }
        target.Kit.Interrupt(now); if (start != current) Arena.Emit(new PositionFact(target.Id, start));
        target.SetMotion(start, dest, 360, now, 1); target.ForcedUntil = target.Motion!.Value.End; Arena.Emit(new PositionFact(target.Id, target.Motion.Value.Destination, 360, 1));
    }
    private void Pulse(Temple cast, int index, long now)
    {
        var center = Self.PositionAt(now); var rate = index == 1 ? D(".1") : D(".05");
        foreach (var target in Near(center, 432, now, true)) { target.Cleanse(now); Self.Buff(382121, now, target); target.RestoreHp(cast.MaxHp * rate, now); }
        foreach (var target in Near(center, 432, now))
        {
            if (Self.Damage(target, (target.MaxHp - target.Hp) * rate, now, school: "true")) Mark(target, now);
            foreach (int buff in new[] { 382605, 382606, 382607, 382608 }) Self.Buff(buff, now, target); if (target.Alive) Pull(target, center, now);
        }
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Expire expire: Arena.RemoveObject(expire.Id); break;
            case Eye eye:
                Object(382402, eye.Position, 550, now);
                foreach (var target in Near(eye.Position, 168, now))
                {
                    Impact(target, eye.Power, 0, now); Self.Buff(382412, now, target);
                    if (target.Alive && target.HasBuff(382412, now)) for (int i = 1; i <= 3; i++) Arena.Schedule(now + i * 1500, new KitTickEvent(Self.Id, new EyeTick(target.Life, target.Buffs.Version(382412))));
                }
                break;
            case EyeTick tick:
                var victim = Arena.Actor(tick.Target.ObjectId)!; if (!victim.Alive || victim.Life != tick.Target || !victim.HasBuff(382412, now) || victim.Buffs.Version(382412) != tick.Version) return;
                if (Self.Damage(victim, (victim.MaxHp - victim.Hp) * D(".05"), now, school: "true", periodic: true)) Mark(victim, now); Self.Buff(382422, now, victim); break;
            case TempleTick tick:
                var cast = tick.Cast;
                if (tick.Index == 1)
                {
                    if (!ReferenceEquals(_ready, cast) || !Self.Alive || Self.Generation != cast.Generation) return; if (Self.Sealed(2, now)) { Interrupt(now); return; }
                    _ready = null; _temple = cast; Self.SyncSpeed(now); var pos = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, 382301, pos, pos, Self.Id));
                    foreach (int buff in new[] { 382301, 382302, 382303, 382304 }) Self.Buff(buff, now);
                }
                else if (!ReferenceEquals(_temple, cast) || !Self.Alive || Self.Generation != cast.Generation) return;
                Pulse(cast, tick.Index, now); if (tick.Index == 3) EndTemple(now); else Arena.Schedule(now + 1500, new KitTickEvent(Self.Id, new TempleTick(cast, tick.Index + 1))); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: "energy", basic: flight.Basic, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; if (path.Template == 382100) return false;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        var contact = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable).Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous, now), 72)))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).FirstOrDefault();
        if (contact.Actor is { } target)
        {
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)))
            { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            var center = Rounded(SourceGeometry.PointAt(start, end, contact.Hit!.Value)); Object(382201, center, 380, now);
            foreach (var victim in Near(center, 168, now)) { Impact(victim, flight.Power, D(".05"), now); Self.Buff(382213, now, victim); Self.Buff(382214, now, victim); }
            Arena.EndFlight(flight.Id, true); return true;
        }
        if (now >= path.Finish) Arena.EndFlight(flight.Id, false); else { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot == 1 && _eCount == 0 || slot == 2 && _temple is not null || slot != 2 && (!Arena.Map.Inside(dest) || start == dest)) return;
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 3000, 2 => 30000, _ => 8000 }, slot); if (slot != 0) Inspire(now);
        if (slot is 0 or 1)
        { if (slot == 1) { _eCount--; if (_eNext == 0) _eNext = now + Self.SkillCooldown(6000); } Arena.Shoot(Self, skill, start, dest, power, "energy", basic: slot == 0, power: power, throughWalls: slot == 1); }
        else if (slot == 10)
        { if (SourceBattleMap.Distance(start, dest) > 600) dest = Rounded(SourceGeometry.PointAt(start, dest, 600 / SourceBattleMap.Distance(start, dest))); Object(382401, dest, 750, now); Arena.Schedule(now + 750, new KitTickEvent(Self.Id, new Eye(dest, power))); }
        else
        {
            var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); _ready = new(Self.Generation, Self.MaxHp); Self.Position = stopped ? body : start; Self.Motion = null;
            foreach (var target in Near(start, 432, now)) Self.Buff(382321, now, target); Self.Buff(382322, now); Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id, Ready: 1)); Self.SyncSpeed(now); Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new TempleTick(_ready, 1)));
        }
        Cooldown(slot, now);
    }
    private static MapPoint Rounded(MapPoint p) => new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven));
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
