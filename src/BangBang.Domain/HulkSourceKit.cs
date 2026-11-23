namespace BangBang.Domain;

/// <summary>Local source Hulk: finite rage heals, actual basic-HP-loss reactions and a bounded leap.</summary>
public sealed class HulkSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override bool BorrowChainPending=>_ready is not null;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 308100, [1] = 308501, [2] = 308601, [10] = 308401 };
    private sealed record Leap(MapPoint Destination, SourceDecimal Power, int Generation, uint Warning);
    private sealed record Jump(Leap Cast, bool Land) : SourceKitEvent;
    private sealed record Regen(int Generation) : SourceKitEvent;
    private sealed record RageHeal(int Generation, int Version) : SourceKitEvent;
    private sealed record Expire(uint Id) : SourceKitEvent;
    private Leap? _ready, _jump;
    public override bool CastLocked => _ready is not null || _jump is not null;
    public override bool WalkingLocked => CastLocked;
    public override bool AcceptsOutsideAim(int slot, long now) => slot is 2 or 10;
    public override SourceDecimal HealingBonus(long now) => Self.HasBuff(308102, now) ? D(".5") * (1 - Self.Hp / Self.MaxHp) : 0;
    public override void Spawn(long now) { Self.Buff(308101, now); Self.Buff(308102, now); Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, new Regen(Self.Generation))); }
    public override void Interrupt(long now)
    { var cast = _ready ?? _jump; if (cast is null) return; _ready = _jump = null; Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = now; Arena.Emit(new InterruptFact(Self.Id, 308501)); Arena.RemoveObject(cast.Warning); Self.RemoveBuff(308502, now); Arena.Emit(new PositionFact(Self.Id, Self.Position)); Self.SyncSpeed(now); }
    public override void Update(long now) { if (_ready is not null && Self.Sealed(1, now)) Interrupt(now); }
    public override void BasicDamageReceived(SourceActorState source, SourceHit hit, long now)
    { if (!Self.Alive || !Self.HasBuff(308601, now)) return; Self.RestoreHp((Self.MaxHp - Self.Hp) * D(".03"), now); foreach (int slot in new[] { 1, 10 }) { Self.Cooldowns[slot] = now + ((SourceDecimal)Math.Max(0, Self.Cooldowns[slot] - now) * D(".9")).RoundEvenInt64(); Cooldown(slot, now); } Self.Buff(308631, now); Self.Buff(308641, now); }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Regen r: if (Self.Alive && Self.Generation == r.Generation) { Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, r)); Self.RestoreHp(Self.MaxHp * D(".06"), now); } break;
            case RageHeal r: if (Self.Alive && Self.Generation == r.Generation && Self.Buffs.Version(308601) == r.Version) Self.RestoreHp(Self.MaxHp * D(".03"), now); break;
            case Expire e: Arena.RemoveObject(e.Id); break;
            case Jump { Land: false } j:
                if (!ReferenceEquals(_ready, j.Cast) || !Self.Alive) return; _ready = null; _jump = j.Cast; var start = Self.PositionAt(now); var dest = Self.MoveDestination(start, j.Cast.Destination); int speed = Math.Max(1, (int)Math.Round(SourceBattleMap.Distance(start, dest) * 2, MidpointRounding.ToEven)); Self.SetMotion(start, dest, speed, now, 4); Self.ForcedUntil = Self.Motion!.Value.End; Arena.Schedule(Self.ForcedUntil, new KitTickEvent(Self.Id, new Jump(j.Cast, true))); Arena.Emit(new SkillFact(Self.Id, 308501, start, Self.Motion.Value.Destination)); Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, speed, 4)); Self.Buff(308502, now, duration: (int)(Self.ForcedUntil - now)); break;
            case Jump j:
                if (!ReferenceEquals(_jump, j.Cast) || !Self.Alive) return; var pos = Self.PositionAt(now); _jump = null; Self.Position = pos; Self.Motion = null; Self.ForcedUntil = now; Arena.RemoveObject(j.Cast.Warning); uint id = Arena.AddObject(Self, 308522, pos); Arena.Schedule(now + 416, new KitTickEvent(Self.Id, new Expire(id)));
                foreach (var enemy in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 168).ToArray()) { Self.Damage(enemy, j.Cast.Power * D("1.55"), now); Self.Buff(308512, now, enemy); }
                Self.RemoveBuff(308502, now); Self.SyncSpeed(now); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, basic: true, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot is 0 or 1 && (!Arena.Map.Inside(dest) || dest == start)) return;
        var power = Self.Stat("iAttack", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 10000, 2 => 25000, _ => 6000 }, slot);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "physical", basic: true);
        else if (slot == 1) { dest = Self.MoveDestination(start, SourceGeometry.PointAt(start, dest, Math.Min(1, 408 / SourceBattleMap.Distance(start, dest)))); uint id = Arena.AddObject(Self, 308521, dest); var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); Self.Position = stopped ? body : start; Self.Motion = null; _ready = new(dest, power, Self.Generation, id); Arena.Schedule(now + 100, new KitTickEvent(Self.Id, new Jump(_ready, false))); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); Self.SyncSpeed(now); }
        else { Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id)); if (slot == 2) { int version = Self.Buffs.Version(308601) + 1; for (int i = 1; i <= 8; i++) Arena.Schedule(now + i * 1000, new KitTickEvent(Self.Id, new RageHeal(Self.Generation, version))); foreach (int buff in new[] { 308601, 308602, 308603, 308604 }) Self.Buff(buff, now); } else foreach (var enemy in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(start, a.PositionAt(now)) <= 192).ToArray()) { Self.Damage(enemy, power * D("1.63"), now); Self.Buff(308402, now, enemy); Self.Buff(308403, now, enemy); } }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
