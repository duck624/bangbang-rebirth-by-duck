namespace BangBang.Domain;

/// <summary>Local source Star Lord: replaceable two-tick burns, mobile sweep and bounded jump.</summary>
public sealed class StarLordSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 364100, [1] = 364201, [2] = 364301, [10] = 364401 };
    private static readonly int[] Burns = [364102, 364105, 364106, 364107], SpaceBuffs = [364301, 364302, 364303, 364304, 364305];
    private sealed record Mark(ActorLife Target, int SourceGeneration, int Stacks, int Template, int Version, SourceDecimal Power, long End, long NextStack);
    private sealed record BurnTick(int Target, Mark Mark, bool End = false) : SourceKitEvent;
    private sealed record Jump(int Generation, MapPoint Destination, SourceDecimal Power, bool WasImmune, bool WasHidden);
    private sealed record JumpTick(Jump Cast, bool Land) : SourceKitEvent;
    private sealed record Sweep(int Generation, SourceDecimal Power, long End);
    private sealed record SweepTick(Sweep Cast, int Index) : SourceKitEvent;
    private sealed record Expire(uint Id, bool Destroyed) : SourceKitEvent;
    private readonly Dictionary<int, Mark> _marks = [];
    private Jump? _ready, _jump;
    private Sweep? _sweep;
    public override bool CastLocked => _ready is not null || _jump is not null;
    public override bool BlocksAction(string action) => _ready is not null || _jump is not null || action == "attack" && _sweep is not null;
    public override bool WalkingLocked => _ready is not null || _jump is not null;
    public override bool CcImmune(bool slow) => _jump is not null;
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 2;
    internal bool BotSweep => _sweep is not null;
    internal int BotMarkStacks(SourceActorState target, long now) =>
        _marks.TryGetValue(target.Id, out var mark) &&
        mark.SourceGeneration == Self.Generation &&
        Valid(target, mark, now)
            ? mark.Stacks
            : 0;
    public override void Spawn(long now) => Self.Buff(364101, now);
    public override void TargetDied(SourceActorState target, long now) => _marks.Remove(target.Id);
    private void EndJump(long now)
    {
        var cast = _jump; _jump = null; if (cast is null) return;
        Self.Hidden = cast.WasHidden; Self.Immune = cast.WasImmune; Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = now;
        Self.RemoveBuff(364409, now); Self.SyncSpeed(now);
    }
    private void EndSweep(long now)
    { _sweep = null; foreach (int buff in SpaceBuffs) if (Self.Buffs.GetRaw(buff) is not null) Self.RemoveBuff(buff, now); }
    public override void Interrupt(long now)
    {
        if (_ready is not null) { _ready = null; Arena.Emit(new InterruptFact(Self.Id, 364401)); }
        EndJump(now); if (!Self.Alive) EndSweep(now); Self.SyncSpeed(now);
    }
    private bool Damage(SourceActorState target, SourceDecimal raw, int generation, long now, bool basic = false, bool periodic = false)
    {
        bool wasAlive = target.Alive; bool lost = Self.Damage(target, raw, now, school: "energy", basic: basic, periodic: periodic);
        if (wasAlive && !target.Alive && Self.Alive && Self.Generation == generation && _sweep is not null && now <= _sweep.End)
        { Self.RestoreHp(Self.MaxHp * D(".1"), now); Self.Buff(364307, now); }
        return lost;
    }
    private bool Valid(SourceActorState target, Mark mark, long now) => target.Alive && target.Life == mark.Target && _marks.TryGetValue(target.Id, out var current) && ReferenceEquals(current, mark) && now < mark.End && target.HasBuff(mark.Template, now) && target.Buffs.Version(mark.Template) == mark.Version;
    private void Burn(SourceActorState target, SourceDecimal power, int generation, long now)
    {
        if (Self.BorrowExecution is not null) return;
        if (!target.Alive || target.Kit.RejectBuff(Self, 364102)) return;
        _marks.TryGetValue(target.Id, out var old); bool valid = old is not null && old.SourceGeneration == generation && Valid(target, old, now);
        int stacks = valid ? old!.Stacks : 0; long next = valid ? old!.NextStack : 0;
        if (now >= next) { stacks = Math.Min(4, stacks + 1); next = now + 500; }
        foreach (int buff in Burns) if (target.HasBuff(buff, now) && target.Buffs.LastCaster(buff) == Self.Id) target.RemoveBuff(buff, now);
        int template = Burns[stacks - 1]; Self.Buff(template, now, target); Self.Buff(364103, now, target, stacks: stacks);
        var mark = new Mark(target.Life, generation, stacks, template, target.Buffs.Version(template), power, now + 2000, next); _marks[target.Id] = mark;
        Damage(target, power * D(".1") * stacks, generation, now, periodic: true);
        if (target.Alive) { Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new BurnTick(target.Id, mark))); Arena.Schedule(now + 2000, new KitTickEvent(Self.Id, new BurnTick(target.Id, mark, true))); }
    }
    private void Hit(SourceActorState target, SourceDecimal raw, SourceDecimal power, int generation, long now, bool basic = false)
    { if (Damage(target, raw, generation, now, basic)) Burn(target, power, generation, now); }
    private SourceActorState[] Enemies(MapPoint pos, int radius, long now) => Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= radius).ToArray();
    private void Push(SourceActorState target, MapPoint center, long now)
    {
        var current = target.PositionAt(now); double distance = SourceBattleMap.Distance(current, center);
        if (distance == 0 || target.Kit.CcImmune(false) || Arena.Controls.CcImmune(target.ControlState(), now)) return;
        var start = target.StopPosition(now); double safe = SourceBattleMap.Distance(start, center);
        var dest = safe != 0 ? SourceGeometry.PointAt(center, start, 1 + 144 / safe) : SourceGeometry.PointAt(center, current, 144 / distance);
        double? wall = Arena.Map.WallContact(start, dest, 36); if (wall.HasValue) dest = SourceGeometry.PointAt(start, dest, Math.Max(0, wall.Value - .001));
        if (start != current) { target.Position = start; target.Motion = null; }
        target.Kit.Interrupt(now); if (start != current) Arena.Emit(new PositionFact(target.Id, start));
        target.SetMotion(start, dest, 720, now, 1); target.ForcedUntil = target.Motion!.Value.End; Arena.Emit(new PositionFact(target.Id, target.Motion.Value.Destination, 720, 1));
    }
    private void Object(int template, MapPoint pos, int duration, long now)
    { uint id = Arena.AddObject(Self, template, pos); Arena.Schedule(now + duration, new KitTickEvent(Self.Id, new Expire(id, template is 364404 or 364402))); }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Expire expire: Arena.RemoveObject(expire.Id, expire.Destroyed); break;
            case BurnTick tick:
                var target = Arena.Actor(tick.Target)!;
                if (!tick.End && Valid(target, tick.Mark, now)) { Damage(target, tick.Mark.Power * D(".1") * tick.Mark.Stacks, tick.Mark.SourceGeneration, now, periodic: true); return; }
                if (_marks.TryGetValue(target.Id, out var current) && ReferenceEquals(current, tick.Mark)) _marks.Remove(target.Id); break;
            case SweepTick tick:
                var cast = tick.Cast; if (!ReferenceEquals(_sweep, cast) || !Self.Alive || Self.Generation != cast.Generation) return;
                var center = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, 364501, center, center, Self.Id));
                foreach (var victim in Enemies(center, 288, now)) Hit(victim, cast.Power, cast.Power, cast.Generation, now);
                if (tick.Index == 12) EndSweep(now); else Arena.Schedule(now + 250, new KitTickEvent(Self.Id, new SweepTick(cast, tick.Index + 1))); break;
            case JumpTick tick:
                var jump = tick.Cast;
                if (tick.Land)
                {
                    if (!ReferenceEquals(_jump, jump) || !Self.Alive || Self.Generation != jump.Generation) return;
                    var landed = Self.PositionAt(now); EndJump(now); Object(364408, landed, 500, now);
                    foreach (var victim in Enemies(landed, 144, now)) Hit(victim, jump.Power * D("1.68"), jump.Power, jump.Generation, now); return;
                }
                if (!ReferenceEquals(_ready, jump) || !Self.Alive || Self.Generation != jump.Generation) return;
                _ready = null; _jump = jump; Self.Hidden = Self.Immune = true;
                var start = Self.PositionAt(now); var dest = Self.Stasis ? start : Arena.ClipMotion(start, jump.Destination); double speed = Math.Max(1, SourceBattleMap.Distance(start, dest) * 2);
                Self.SetMotion(start, dest, speed, now, 4); Self.ForcedUntil = Self.Motion!.Value.End; int duration = checked((int)(Self.Motion.Value.End - now));
                Arena.Schedule(now + duration, new KitTickEvent(Self.Id, new JumpTick(jump, true))); Self.Buff(364409, now, duration: duration);
                Object(364404, start, 100, now); Object(364402, dest, 400, now); Arena.Emit(new PositionFact(Self.Id, dest, (int)Math.Round(speed, MidpointRounding.ToEven), 4));
                foreach (var victim in Enemies(start, 144, now)) { Hit(victim, jump.Power * D("1.39"), jump.Power, jump.Generation, now); if (victim.Alive) Push(victim, start, now); }
                break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Hit(target, flight.Raw, flight.Power, flight.SourceLife.Generation, now, flight.Basic);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; bool basic = path.Template == 364100;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        double? wall = Arena.Map.WallContact(start, end);
        var contact = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable).Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous, now), basic ? 36 : 66)))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).FirstOrDefault();
        if (contact.Actor is { } target && (!wall.HasValue || contact.Hit < wall))
        {
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)))
            { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            Arena.EndFlight(flight.Id, true);
            if (basic) { Hit(target, flight.Raw, flight.Power, flight.SourceLife.Generation, now, true); if (Self.Alive && Self.Life == flight.SourceLife) Self.Buff(364109, now); }
            else
            {
                var center = Rounded(SourceGeometry.PointAt(start, end, contact.Hit!.Value)); var targets = Enemies(center, 144, now);
                foreach (var victim in targets) Hit(victim, flight.Raw, flight.Power, flight.SourceLife.Generation, now);
                if (Self.Alive && Self.Life == flight.SourceLife) foreach (int slot in new[] { 1, 2, 10 }) { Self.Cooldowns[slot] = Math.Max(now, Self.Cooldowns[slot] - 1000 * targets.Length); Cooldown(slot, now); }
            }
            return true;
        }
        if (wall.HasValue || now >= path.Finish) Arena.EndFlight(flight.Id, wall.HasValue);
        else { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot != 2 && (!Arena.Map.Inside(dest) || start == dest)) return;
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 6000, 2 => 30000, _ => 8000 }, slot);
        if (slot is 0 or 1) Arena.Shoot(Self, skill, start, dest, power * (slot == 0 ? D("1.5") : D("1.93")), "energy", basic: slot == 0, power: power, speedMultiplier: slot == 0 ? 1.5 : 1);
        else if (slot == 2)
        {
            _sweep = new(Self.Generation, power, now + 3000); foreach (int buff in SpaceBuffs.Append(364308)) Self.Buff(buff, now);
            Arena.Schedule(now + 250, new KitTickEvent(Self.Id, new SweepTick(_sweep, 1)));
        }
        else
        {
            if (SourceBattleMap.Distance(start, dest) > 408) dest = SourceGeometry.PointAt(start, dest, 408 / SourceBattleMap.Distance(start, dest));
            _ready = new(Self.Generation, Rounded(dest), power, Self.Immune, Self.Hidden); Self.Position = start; Self.Motion = null;
            Arena.Schedule(now + 50, new KitTickEvent(Self.Id, new JumpTick(_ready, false))); Self.Buff(364403, now); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); Self.SyncSpeed(now);
        }
        Cooldown(slot, now);
    }
    private static MapPoint Rounded(MapPoint p) => new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven));
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
