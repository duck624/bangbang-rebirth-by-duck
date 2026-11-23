namespace BangBang.Domain;

/// <summary>Local source Ox King: actual HP-loss thresholds, shield conversion and a bounded carrying dash.</summary>
public sealed class OxSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 378100, [1] = 378201, [2] = 378301, [10] = 378401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 10 };
    private sealed record Ready(int Slot, int Generation, MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed record Dash(Ready Cast) : SourceKitEvent
    { public long Previous; public readonly HashSet<ActorLife> Hits = []; public readonly Dictionary<int, (ActorLife Life, SourceMotion? Motion)> Held = []; }
    private sealed class ShieldCast(int generation, SourceDecimal amount) { public readonly int Generation = generation; public readonly SourceDecimal Amount = amount; public int Version; }
    private sealed record Convert(ShieldCast Cast) : SourceKitEvent;
    private sealed record Periodic(int Generation) : SourceKitEvent;
    private sealed record AfterControl(ActorLife Target, int Buff, int Version, int Slot) : SourceKitEvent;
    private Ready? _ready; private Dash? _dash; private int _rCount = 2; private long _rNext; private SourceDecimal _received;
    public override bool CastLocked => _ready is not null || _dash is not null;
    public override bool WalkingLocked => CastLocked;
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 10;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(10,_rCount,_rNext)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==10){_rCount=s.Count;_rNext=s.NextCharge;}}}
public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 10 ? _rCount : -1, Self.Cooldowns[slot], slot == 10 ? _rNext : 0);
    public override void Spawn(long now)
    { _received = 0; Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, new Periodic(Self.Generation))); foreach (int buff in new[] { 378111, 378112, 378113 }) Self.Buff(buff, now); }
    public override SourceDecimal StatBonus(string key, SourceDecimal bonus, long now)
    { if (Self.Buffs.Get(378131, now) is not { } buff) return bonus; return key == "iArmor" ? bonus - D(".05") * buff.Stacks : key == "iEgArmor" ? bonus + D(".1") * buff.Stacks : bonus; }
    private SourceActorState[] Enemies(MapPoint center, double radius, long now) => Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && SourceBattleMap.Distance(center, a.PositionAt(now)) <= radius).ToArray();
    private void Cry(long now)
    {
        if (!Self.Alive) return; var center = Self.PositionAt(now); var power = Self.Stat("iAttack", now); Arena.Emit(new SkillFact(Self.Id, 378501, center, center, Self.Id));
        Self.Buff(378131, now); Self.Buff(378502, now);
        foreach (var target in Enemies(center, 240, now))
        {
            int stacks = target.HasBuff(378503, now) && target.Buffs.LastCaster(378503) == Self.Id ? target.Buffs.Get(378503, now)!.Stacks : 0;
            Self.Damage(target, power * D(".5") * (1 + D(".15") * stacks), now); Self.Buff(378503, now, target); Self.Buff(378505, now, target);
        }
    }
    public override void DamageReceived(SourceActorState source, SourceHit hit, string school, bool reflected, SourceDecimal attackerAttack, long now)
    { if (!Self.Alive) return; _received += hit.HpLoss; var threshold = Self.MaxHp * D(".1"); while (_received >= threshold && Self.Alive) { _received -= threshold; Cry(now); } }
    private void FinishDash(long now)
    {
        var cast = _dash; _dash = null; if (cast is null) return; Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = now; Arena.Emit(new PositionFact(Self.Id, Self.Position));
        foreach (var (id, held) in cast.Held)
        { var target = Arena.Actor(id)!; if (target.Life == held.Life && target.Motion == held.Motion) { target.Position = target.PositionAt(now); target.Motion = null; target.ForcedUntil = now; Arena.Emit(new PositionFact(id, target.Position)); } }
        Self.SyncSpeed(now);
    }
    public override void Interrupt(long now)
    {
        if (_ready is { } cast) { _ready = null; if (cast.Slot == 2) { Self.Cooldowns[2] = now + Self.SkillCooldown(5000, 2); Cooldown(2, now); } Arena.Emit(new InterruptFact(Self.Id, Slots[cast.Slot])); }
        FinishDash(now); Self.SyncSpeed(now);
    }
    public override void Update(long now)
    {
        if (_ready is { } ready && Self.Sealed(ready.Slot, now)) Interrupt(now);
        while (_rNext != 0 && _rNext <= now) { _rCount = Math.Min(2, _rCount + 1); _rNext = _rCount < 2 ? _rNext + Self.SkillCooldown(6000) : 0; Cooldown(10, now); }
    }
    private void Shield(long now)
    {
        var cast = new ShieldCast(Self.Generation, Self.MaxHp * D(".05")); for (int i = 1; i <= 5; i++) Arena.Schedule(now + i * 800, new KitTickEvent(Self.Id, new Convert(cast)));
        Self.AddShield(378202, Self.MaxHp * D(".25"), now); Self.Buff(378203, now); cast.Version = Self.Buffs.Version(378202);
    }
    private void DashTick(Dash cast, long now)
    {
        if (!ReferenceEquals(_dash, cast) || !Self.Alive) return; if (Self.Motion is null) { FinishDash(now); return; }
        var start = Self.PositionAt(cast.Previous); var end = Self.PositionAt(now);
        foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && !cast.Hits.Contains(a.Life)).ToArray())
        {
            if (SourceProjectileRules.ActorContact(start, end, target.ProjectileView(cast.Previous,now)) is null) continue;
            cast.Hits.Add(target.Life);
            if (!target.Kit.CcImmune(false) && !Arena.Controls.CcImmune(target.ControlState(), now))
            {
                target.Kit.Interrupt(now); if (!ReferenceEquals(_dash, cast)) return; if (Self.Motion is null) { FinishDash(now); return; }
                target.SetMotion(target.PositionAt(now), Self.Motion.Value.Destination, 360, now, 1); target.ForcedUntil = target.Motion!.Value.End; cast.Held[target.Id] = (target.Life, target.Motion); Arena.Emit(new PositionFact(target.Id, target.Motion.Value.Destination, 360, 1));
            }
            Self.Damage(target, cast.Cast.Power * D("1.62"), now); Self.Buff(378213, now, target);
            if (!ReferenceEquals(_dash, cast)) return; if (Self.Motion is null) { FinishDash(now); return; }
        }
        if (now >= Self.Motion!.Value.End) { FinishDash(now); return; }
        cast.Previous = now; Arena.Schedule(Math.Min(now + 20, Self.Motion.Value.End), new KitTickEvent(Self.Id, cast));
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Periodic tick:
                if (!Self.Alive || Self.Generation != tick.Generation) return; Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, tick)); Cry(now); break;
            case Convert tick:
                var cast = tick.Cast; if (!Self.Alive || Self.Generation != cast.Generation || Self.Buffs.Version(378202) != cast.Version) return;
                if (!Self.Shields.Any(s => s.Id == "378202" && s.ExpiresMs >= now)) return;
                var amount = Self.ConvertShield(378202, cast.Amount, now); Self.RestoreHp(amount, now);
                if (Self.Shields.Single(s => s.Id == "378202").Remaining == 0) { Self.RemoveBuff(378202, now); Self.RemoveBuff(378203, now); }
                break;
            case Dash dash: DashTick(dash, now); break;
            case AfterControl after:
                var target = Arena.Actor(after.Target.ObjectId)!; if (!target.Alive || target.Life != after.Target || target.Buffs.Version(after.Buff) != after.Version) return;
                foreach (int buff in after.Slot == 2 ? new[] { 378302, 378303 } : new[] { 378411, 378412, 378413 }) Self.Buff(buff, now, target, duration: after.Slot == 2 ? 2500 : 2000); break;
            case Ready ready:
                if (!ReferenceEquals(_ready, ready) || !Self.Alive || Self.Generation != ready.Generation) return;
                if (Self.Sealed(ready.Slot, now)) { Interrupt(now); return; }
                _ready = null; int slot = ready.Slot; var start = Self.PositionAt(now); Self.SyncSpeed(now);
                if (slot == 1)
                {
                    var dest = SourceGeometry.PointAt(start, ready.Destination, Math.Min(1, 408 / Math.Max(1, SourceBattleMap.Distance(start, ready.Destination)))); Self.SetMotion(start, dest, 360, now, 3); Self.ForcedUntil = Self.Motion!.Value.End;
                    _dash = new(ready) { Previous = now }; Shield(now); Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 360, 3)); Self.SyncSpeed(now); Arena.Schedule(Math.Min(now + 20, Self.Motion.Value.End), new KitTickEvent(Self.Id, _dash)); return;
                }
                Arena.Emit(new SkillFact(Self.Id, Slots[slot], start, ready.Destination)); double length = Math.Max(1, SourceBattleMap.Distance(start, ready.Destination)); var direction = new MapPoint((ready.Destination.X - start.X) / length, (ready.Destination.Y - start.Y) / length);
                foreach (var victim in Enemies(start, slot == 2 ? Math.Sqrt(720 * 720 + 132 * 132) : 240, now))
                {
                    var pos = victim.PositionAt(now); double dx = pos.X - start.X, dy = pos.Y - start.Y, along = dx * direction.X + dy * direction.Y, across = Math.Abs(dx * direction.Y - dy * direction.X);
                    if (slot == 2 && !(along >= 0 && along <= 720 && across <= 132)) continue;
                    Self.Damage(victim, ready.Power * (slot == 2 ? D("3.57") : 1), now); int buff = slot == 2 ? 378304 : 378402; Self.Buff(buff, now, victim);
                    if (!victim.HasBuff(buff, now)) continue; var attached = victim.Buffs.Get(buff, now)!;
                    Arena.Schedule(attached.End, new KitTickEvent(Self.Id, new AfterControl(victim.Life, buff, victim.Buffs.Version(buff), slot)));
                    if (slot == 10 && SourceBattleMap.Distance(start, pos) > 0)
                    { var dest = SourceGeometry.PointAt(start, pos, 1 + 72 / SourceBattleMap.Distance(start, pos)); var (body, _) = SourceMeleeRules.PrepareDisplacement(victim, now, interrupt: false); victim.SetMotion(body, dest, 360, now, 1); victim.ForcedUntil = victim.Motion!.Value.End; Arena.Emit(new PositionFact(victim.Id, victim.Motion.Value.Destination, 360, 1)); }
                }
                break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, basic: flight.Basic, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot == 10 && _rCount == 0 || slot != 10 && (!Arena.Map.Inside(dest) || start == dest)) return;
        var power = Self.Stat("iAttack", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, 2 => 25000, _ => 3000 }, slot);
        if (slot == 0) { Arena.Shoot(Self, skill, start, dest, power, "physical", basic: true); Cooldown(0, now); return; }
        if (slot == 10) { _rCount--; if (_rNext == 0) _rNext = now + Self.SkillCooldown(6000); }
        Cry(now); if (!Self.Alive) { Cooldown(slot, now); return; }
        var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); _ready = new(slot, Self.Generation, dest, power); Self.Position = stopped ? body : start; Self.Motion = null;
        Arena.Schedule(now + (slot == 2 ? 1000 : 300), new KitTickEvent(Self.Id, _ready)); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); Self.SyncSpeed(now); Cooldown(slot, now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
