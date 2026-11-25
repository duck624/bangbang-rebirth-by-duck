namespace BangBang.Domain;

/// <summary>Local source Baymax: teammate tether, moving interception and once-versioned energy refunds.</summary>
public sealed class BaymaxSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override void Resource(int delta, long now) => Resource(delta);
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 347100, [1] = 347201, [2] = 347301, [10] = 347401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 1 };
    private sealed class CastState(ActorLife target, int generation, SourceDecimal power, SourceDecimal maxHp) { public readonly ActorLife Target = target; public readonly int Generation = generation; public readonly SourceDecimal Power = power, MaxHp = maxHp; public int Version, GuardVersion; public long Previous; public HashSet<ActorLife> Hits = []; }
    private sealed record Mp(int Generation, int? Version = null) : SourceKitEvent;
    private sealed record LinkTick(CastState Cast) : SourceKitEvent;
    private sealed record Ready(CastState Cast) : SourceKitEvent;
    private sealed record DashTick(CastState Cast) : SourceKitEvent;
    private sealed record Form(int Generation, SourceDecimal Power, long End);
    private sealed record FormTick(Form Cast) : SourceKitEvent;
    private sealed record Expire(uint Id) : SourceKitEvent;
    private CastState? _ready, _dash, _link; private Form? _form; private int _eCount = 3; private long _eNext, _passiveAt;
    public override bool CastLocked => _ready is not null || _dash is not null;
    public override bool WalkingLocked => _ready is not null;
    public override bool AcceptsOutsideAim(int slot, long now) => slot is 2 or 10;
    internal bool BotReady => _ready is not null;
    internal bool BotDash => _dash is not null;
    internal bool BotForm => _form is not null;
    internal int? BotLinkTarget => _link?.Target.ObjectId;

    public override IReadOnlyList<SourceStockState> StockState() => [new(1, _eCount, _eNext)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks) { foreach (var s in stocks) { if (s.Slot == 1) { _eCount = s.Count; _eNext = s.NextCharge; } } }
    public override SkillStatus Status(int slot, long now) => new(slot == 10 && _link is not null ? 347421 : Slots[slot], slot, slot == 1 ? _eCount : -1, Self.Cooldowns[slot], slot == 1 ? _eNext : 0);
    private void LinkSlot(long now) { Cooldown(10, now, true); Cooldown(10, now); }
    private void Resource(int delta) { if (Self.TryBorrowResource(delta, Arena.Now)) return; if (Self.Stasis) return; int old = Self.Mp; Self.Mp = Math.Clamp(Self.Mp + delta, 0, (int)Self.BaseStat("iMp").TruncateInt64()); if (old != Self.Mp) Arena.Emit(new MpFact(Self.Id, Self.Mp)); }
    public override void Spawn(long now) { Self.Mp = (int)Self.BaseStat("iMp").TruncateInt64(); _ready = _dash = _link = null; _form = null; Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Mp(Self.Generation))); Self.Buff(347101, now); Arena.Emit(new MpFact(Self.Id, Self.Mp)); if (_passiveAt > now) Self.Buff(347103, now, duration: (int)(_passiveAt - now)); LinkSlot(now); }
    public override void Emergency(long now)
    {
        if (!Self.Alive || now < _passiveAt) return; var target = Arena.Actors.Where(a => a.Alive && a.Camp == Self.Camp && a.Hp <= a.MaxHp * D(".3") && SourceBattleMap.Distance(Self.PositionAt(now), a.PositionAt(now)) <= 360).OrderBy(a => a.Hp / a.MaxHp).ThenBy(a => a.Id).FirstOrDefault();
        if (target is null) return; _passiveAt = now + 30000; Self.Buff(347103, now); Self.Buff(347102, now, target); Self.Buff(347104, now, target); target.RestoreHp(Self.Stat("iAttack", now) * D("4.5"), now);
    }
    private bool ValidLink(long now) => _link is { } cast && Self.Alive && Self.Mp > 0 && Arena.Actor(cast.Target.ObjectId) is { Alive: true } target && target.Life == cast.Target && target.HasBuff(347401, now) && target.Buffs.Version(347401) == cast.Version && SourceBattleMap.Distance(Self.PositionAt(now), target.PositionAt(now)) <= 360;
    private void EndLink(long now) { var cast = _link; _link = null; if (cast is null) return; Self.RemoveBuff(347402, now); var target = Arena.Actor(cast.Target.ObjectId); if (target?.Buffs.Version(347401) == cast.Version) target.RemoveBuff(347401, now); LinkSlot(now); }
    private void ClearGuard(CastState cast, long now) { var target = Arena.Actor(cast.Target.ObjectId); if (target?.Buffs.Version(347303) == cast.GuardVersion) target.RemoveBuff(347303, now); }
    public override void Interrupt(long now)
    {
        var cast = _ready ?? _dash; if (cast is not null) { bool wasDash = _dash is not null; _ready = _dash = null; if (wasDash) { Self.Position = Self.StopPosition(now); Self.Motion = null; Self.ForcedUntil = 0; Arena.Emit(new PositionFact(Self.Id, Self.Position)); } ClearGuard(cast, now); Self.RemoveBuff(347302, now); Arena.Emit(new InterruptFact(Self.Id, 347301)); }
        if (!Self.Alive) { EndLink(now); _form = null; }
        Self.SyncSpeed(now);
    }
    public override void TargetDied(SourceActorState target, long now) { if (_link?.Target.ObjectId == target.Id) EndLink(now); if ((_ready ?? _dash)?.Target.ObjectId == target.Id) Interrupt(now); }
    public override void Update(long now) { if (CastLocked && (Self.Sealed(2, now) || _dash is not null && Self.Motion is null)) Interrupt(now); if (_link is not null && !ValidLink(now)) EndLink(now); while (_eNext != 0 && _eNext <= now) { _eCount = Math.Min(3, _eCount + 1); _eNext = _eCount < 3 ? _eNext + Self.SkillCooldown(6000) : 0; Cooldown(1, now); } Emergency(now); }
    private void Push(SourceActorState target, MapPoint center, int distance, int speed, long now)
    {
        if (!target.Alive || target.Kit.CcImmune(false) || Arena.Controls.CcImmune(target.ControlState(), now)) return; var current = target.PositionAt(now); var start = target.StopPosition(now); double length = SourceBattleMap.Distance(center, start); var dest = length > 0 ? SourceGeometry.PointAt(center, start, 1 + distance / length) : new(start.X + distance, start.Y); if (start != current) { target.Position = start; target.Motion = null; }
        target.Kit.Interrupt(now); if (start != current) Arena.Emit(new PositionFact(target.Id, start)); target.SetMotion(start, dest, speed, now, 1); target.ForcedUntil = target.Motion!.Value.End; Arena.Emit(new PositionFact(target.Id, target.Motion.Value.Destination, speed, 1));
    }
    private void Arrive(CastState cast, SourceActorState target, long now)
    {
        _dash = null; Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = 0; ClearGuard(cast, now); Self.RemoveBuff(347302, now); Self.AddShield(347321, cast.MaxHp * D(".5"), now); target.AddShield(347331, cast.MaxHp * D(".5"), now, caster: Self); Self.Buff(347322, now, target);
        foreach (var enemy in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(Self.Position, a.PositionAt(now)) <= 216).ToArray()) Push(enemy, Self.Position, 240, 480, now);
        _form = new(Self.Generation, cast.Power, now + 10000); foreach (int buff in new[] { 347324, 347325, 347326, 347327 }) Self.Buff(buff, now); Arena.Schedule(now + 500, new KitTickEvent(Self.Id, new FormTick(_form))); Self.SyncSpeed(now);
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, basic: true, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        if (flight.Path.Template != 347201) return false; if (now < flight.Path.Finish) { Arena.Schedule(flight.Path.Finish, new ProjectileTickEvent(flight.Id)); return true; }
        var pos = flight.Path.Destination; uint id = Arena.AddObject(Self, 347201, pos); Arena.Schedule(now + 100, new KitTickEvent(Self.Id, new Expire(id))); Arena.EndFlight(flight.Id, true); bool hit = false;
        foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 120).ToArray()) { hit = true; Self.Damage(target, flight.Raw, now); Push(target, pos, 120, 360, now); Self.Buff(347213, now, target); }
        if (hit && Self.Alive && Self.Life == flight.SourceLife) { int previous = Self.Buffs.Version(347214); Self.Buff(347214, now); if (Self.Buffs.Version(347214) != previous && Self.HasBuff(347214, now) && Self.Buffs.LastCaster(347214) == Self.Id) for (int i = 1; i <= 5; i++) Arena.Schedule(now + i * 200, new KitTickEvent(Self.Id, new Mp(Self.Generation, Self.Buffs.Version(347214)))); }
        return true;
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Expire e: Arena.RemoveObject(e.Id); break;
            case Mp mp: if (Self.Alive && Self.Generation == mp.Generation && (!mp.Version.HasValue || Self.Buffs.Version(347214) == mp.Version)) { if (!mp.Version.HasValue) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, mp)); Resource(5); } break;
            case LinkTick tick:
                if (!ReferenceEquals(_link, tick.Cast)) return; if (!ValidLink(now) || Self.Mp < 10) { EndLink(now); return; }
                var ally = Arena.Actor(tick.Cast.Target.ObjectId)!; Resource(-10); Self.RestoreHp(tick.Cast.Power, now); ally.RestoreHp(tick.Cast.Power, now); if (Self.Mp == 0) EndLink(now); else Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, tick)); break;
            case Ready r:
                if (!ReferenceEquals(_ready, r.Cast)) return; var target = Arena.Actor(r.Cast.Target.ObjectId); if (!Self.Alive || target?.Alive != true || target.Life != r.Cast.Target || Self.Sealed(2, now) || Arena.Controls.Blocked(Self.ControlState(), "attack", now)) { Interrupt(now); return; }
                _ready = null; _dash = r.Cast; var start = Self.PositionAt(now); var dest = target.PositionAt(now); Self.SetMotion(start, dest, 720, now, 3); Self.ForcedUntil = Self.Motion!.Value.End; r.Cast.Previous = now; Self.Buff(347302, now); Arena.Emit(new SkillFact(Self.Id, 347301, start, dest, target.Id)); Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 720, 3)); Arena.Schedule(Math.Min(now + 20, Self.ForcedUntil), new KitTickEvent(Self.Id, new DashTick(r.Cast))); Self.SyncSpeed(now); break;
            case DashTick tick:
                var cast = tick.Cast; if (!ReferenceEquals(_dash, cast)) return; var followed = Arena.Actor(cast.Target.ObjectId); if (Self.Motion is null || !Self.Alive || followed?.Alive != true || followed.Life != cast.Target || Self.Sealed(2, now) || Arena.Controls.Blocked(Self.ControlState(), "attack", now)) { Interrupt(now); return; }
                var begin = Self.PositionAt(cast.Previous); var end = Self.PositionAt(now);
                foreach (var enemy in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !cast.Hits.Contains(a.Life)).ToArray()) if (SourceProjectileRules.ActorContact(begin, end, enemy.ProjectileView(cast.Previous, now)) is not null) { cast.Hits.Add(enemy.Life); Self.Damage(enemy, cast.Power * D("2.66"), now); Self.Buff(347312, now, enemy); if (!ReferenceEquals(_dash, cast) || !Self.Alive) return; if (Self.Motion is null) { Interrupt(now); return; } }
                var current = followed.PositionAt(now); if (SourceBattleMap.Distance(end, current) <= 1) { Arrive(cast, followed, now); return; }
                if (Self.Motion!.Value.Destination != current) { Self.SetMotion(end, current, 720, now, 3); Self.ForcedUntil = Self.Motion!.Value.End; Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 720, 3)); }
                cast.Previous = now; Arena.Schedule(Math.Min(now + 20, Math.Max(now + 1, Self.ForcedUntil)), new KitTickEvent(Self.Id, tick)); break;
            case FormTick tick:
                if (!ReferenceEquals(_form, tick.Cast) || !Self.Alive || Self.Generation != tick.Cast.Generation) return; var center = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, 347321, center, center, Self.Id)); foreach (var enemy in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(center, a.PositionAt(now)) <= 144).ToArray()) { Self.Damage(enemy, tick.Cast.Power * D(".5"), now); Push(enemy, center, 72, 480, now); }
                if (now < tick.Cast.End) Arena.Schedule(now + 500, new KitTickEvent(Self.Id, tick)); else _form = null; break;
        }
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (slot == 10 && _link is not null && Self.Alive && Self.Cooldowns[10] <= now) { EndLink(now); return; }
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        var target = Arena.Actor(targetId); if (slot is 2 or 10) { if (target?.Alive != true || target.Camp != Self.Camp || target == Self || slot == 2 && (target.Id >> 26) != 0 || SourceBattleMap.Distance(start, target.PositionAt(now)) > (slot == 2 ? 1200 : 336)) return; } else if (!Arena.Map.Inside(dest) || slot == 0 && start == dest) return;
        if (slot == 1 && (_eCount == 0 || SourceBattleMap.Distance(start, dest) > 600) || slot == 10 && Self.Mp < 20) return;
        var power = Self.Stat("iAttack", now); Self.Cooldowns[slot] = now + (slot == 0 ? Self.FireInterval(now) : slot == 1 ? Self.SkillCooldown(1250, 1) : slot == 2 ? Self.SkillCooldown(25000, 2) : 1000);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "physical", basic: true);
        else if (slot == 1) { _eCount--; if (_eNext == 0) _eNext = now + Self.SkillCooldown(6000); double factor = Self.HasBuff(10400233, now) ? 1.15 : 1; int duration = (int)Math.Round(500 / factor, MidpointRounding.ToEven), speed = Math.Max(1, (int)Math.Round(SourceBattleMap.Distance(start, dest) * 2 * factor, MidpointRounding.ToEven)); Arena.RegisterSourceFlight(Self, new(skill, start, dest, now, now + duration, speed, now, start), power * 2, "physical", power); }
        else { var cast = new CastState(target!.Life, Self.Generation, power, Self.MaxHp); if (slot == 2) { Self.Position = start; Self.Motion = null; _ready = cast; Self.Buff(347303, now, target); cast.GuardVersion = target.Buffs.Version(347303); Arena.Schedule(now + 500, new KitTickEvent(Self.Id, new Ready(cast))); Arena.Emit(new SkillFact(Self.Id, skill, start, target.PositionAt(now), target.Id, 1)); Self.SyncSpeed(now); } else { Resource(-20); Self.Buff(347401, now, target); Self.Buff(347402, now); cast.Version = target.Buffs.Version(347401); _link = cast; Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new LinkTick(cast))); LinkSlot(now); } }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
