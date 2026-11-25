namespace BangBang.Domain;

/// <summary>Local source Fire God: one refreshed burn clock, finite lava trails and three melee stages.</summary>
public sealed class FireGodSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override bool BorrowChainPending=>_ready is not null;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 380100, [1] = 380201, [2] = 380301, [10] = 380401 };
    private sealed class Mark(ActorLife target) { public ActorLife Target = target; public int Template, Version, Stacks, Generation; public long End, Next; public SourceDecimal Power; }
    private sealed record CastState(int Generation, MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed record Takeoff(CastState Cast) : SourceKitEvent;
    private sealed record Land(CastState Cast) : SourceKitEvent;
    private sealed record DelayedSpace(CastState Cast) : SourceKitEvent;
    private sealed record Dot(int Target, Mark Mark) : SourceKitEvent;
    private sealed record AfterBuff(ActorLife Target, int Buff, int Version) : SourceKitEvent;
    private sealed record Blast(MapPoint Position, Mark Mark, uint Id) : SourceKitEvent;
    private sealed record Expire(uint Id) : SourceKitEvent;
    private sealed class Trail(int generation, SourceDecimal power, long end, MapPoint position) { public readonly int Generation = generation; public readonly SourceDecimal Power = power; public readonly long End = end; public MapPoint Previous = position; }
    private sealed record TrailTick(Trail Cast) : SourceKitEvent;
    private sealed record Lava(MapPoint Position, SourceDecimal Power, int Generation, uint Id, long End) : SourceKitEvent;
    private readonly Dictionary<int, Mark> _marks = []; private CastState? _ready, _jump; private Trail? _trail;
    public override bool CastLocked => _ready is not null || _jump is not null;
    public override bool WalkingLocked => CastLocked;
    public override bool AcceptsOutsideAim(int slot, long now) => slot is 2 or 10;
    private int? Melee(long now) => Enumerable.Range(0, 3).Cast<int?>().FirstOrDefault(i => Self.HasBuff(380402 + i!.Value, now));
    internal int? BotMeleeStage(long now) => Melee(now);
    public override SkillStatus Status(int slot, long now) => new(slot == 0 && Melee(now) is { } stage ? 380141 + stage : Slots[slot], slot, -1, Self.Cooldowns[slot], 0);
    private void BasicSlot(long now) { Cooldown(0, now, true); Cooldown(0, now); }
    public override void Spawn(long now) { Self.Buff(380101, now); Self.Buff(380102, now); BasicSlot(now); }
    public override void BuffRemovedState(int template, bool existed, long now) { if (existed && template is 380402 or 380403 or 380404) BasicSlot(now); }
    public override SourceDecimal StatBonus(string key, SourceDecimal bonus, long now) => key == "iEgAtk" && Self.HasBuff(380146, now) ? bonus - D(".1") : bonus;
    public override int BurningCount(long now) => Self.Alive ? _marks.Count(p => p.Value.Generation == Self.Generation && Valid(Arena.Actor(p.Key)!, p.Value, now)) : 0;
    private SourceActorState[] Enemies(MapPoint pos, double radius, long now) => Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= radius).ToArray();
    private bool Valid(SourceActorState target, Mark mark, long now, bool final = false) => _marks.TryGetValue(target.Id, out var live) && ReferenceEquals(live, mark) && target.Alive && target.Life == mark.Target && target.Buffs.Version(mark.Template) == mark.Version && (final ? now <= mark.End : now < mark.End && target.HasBuff(mark.Template, now));
    private void Burn(SourceActorState target, SourceDecimal power, int generation, long now)
    { if(Self.BorrowExecution is not null)return;
        if (!target.Alive || target.Stasis || target.Kit.RejectBuff(Self, 380121)) return;
        _marks.TryGetValue(target.Id, out var old); bool valid = old is not null && old.Generation == generation && Valid(target, old, now);
        int stacks = valid ? old!.Stacks : 0; long next = valid ? old!.Next : 0; if (now >= next) { stacks = Math.Min(5, stacks + 1); next = now + 100; }
        foreach (int buff in Enumerable.Range(380121, 5)) if (target.HasBuff(buff, now)) target.RemoveBuff(buff, now);
        int template = 380120 + stacks, previous = target.Buffs.Version(template); Self.Buff(template, now, target);
        if (target.Buffs.Version(template) == previous || !target.HasBuff(template, now) || target.Buffs.LastCaster(template) != Self.Id) return;
        var mark = valid ? old! : new Mark(target.Life); mark.Template = template; mark.Version = target.Buffs.Version(template); mark.Stacks = stacks; mark.Next = next; mark.End = now + 3000; mark.Power = power; mark.Generation = generation; _marks[target.Id] = mark;
        if (!valid) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Dot(target.Id, mark)));
        if (stacks == 5 && !target.HasBuff(380126, now) && !target.HasBuff(380127, now)) { Self.Buff(380126, now, target); if (target.Buffs.Get(380126, now) is { } buff) Arena.Schedule(buff.End, new KitTickEvent(Self.Id, new AfterBuff(target.Life, 380126, target.Buffs.Version(380126)))); }
        if (Self.Alive && Self.Generation == generation) { Self.Buff(380146, now); Self.Buff(380147, now); }
    }
    private void HitBurn(SourceActorState target, SourceDecimal raw, CastState cast, long now) { if (Self.Damage(target, raw, now, school: "energy")) Burn(target, cast.Power, cast.Generation, now); }
    public override void TargetDied(SourceActorState target, long now)
    {
        if (!_marks.Remove(target.Id, out var mark) || target.Life != mark.Target || now > mark.End || target.Buffs.Version(mark.Template) != mark.Version) return;
        var pos = target.PositionAt(now); uint id = Arena.AddObject(Self, 380160 + mark.Stacks, pos); Arena.Schedule(now + 300, new KitTickEvent(Self.Id, new Blast(pos, mark, id)));
    }
    public override void Interrupt(long now)
    {
        if (_ready is not null) { _ready = null; Arena.Emit(new InterruptFact(Self.Id, 380201)); }
        if (_jump is not null) { _jump = null; Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = now; Arena.Emit(new PositionFact(Self.Id, Self.Position, 0, 5)); }
        if (!Self.Alive) _trail = null; Self.SyncSpeed(now);
    }
    public override void Update(long now) { if (_ready is not null && Self.Sealed(1, now)) Interrupt(now); }
    private void Object(int template, MapPoint pos, int lifetime, long now) { uint id = Arena.AddObject(Self, template, pos); Arena.Schedule(now + lifetime, new KitTickEvent(Self.Id, new Expire(id))); }
    private void Radial(MapPoint pos, SourceDecimal maximum, CastState cast, long now, bool space = false)
    {
        foreach (var target in Enemies(pos, 192, now))
        {
            var distance = D(SourceBattleMap.Distance(pos, target.PositionAt(now)).ToString("R", System.Globalization.CultureInfo.InvariantCulture)); HitBurn(target, cast.Power * maximum * (1 - distance / 384), cast, now);
            if (space) { if (distance <= 96) Self.Buff(380312, now, target); }
            else { Self.Buff(380212, now, target); if (target.Buffs.Get(380212, now) is { } buff) Arena.Schedule(buff.End, new KitTickEvent(Self.Id, new AfterBuff(target.Life, 380212, target.Buffs.Version(380212)))); }
        }
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Expire e: Arena.RemoveObject(e.Id); break;
            case Dot tick:
                var target = Arena.Actor(tick.Target)!; var mark = tick.Mark;
                if (!Valid(target, mark, now, true)) { if (_marks.GetValueOrDefault(target.Id) == mark) _marks.Remove(target.Id); return; }
                Self.Damage(target, mark.Power * D(".25") * mark.Stacks, now, school: "true", periodic: true);
                if (Self.Alive && Self.Generation == mark.Generation && now < mark.End) { Self.Buff(380146, now); Self.Buff(380147, now); }
                if (_marks.GetValueOrDefault(target.Id) == mark) { if (now < mark.End) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, tick)); else _marks.Remove(target.Id); }
                break;
            case AfterBuff after:
                var victim = Arena.Actor(after.Target.ObjectId)!; if (victim.Alive && victim.Life == after.Target && victim.Buffs.Version(after.Buff) == after.Version) Self.Buff(after.Buff == 380126 ? 380127 : 380213, now, victim, duration: after.Buff == 380212 ? 1500 : null); break;
            case Blast blast:
                Arena.RemoveObject(blast.Id); foreach (var victim2 in Enemies(blast.Position, 168, now)) Self.Damage(victim2, blast.Mark.Power * (1 + D(".25") * (blast.Mark.Stacks - 1)), now, school: "true"); break;
            case TrailTick tick:
                var trail = tick.Cast; if (!ReferenceEquals(_trail, trail) || !Self.Alive || Self.Generation != trail.Generation || now > trail.End) return;
                var pos = Self.PositionAt(now); if (pos != trail.Previous) { uint id = Arena.AddObject(Self, 380144, pos); Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Lava(pos, trail.Power, trail.Generation, id, now + 6000))); trail.Previous = pos; }
                Arena.Schedule(now + 300, new KitTickEvent(Self.Id, tick)); break;
            case Lava lava:
                foreach (var victim3 in Enemies(lava.Position, 72, now)) Burn(victim3, lava.Power, lava.Generation, now);
                if (now < lava.End) Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, lava)); else Arena.RemoveObject(lava.Id); break;
            case Takeoff takeoff:
                var cast = takeoff.Cast; if (!ReferenceEquals(_ready, cast) || !Self.Alive || Self.Generation != cast.Generation) return; if (Self.Sealed(1, now)) { Interrupt(now); return; }
                _ready = null; _jump = cast; var start = Self.PositionAt(now); var dest = Self.MoveDestination(start, cast.Destination); double speed = Math.Max(1, SourceBattleMap.Distance(start, dest) * 2);
                Self.SetMotion(start, dest, speed, now, 4); Self.ForcedUntil = Self.Motion!.Value.End; Arena.Schedule(now + 550, new KitTickEvent(Self.Id, new Land(cast))); Object(380202, dest, 200, now); Self.Buff(380203, now); Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, (int)Math.Round(speed, MidpointRounding.ToEven), 4)); break;
            case Land land:
                if (!ReferenceEquals(_jump, land.Cast) || !Self.Alive || Self.Generation != land.Cast.Generation) return;
                var landed = Self.PositionAt(now); _jump = null; Self.Position = landed; Self.Motion = null; Self.ForcedUntil = now; Arena.Emit(new SkillFact(Self.Id, 380211, landed, landed, Self.Id)); Radial(landed, D("2.29"), land.Cast, now); Self.Buff(380214, now, duration: 2000); Self.Buff(380215, now, duration: 2000); Self.SyncSpeed(now); break;
            case DelayedSpace space:
                if (Self.Alive && Self.Generation == space.Cast.Generation) { var center = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, 380311, center, center, Self.Id)); Radial(center, D("7.25"), space.Cast, now, true); }
                break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: "energy", basic: flight.Basic, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot is 0 or 1 && (!Arena.Map.Inside(dest) || start == dest)) return;
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, 2 => 20000, _ => 8000 }, slot);
        if (slot != 0) { _trail = new(Self.Generation, power, now + 2000, Self.PositionAt(now)); Arena.Schedule(now + 300, new KitTickEvent(Self.Id, new TrailTick(_trail))); Self.Buff(380111, now); }
        if (slot == 0)
        {
            if (Melee(now) is not { } stage) Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true);
            else
            {
                Arena.Emit(new SkillFact(Self.Id, 380141 + stage, start, dest)); bool hit = false;
                foreach (var target in Enemies(start, stage == 2 ? 216 : 192, now)) { var p = target.PositionAt(now); if (stage < 2 && (p.X - start.X) * (dest.X - start.X) + (p.Y - start.Y) * (dest.Y - start.Y) < 0) continue; hit |= Self.Damage(target, power * D("1.5"), now, school: "energy", basic: true, lifesteal: D(".75")); }
                Self.RemoveBuff(380402 + stage, now); if (stage < 2) Self.Buff(380403 + stage, now); else Self.RemoveBuff(380411, now);
                if (hit) { Self.Cooldowns[1] = now + ((SourceDecimal)Math.Max(0, Self.Cooldowns[1] - now) * D(".9")).RoundEvenInt64(); Cooldown(1, now); }
                BasicSlot(now);
            }
        }
        else if (slot == 1)
        { dest = SourceGeometry.PointAt(start, dest, Math.Min(1, 480 / SourceBattleMap.Distance(start, dest))); var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); Self.Position = stopped ? body : start; Self.Motion = null; _ready = new(Self.Generation, dest, power); Object(380221, start, 300, now); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); Arena.Schedule(now + 300, new KitTickEvent(Self.Id, new Takeoff(_ready))); Self.SyncSpeed(now); }
        else if (slot == 2) { Self.Buff(380301, now); Self.Buff(380302, now); Arena.Schedule(now + 2000, new KitTickEvent(Self.Id, new DelayedSpace(new(Self.Generation, dest, power)))); }
        else { foreach (int buff in new[] { 380402, 380403, 380404 }) Self.RemoveBuff(buff, now); Self.Buff(380401, now); Self.Buff(380402, now); Self.Buff(380411, now); Self.AddShield(380413, power * D("1.5"), now); BasicSlot(now); }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
