namespace BangBang.Domain;

/// <summary>panda_actions.py: source pull/stun order, mobile aura, AP-based reflection and swept roll.</summary>
public sealed class PandaSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override bool BorrowChainPending => _ready is not null;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 301100, [1] = 301201, [2] = 301301, [10] = 301401 };
    private sealed record SkillCast(int Slot, SourceDecimal Power, int Generation, MapPoint Destination, ActorLife? Target = null);
    private sealed record Prepared(SkillCast Cast) : SourceKitEvent;
    private sealed record AuraTick(SkillCast Cast, bool End = false) : SourceKitEvent;
    private sealed record Roll(MapPoint start, MapPoint dest, long now, long duration, SourceDecimal power) : SourceKitEvent
    {
        public MapPoint Start { get; } = start;
        public MapPoint Destination { get; } = dest;
        public long Begin { get; } = now;
        public long Previous { get; set; } = now;
        public long Duration { get; } = duration;
        public SourceDecimal Power { get; } = power;
        public HashSet<int> Hits { get; } = [];
    }
    private SkillCast? _ready, _aura;
    private long _auraEnd;
    private Roll? _roll;
    public override bool CastLocked => _ready is not null;
    internal bool BotReady => _ready is not null;
    internal bool BotAura => _aura is not null;
    internal bool BotRoll => _roll is not null;
    public override void Interrupt(long now)
    {
        if (_ready is { } ready && (ready.Slot != 1 || !Self.Alive))
        {
            _ready = null; Arena.Emit(new InterruptFact(Self.Id, Slots[ready.Slot]));
            if (ready.Slot == 2) { Self.Cooldowns[2] = now + Self.SkillCooldown(20000, 2); Cooldown(2, now); }
        }
        if (_roll is not null) { _roll = null; Self.ForcedUntil = now; Self.RemoveBuff(301403, now); }
        if (!Self.Alive && _aura is not null)
        { _aura = null; Self.Cooldowns[2] = now + Self.SkillCooldown(20000, 2); Cooldown(2, now); }
    }
    public override void Died(long now) { _ready = _aura = null; _roll = null; }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    {
        Self.Damage(target, flight.Raw, now, school: flight.School, basic: flight.Basic, reflected: flight.Reflected,
            sourceLife: flight.SourceLife, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack,
            lifesteal: Self.Generation == flight.SourceLife.Generation ? flight.Lifesteal : 0);
        if (flight.Path.Template == 301100 && Self.Alive && Self.Life == flight.SourceLife) Self.RestoreHp(Self.MaxHp * D(".01"), now);
    }
    public override void DamageReceived(SourceActorState source, SourceHit hit, string school, bool reflected, SourceDecimal attackerAttack, long now)
    {
        if (!Self.Alive || _aura is null || now >= _auraEnd || school != "energy" || reflected || hit.Potential <= 0 || !source.Alive) return;
        Arena.Shoot(Self, 301331, Self.PositionAt(now), source.PositionAt(now), attackerAttack * D(".5"), "physical",
            target: source, reflected: true, lifesteal: 1);
    }
    private IEnumerable<SourceActorState> Enemies(long now, double? radius = null) => Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable &&
        (!radius.HasValue || SourceBattleMap.Distance(Self.PositionAt(now), a.PositionAt(now)) <= radius.Value));
    private SourceActorState? SpaceTarget(int id, long now)
    {
        var target = Arena.Actor(id);
        if (target is null || !target.Alive || target.Camp == Self.Camp || target.Untargetable) return null;
        var types = Arena.Controls.Types(target.ControlState(), now);
        if (types.Contains(26) && !types.Contains(32) || SourceBattleMap.Distance(Self.PositionAt(now), target.PositionAt(now)) > Arena.Data.Row("SkillTemplate_table", ("nId", 301301)).Int("iRange")) return null;
        return target;
    }
    private void Pull(SourceActorState target, long now)
    {
        var start = Self.PositionAt(now); var current = target.PositionAt(now);
        if (!target.Alive || target.Kit.CcImmune(false) || Arena.Controls.CcImmune(target.ControlState(), now) || SourceBattleMap.Distance(start, current) <= 72) return;
        var origin = target.StopPosition(now); double distance = SourceBattleMap.Distance(start, origin);
        var dest = distance > 72 ? SourceGeometry.PointAt(start, origin, 72 / distance) : origin;
        double? wall = Arena.Map.WallContact(origin, dest, 36);
        if (wall.HasValue) dest = SourceGeometry.PointAt(origin, dest, Math.Max(0, wall.Value - .001));
        target.Position = target.Stasis ? origin : Arena.ClipMotion(origin, dest); target.Motion = null;
        target.Kit.Interrupt(now); Arena.Emit(new PositionFact(target.Id, target.Position));
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Prepared prepared:
                var cast = prepared.Cast;
                if (!ReferenceEquals(_ready, cast) || !Self.Alive || cast.Generation != Self.Generation) return;
                _ready = null; var start = Self.PositionAt(now);
                if (cast.Slot == 1)
                {
                    Arena.Emit(new SkillFact(Self.Id, 301201, start, start, Self.Id));
                    foreach (var b in Self.Buffs.All())
                    {
                        var row = Arena.Data.Row("BuffTemplate_table", ("nBuffId", b.Template));
                        if (row.Int("iAspect") == -1 || row.Int("nEffectType") is 30 or 36) Self.RemoveBuff(b.Template, now);
                    }
                    Self.AddShield(301201, Self.MaxHp * D(".15"), now);
                    foreach (var target in Enemies(now, 192).ToArray())
                    { Pull(target, now); Self.Buff(301204, now, target); Self.Damage(target, cast.Power * D("1.57"), now); }
                    return;
                }
                var victim = SpaceTarget(cast.Target!.Value.ObjectId, now);
                if (victim is null || victim.Life != cast.Target)
                { Self.Cooldowns[2] = now + Self.SkillCooldown(20000, 2); Arena.Emit(new InterruptFact(Self.Id, 301301)); Cooldown(2, now); return; }
                Self.Position = Self.Stasis ? start : Arena.ClipMotion(start, victim.PositionAt(now)); Self.Motion = null;
                _aura = cast; _auraEnd = now + 5000;
                Arena.Emit(new PositionFact(Self.Id, Self.Position)); Arena.Emit(new SkillFact(Self.Id, 301301, start, Self.Position, victim.Id));
                foreach (int template in new[] { 301303, 301305, 301306 }) Self.Buff(template, now);
                Self.Damage(victim, cast.Power * D("2.33"), now, lifesteal: 1); Self.Buff(301302, now, victim);
                for (int offset = 250; offset <= 5000; offset += 250) Arena.Schedule(now + offset, new KitTickEvent(Self.Id, new AuraTick(cast)));
                Arena.Schedule(now + 5000, new KitTickEvent(Self.Id, new AuraTick(cast, true))); break;
            case AuraTick aura:
                if (!ReferenceEquals(_aura, aura.Cast) || !Self.Alive) return;
                if (aura.End) { _aura = null; Self.Cooldowns[2] = now + Self.SkillCooldown(20000, 2); Cooldown(2, now); return; }
                foreach (var target in Enemies(now, 192).ToArray())
                { Self.Damage(target, aura.Cast.Power * D(".25"), now, lifesteal: 1); Self.Buff(301312, now, target); }
                break;
            case Roll roll:
                if (!ReferenceEquals(_roll, roll) || !Self.Alive) return;
                var previous = SourceGeometry.PointAt(roll.Start, roll.Destination, (double)(roll.Previous - roll.Begin) / roll.Duration);
                var end = Self.PositionAt(now);
                foreach (var target in Enemies(now).ToArray())
                {
                    if (roll.Hits.Contains(target.Id) || SourceProjectileRules.ActorContact(previous, end,
                        new(target.Life, target.Camp, target.Alive, target.PositionAt(roll.Previous), target.PositionAt(now))) is null) continue;
                    roll.Hits.Add(target.Id); Self.Buff(301411, now, target); Self.Buff(301412, now, target); Self.Damage(target, roll.Power * D("1.71"), now);
                }
                if (now >= roll.Begin + roll.Duration) { _roll = null; Self.RemoveBuff(301403, now); }
                else { roll.Previous = now; Arena.Schedule(Math.Min(now + 20, roll.Begin + roll.Duration), new KitTickEvent(Self.Id, roll)); }
                break;
        }
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || !Self.Alive || _ready is not null || Self.Cooldowns[slot] > now || Self.Sealed(slot, now)) return;
        if (slot != 1 && Arena.Controls.Blocked(Self.ControlState(), "attack", now)) return;
        var row = Arena.Data.Row("SkillTemplate_table", ("nId", skill)); var power = Self.Stat("iAttack", now);
        var target = slot == 2 ? SpaceTarget(targetId, now) : null;
        if (slot == 2) { if (_aura is not null || target is null) return; dest = target.PositionAt(now); }
        else if (slot is 0 or 10 && (!Arena.Map.Inside(dest) || start == dest)) return;
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot == 0 ? Self.FireInterval(now) : row.Int("iCoolTime"), slot);
        if (slot == 0) Arena.Shoot(Self, 301100, start, dest, power, "physical", basic: true);
        else if (slot == 10)
        {
            dest = Arena.Map.Clamp(SourceGeometry.PointAt(start, dest, 336 / SourceBattleMap.Distance(start, dest)));
            var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); if (!stopped) body = start;
            double? wall = Arena.Map.WallContact(body, dest, 36);
            if (wall.HasValue) dest = SourceGeometry.PointAt(body, dest, Math.Max(0, wall.Value - .001));
            dest = new(Math.Round(dest.X, MidpointRounding.ToEven), Math.Round(dest.Y, MidpointRounding.ToEven));
            Self.SetMotion(body, dest, 720, now, 4); var motion = Self.Motion!.Value; Self.ForcedUntil = motion.End;
            _roll = new(body, motion.Destination, now, motion.End - now, power);
            Arena.Schedule(now + Math.Min(20, _roll.Duration), new KitTickEvent(Self.Id, _roll));
            Arena.Emit(new PositionFact(Self.Id, motion.Destination, 720, 4)); Arena.Emit(new SkillFact(Self.Id, 301401, start, motion.Destination)); Self.Buff(301403, now);
        }
        else
        {
            var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false);
            Self.Position = stopped ? body : start; Self.Motion = null; if (_roll is not null) Interrupt(now);
            _ready = new(slot, power, Self.Generation, dest, target?.Life);
            if (slot == 2) Self.Cooldowns[2] = now + row.Int("iReadyTime") + 5000 + Self.SkillCooldown(row.Int("iCoolTime"), 2);
            Arena.Schedule(now + row.Int("iReadyTime"), new KitTickEvent(Self.Id, new Prepared(_ready)));
            Arena.Emit(new PositionFact(Self.Id, start)); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, targetId, 1));
        }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(value);
}
