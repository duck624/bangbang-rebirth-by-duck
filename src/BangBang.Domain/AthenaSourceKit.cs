namespace BangBang.Domain;

/// <summary>Local source Athena: allied shield absorption refunds, a three-second floor and charged visible-target marks.</summary>
public sealed class AthenaSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override void Resource(int delta, long now) => Resource(delta);
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 359100, [1] = 359201, [2] = 359301, [10] = 359401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 10 };
    private sealed record Prepared(ActorLife Target, SourceDecimal Power, SourceDecimal MaxHp, int Generation) : SourceKitEvent;
    private sealed record Regen(int Generation) : SourceKitEvent;
    private sealed record Hot(int Generation, int Version, SourceDecimal Amount) : SourceKitEvent;
    private sealed record Blessing(ActorLife Target, int Version, SourceDecimal Amount) : SourceKitEvent;
    private sealed record Mark(ActorLife Target, int Version, SourceDecimal Power) : SourceKitEvent;
    private sealed record Expire(uint Id) : SourceKitEvent;
    private Prepared? _ready; private int _rCount = 3; private long _rNext;
    public override bool CastLocked => _ready is not null;
    public override bool WalkingLocked => CastLocked;
    public override bool AcceptsOutsideAim(int slot, long now) => slot != 0;
    internal bool BotReady => _ready is not null;
    internal int BotRCount => _rCount;

    public override IReadOnlyList<SourceStockState> StockState() => [new(10, _rCount, _rNext)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks) { foreach (var s in stocks) { if (s.Slot == 10) { _rCount = s.Count; _rNext = s.NextCharge; } } }
    public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 10 ? _rCount : -1, Self.Cooldowns[slot], slot == 10 ? _rNext : 0);
    public void Resource(int delta) { if (Self.Stasis) return; int old = Self.Mp; Self.Mp = Math.Clamp(Self.Mp + delta, 0, (int)Self.BaseStat("iMp").TruncateInt64()); if (old != Self.Mp) Arena.Emit(new MpFact(Self.Id, Self.Mp)); }
    public override void Spawn(long now) { Self.Mp = (int)Self.BaseStat("iMp").TruncateInt64(); Self.Buff(359101, now); Arena.Emit(new MpFact(Self.Id, Self.Mp)); Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, new Regen(Self.Generation))); }
    public override void Interrupt(long now) { if (_ready is null) return; _ready = null; Arena.Emit(new InterruptFact(Self.Id, 359201)); Self.SyncSpeed(now); }
    public override void Update(long now) { if (_ready is not null && Self.Sealed(1, now)) Interrupt(now); while (_rNext != 0 && _rNext <= now) { _rCount = Math.Min(3, _rCount + 1); _rNext = _rCount < 3 ? _rNext + Self.SkillCooldown(6000) : 0; Cooldown(10, now); } }
    private void Passive(SourceDecimal power, long now)
    {
        if (Self.BorrowExecution is not null) return;
        var ally = Arena.Actors.Where(a => a.Alive && a.Camp == Self.Camp && (a.Id >> 26) == 0 && SourceBattleMap.Distance(Self.PositionAt(now), a.PositionAt(now)) <= 300).OrderBy(a => a.Hp / a.MaxHp).ThenBy(a => a.Id).FirstOrDefault();
        if (ally is not null) { Arena.Emit(new SkillFact(Self.Id, 359111, Self.PositionAt(now), ally.PositionAt(now), ally.Id)); Self.Buff(359112, now, ally); ally.RestoreHp(power * D("1.5"), now); }
        Self.Buff(359113, now); for (int i = 1; i <= 5; i++) Arena.Schedule(now + i * 400, new KitTickEvent(Self.Id, new Hot(Self.Generation, Self.Buffs.Version(359113), power * D(".3"))));
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Regen r: if (Self.Alive && Self.Generation == r.Generation) { Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, r)); Resource(10); } break;
            case Hot h: if (Self.Alive && Self.Generation == h.Generation && Self.Buffs.Version(359113) == h.Version) Self.RestoreHp(h.Amount, now); break;
            case Expire e: Arena.RemoveObject(e.Id); break;
            case Blessing b: var blessed = Arena.Actor(b.Target.ObjectId); if (blessed?.Alive == true && blessed.Life == b.Target && blessed.Buffs.Version(359302) == b.Version) blessed.RestoreHp(b.Amount, now); break;
            case Prepared cast:
                if (!ReferenceEquals(_ready, cast)) return;
                if (!Self.Alive || Self.Sealed(1, now) || Arena.Controls.Blocked(Self.ControlState(), "attack", now)) { Interrupt(now); return; }
                _ready = null; Self.SyncSpeed(now); var target = Arena.Actor(cast.Target.ObjectId); if (target?.Alive != true || target.Life != cast.Target) return;
                Arena.Emit(new SkillFact(Self.Id, 359201, Self.PositionAt(now), target.PositionAt(now), target.Id)); target.Cleanse(now); int previous = target.Buffs.Version(359201);
                target.AddShield(359201, cast.MaxHp * D(".3"), now, caster: Self); if (target.HasBuff(359201, now) && target.Buffs.Version(359201) > previous) target.AthenaShield = new(Self.Life, cast.MaxHp * D(".03")); Passive(cast.Power, now); break;
            case Mark mark:
                var victim = Arena.Actor(mark.Target.ObjectId); if (victim?.Alive != true || victim.Life != mark.Target || victim.Buffs.Version(359401) != mark.Version) return;
                var pos = victim.PositionAt(now); uint id = Arena.AddObject(Self, 359701, pos); Arena.Schedule(now + 500, new KitTickEvent(Self.Id, new Expire(id)));
                foreach (var enemy in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 96).ToArray()) { var missing = enemy.MaxHp - enemy.Hp; Self.Damage(enemy, mark.Power * D("1.76"), now, school: "energy"); Self.Damage(enemy, missing * D(".15"), now, school: "true"); }
                break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: "energy", basic: true, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.ContainsKey(slot) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (slot == 0) { if (dest == start || !Arena.Map.Inside(dest)) return; Self.Cooldowns[0] = now + Self.FireInterval(now); Arena.Shoot(Self, 359100, start, dest, Self.Stat("iEgAtk", now), "energy", basic: true); Cooldown(0, now); return; }
        var target = Arena.Actor(targetId);
        if (slot is 1 or 2) { if (target?.Alive != true || target.Camp != Self.Camp || SourceBattleMap.Distance(start, target.PositionAt(now)) > 480) return; }
        else { if (_rCount == 0 || Self.Mp < 50) return; target = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && SourceBattleMap.Distance(start, a.PositionAt(now)) <= 600 && Arena.TeamVisible(Self, a, now)).OrderBy(a => (a.Id >> 26) != 0).ThenBy(a => SourceBattleMap.Distance(start, a.PositionAt(now))).ThenBy(a => a.Id).FirstOrDefault(); if (target is null) return; }
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot == 1 ? 8000 : slot == 2 ? 25000 : 2000, slot);
        if (slot == 1) { Self.Position = start; Self.Motion = null; _ready = new(target!.Life, power, Self.MaxHp, Self.Generation); Arena.Schedule(now + 50, new KitTickEvent(Self.Id, _ready)); Arena.Emit(new SkillFact(Self.Id, 359201, start, target.PositionAt(now), target.Id, 1)); Self.SyncSpeed(now); }
        else { Arena.Emit(new SkillFact(Self.Id, Slots[slot], start, target!.PositionAt(now), target.Id)); if (slot == 2) { Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, new Blessing(target.Life, target.Buffs.Version(359302) + 1, Self.MaxHp * D(".3")))); Self.Buff(359301, now, target, duration: 3000); Self.Buff(359302, now, target); } else { _rCount--; if (_rNext == 0) _rNext = now + Self.SkillCooldown(6000); Resource(-50); Self.Buff(359401, now, target); if (target.HasBuff(359401, now)) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Mark(target.Life, target.Buffs.Version(359401), power))); } Passive(power, now); }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
