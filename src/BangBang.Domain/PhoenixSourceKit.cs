namespace BangBang.Domain;

/// <summary>Local source Phoenix: finite trails, one refreshed burn clock and shield-gated rebirth.</summary>
public sealed class PhoenixSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 334010, [1] = 334021, [2] = 334031, [10] = 334041 };
    private sealed class BurnMark(ActorLife target, long end, int version) { public readonly ActorLife Target = target; public long End = end; public int Version = version; }
    private sealed class Dash(long previous, long end, SourceDecimal power, bool second) { public long Previous = previous; public readonly long End = end; public readonly SourceDecimal Power = power; public readonly bool Second = second; public bool Granted; public HashSet<ActorLife> Hits = []; }
    private sealed record Egg(uint Id, MapPoint Position, SourceDecimal Power);
    private sealed record BurnTick(BurnMark Mark) : SourceKitEvent;
    private sealed record DashTick(Dash Cast) : SourceKitEvent;
    private sealed record CreateTrail(Dash Cast) : SourceKitEvent;
    private sealed record Trail(uint Id, MapPoint Position, SourceDecimal Power, long End) : SourceKitEvent;
    private sealed record EggTick(Egg Cast, int Index) : SourceKitEvent;
    private Dash? _dash; private Egg? _egg; private long _secondUntil;
    internal bool BotEgg => _egg is not null;
    internal bool BotDash => _dash is not null;
    internal long BotSecondUntil => _secondUntil;
    private readonly Dictionary<ActorLife, BurnMark> _burns = []; private readonly Dictionary<ActorLife, long> _trailHits = [];
    public override bool CastLocked => _dash is not null || _egg is not null;
    public override bool WalkingLocked => CastLocked;
    public override bool AcceptsOutsideAim(int slot, long now) => slot is 2 or 10;
    public override SkillStatus Status(int slot, long now) => new(slot == 1 && _secondUntil > now ? 334023 : Slots[slot], slot, -1, slot == 1 && _secondUntil > now ? 0 : Self.Cooldowns[slot], 0);
    public override void Spawn(long now) { Self.Buff(334101, now); Cooldown(1, now, true); }
    private void Burn(SourceActorState target, long now)
    { if(Self.BorrowExecution is not null)return;
        if (!target.Alive || target.Kit.RejectBuff(Self, 334111)) return; _burns.TryGetValue(target.Life, out var mark); bool fresh = mark is null || mark.End < now || target.Buffs.Version(334111) != mark.Version;
        Self.Buff(334111, now, target); Self.Buff(334112, now, target); if (!target.HasBuff(334111, now)) return;
        if (fresh) { mark = new(target.Life, now + 2000, target.Buffs.Version(334111)); _burns[target.Life] = mark; Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new BurnTick(mark))); } else { mark!.End = now + 2000; mark.Version = target.Buffs.Version(334111); }
    }
    private void Hurt(SourceActorState target, SourceDecimal raw, long now, bool periodic = false) { Self.Damage(target, raw, now, school: "energy", periodic: periodic); if (target.Alive) Burn(target, now); }
    private void EndDash(long now) { if (_dash is null) return; _dash = null; Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = now; Arena.Emit(new PositionFact(Self.Id, Self.Position)); foreach (int buff in new[] { 334210, 334211, 334212, 334252, 334261 }) Self.RemoveBuff(buff, now); Self.SyncSpeed(now); }
    private void EndEgg(long now, bool success = false)
    {
        var cast = _egg; _egg = null; if (cast is null) return; Arena.RemoveObject(cast.Id); foreach (int buff in new[] { 334301, 334303, 334304, 334305, 334307 }) Self.RemoveBuff(buff, now);
        if (success && Self.Alive) { Self.RestoreHp(Self.MaxHp * 5, now); Self.Buff(334333, now); Self.Cooldowns[1] = Self.Cooldowns[10] = now; Cooldown(1, now); Cooldown(10, now); foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(cast.Position, a.PositionAt(now)) <= 288).ToArray()) Self.Buff(334332, now, target); } else Self.Buff(334321, now); Self.SyncSpeed(now);
    }
    public override void ShieldBroken(int template, long now) { if (template == 334304) EndEgg(now); }
    public override void Interrupt(long now) { EndDash(now); if (!Self.Alive) { EndEgg(now); _secondUntil = 0; } }
    public override void Update(long now) { if (_secondUntil != 0 && now >= _secondUntil) { _secondUntil = 0; Self.RemoveBuff(334232, now); Cooldown(1, now, true); Cooldown(1, now); } foreach (var key in _trailHits.Where(p => p.Value <= now).Select(p => p.Key).ToArray()) _trailHits.Remove(key); }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case BurnTick b:
                var victim = Arena.Actor(b.Mark.Target.ObjectId); if (victim?.Alive != true || victim.Life != b.Mark.Target || victim.Buffs.Version(334111) != b.Mark.Version) return; Self.Damage(victim, victim.MaxHp * D(".03"), now, school: "energy", periodic: true); if (now + 1000 <= b.Mark.End) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, b)); break;
            case DashTick tick:
                var cast = tick.Cast; if (!ReferenceEquals(_dash, cast) || !Self.Alive) return; if (Self.Motion is null) { EndDash(now); return; }
                var start = Self.PositionAt(cast.Previous); var end = Self.PositionAt(now);
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && !cast.Hits.Contains(a.Life)).ToArray()) if (SourceProjectileRules.ActorContact(start, end, target.ProjectileView(cast.Previous,now), 60) is not null) { cast.Hits.Add(target.Life); Hurt(target, cast.Power * D("1.38"), now); if (!cast.Second && !cast.Granted) { cast.Granted = true; _secondUntil = now + 3000; Self.Buff(334232, now); Cooldown(1, now, true); Cooldown(1, now); } }
                if (now >= cast.End) EndDash(now); else { cast.Previous = now; Arena.Schedule(Math.Min(now + 20, cast.End), new KitTickEvent(Self.Id, tick)); }
                break;
            case CreateTrail trail:
                if (!ReferenceEquals(_dash, trail.Cast) || !Self.Alive) return; var pos = Self.PositionAt(now); uint id = Arena.AddObject(Self, 334241, pos); Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Trail(id, pos, trail.Cast.Power, now + 3000))); Arena.Emit(new SkillFact(Self.Id, 334022, pos, pos, Self.Id)); break;
            case Trail trail:
                foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(trail.Position, a.PositionAt(now)) <= 72).ToArray()) { if (_trailHits.GetValueOrDefault(target.Life) > now) continue; _trailHits[target.Life] = now + 1000; Self.Buff(334251, now, target); Hurt(target, trail.Power * D(".91"), now, true); }
                if (now < trail.End) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, trail)); else Arena.RemoveObject(trail.Id); break;
            case EggTick tick:
                if (!ReferenceEquals(_egg, tick.Cast) || !Self.Alive) return; foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(tick.Cast.Position, a.PositionAt(now)) <= 288).ToArray()) { Hurt(target, tick.Cast.Power * D(".88"), now, true); Self.Buff(334312, now, target); Self.Buff(334313, now, target); }
                if (tick.Index == 5) EndEgg(now, Self.Shields.Any(s => s.Id == "334304" && s.Remaining > 0)); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: "energy", basic: true, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || !Self.Alive || Self.Sealed(slot, now) || _egg is not null || slot != 2 && Self.Blocked("attack", now)) return; bool second = slot == 1 && _secondUntil > now; if (!second && Self.Cooldowns[slot] > now || slot is 0 or 1 && (!Arena.Map.Inside(dest) || dest == start)) return;
        var power = Self.Stat("iEgAtk", now); if (!second) Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 6000, 2 => 25000, _ => 8000 }, slot);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true);
        else if (slot == 1) { if (second) { _secondUntil = 0; Self.RemoveBuff(334232, now); Cooldown(1, now, true); } dest = SourceGeometry.PointAt(start, dest, 432 / SourceBattleMap.Distance(start, dest)); var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); Self.SetMotion(stopped ? body : start, dest, 600, now, 3); Self.ForcedUntil = Self.Motion!.Value.End; _dash = new(now, Self.ForcedUntil, power, second); for (int offset = 144; offset <= Self.ForcedUntil - now; offset += 144) Arena.Schedule(now + offset, new KitTickEvent(Self.Id, new CreateTrail(_dash))); Arena.Schedule(Math.Min(now + 20, Self.ForcedUntil), new KitTickEvent(Self.Id, new DashTick(_dash))); foreach (int buff in new[] { 334210, second ? 334261 : 334211, 334212, 334252 }) Self.Buff(buff, now, duration: (int)(Self.ForcedUntil - now)); Arena.Emit(new SkillFact(Self.Id, second ? 334023 : skill, start, Self.Motion.Value.Destination)); Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 600, 3)); }
        else if (slot == 10) { Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id)); foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(start, a.PositionAt(now)) <= 192).ToArray()) { Hurt(target, power * D("2.14"), now); Self.Buff(334411, now, target); Self.Buff(334412, now, target); } }
        else { EndDash(now); Self.Buff(334301, now); Self.CommitFormHealth(SourceDecimal.Max(1, Self.Hp - Self.MaxHp * D(".5")), now); uint id = Arena.AddObject(Self, 334306, start); _egg = new(id, start, power); for (int i = 1; i <= 5; i++) Arena.Schedule(now + i * 500, new KitTickEvent(Self.Id, new EggTick(_egg, i))); foreach (int buff in new[] { 334303, 334305, 334307 }) Self.Buff(buff, now); Self.AddShield(334304, Self.MaxHp * D(".5"), now, duration: 2500); Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id)); }
        Cooldown(slot, now); Self.SyncSpeed(now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
