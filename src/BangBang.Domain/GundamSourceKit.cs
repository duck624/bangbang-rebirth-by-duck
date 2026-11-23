namespace BangBang.Domain;

/// <summary>gundam_actions.py: source-approved V1 energy combo, missiles, interrupted laser and recoil.
/// Native activation remains scoped to tested map controllers; imported art alone is not gameplay coverage.</summary>
public sealed class GundamSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override bool BorrowChainPending=>_ready is not null;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 302600, [1] = 302701, [2] = 302801, [10] = 302901 };
    private sealed record Missile(int Generation, ActorLife Target, SourceDecimal Power) : SourceKitEvent;
    private sealed record Laser(int Generation, MapPoint Start, MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private Laser? _ready;
    private ActorLife? _comboTarget;
    private int _comboCount;
    private long _comboUntil;
    public override bool CastLocked => _ready is not null;
    private SourceDecimal Effect(int id) => SourceDecimal.Parse(Arena.Data.Row("EffectTemplate_table", ("nId", id)).Text("fAddVal"));
    public override void Died(long now) { _ready = null; _comboTarget = null; _comboCount = 0; _comboUntil = 0; }
    public override void Update(long now)
    { if (now >= _comboUntil) { _comboTarget = null; _comboCount = 0; } }
    public override void Interrupt(long now)
    {
        if (_ready is null) return;
        _ready = null;
        Self.Cooldowns[2] = now + Self.SkillCooldown(Arena.Data.Row("SkillTemplate_table", ("nId", 302801)).Int("iSkillBreakCoolTime"), 2);
        Arena.Emit(new InterruptFact(Self.Id, 302801)); Cooldown(2, now);
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    {
        Self.Damage(target, flight.Raw, now, school: flight.School, basic: flight.Basic, reflected: flight.Reflected,
            attackKey: flight.AttackKey, sourceLife: flight.SourceLife, attackerAttack: flight.AttackerAttack);
        if (flight.Path.Template == 302911) Self.Buff(302912, now, target);
        if (Self.BorrowExecution is not null || flight.Proc || !flight.Basic || !Self.Alive || Self.Life != flight.SourceLife || !target.Alive) return;
        if (_comboTarget != target.Life || now >= _comboUntil) _comboCount = 0;
        _comboTarget = target.Life; _comboCount++;
        _comboUntil = now + Arena.Data.Row("BuffTemplate_table", ("nBuffId", 302601)).Int("iPersistTime");
        // Source clears the live mark without changing its caster/version history.
        foreach (int template in new[] { 302601, 302602 })
            if (target.Buffs.GetRaw(template) is not null) target.RemoveBuff(template, now, expired: true);
        if (_comboCount == 3)
        {
            _comboCount = 0; Self.Buff(302612, now, target);
            Self.Damage(target, flight.Power * Effect(302611), now, school: "energy", basic: true, attackKey: flight.AttackKey);
        }
        else Self.Buff(302600 + _comboCount, now, target);
        // Source chooses25% (approved description/V1), not the unapproved40% raw effect field.
        if (target.Alive && Arena.Random() < .25)
            Arena.Shoot(Self, 302602, Self.PositionAt(now), target.PositionAt(now), flight.Power * Effect(302701), "energy",
                basic: true, target: target, power: flight.Power, proc: true);
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Missile cast:
                var target = Arena.Actor(cast.Target.ObjectId);
                if (Self.Alive && Self.Generation == cast.Generation && target is not null && target.Alive && target.Life == cast.Target)
                    Arena.Shoot(Self, 302701, Self.PositionAt(now), target.PositionAt(now), cast.Power * Effect(302701), "energy",
                        basic: true, target: target, power: cast.Power);
                break;
            case Laser cast:
                if (!Self.Alive || Self.Generation != cast.Generation || !ReferenceEquals(_ready, cast)) return;
                _ready = null; Arena.Emit(new SkillFact(Self.Id, 302801, cast.Start, cast.Destination));
                double distance = SourceBattleMap.Distance(cast.Start, cast.Destination);
                double ux = (cast.Destination.X - cast.Start.X) / distance, uy = (cast.Destination.Y - cast.Start.Y) / distance;
                var row = Arena.Data.Row("EffectTemplate_table", ("nId", 302801));
                double length = row.Int("iRange1"), halfWidth = row.Int("iRange2") / 2d;
                foreach (var victim in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp).ToArray())
                {
                    var p = victim.PositionAt(now); double dx = p.X - cast.Start.X, dy = p.Y - cast.Start.Y;
                    double along = dx * ux + dy * uy, side = -dx * uy + dy * ux;
                    double outsideX = Math.Max(0, Math.Max(-along, along - length)), outsideY = Math.Max(0, Math.Abs(side) - halfWidth);
                    if (Math.Sqrt(outsideX * outsideX + outsideY * outsideY) <= 36)
                        Self.Damage(victim, cast.Power * Effect(302801), now, school: "energy");
                }
                break;
        }
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        var row = Arena.Data.Row("SkillTemplate_table", ("nId", skill)); var power = Self.Stat("iEgAtk", now);
        var target = Arena.Actor(targetId);
        if (slot == 1)
        {
            if (target is null || !target.Alive || target.Camp == Self.Camp || target.Untargetable || SourceBattleMap.Distance(start, target.PositionAt(now)) > row.Int("iRange")) return;
            dest = target.PositionAt(now);
        }
        else if (!Arena.Map.Inside(dest) || start == dest) return;
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot == 0 ? Self.FireInterval(now) : row.Int("iCoolTime"), slot);
        if (slot == 0)
            Arena.Shoot(Self, skill, start, dest, power * Effect(302600), "energy", basic: true, power: power, speedMultiplier: 2);
        else if (slot == 1)
        {
            for (int count = 1; count <= row.Int("iCount"); count++)
                Arena.Schedule(now + count * row.Int("iInterval"), new KitTickEvent(Self.Id, new Missile(Self.Generation, target!.Life, power)));
            Arena.Emit(new SkillFact(Self.Id, skill, start, dest, target!.Id));
        }
        else if (slot == 10)
        {
            Arena.Shoot(Self, 302911, start, dest, power * Effect(302911), "energy", basic: true, power: power);
            var effect = Arena.Data.Row("EffectTemplate_table", ("nId", 302902));
            var end = Arena.Map.Clamp(SourceGeometry.PointAt(start, dest, -effect.Int("nEffectValB") / SourceBattleMap.Distance(start, dest)));
            var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); if (!stopped) body = start;
            double? wall = Arena.Map.WallContact(body, end, 36);
            if (wall.HasValue) end = SourceGeometry.PointAt(body, end, Math.Max(0, wall.Value - .001));
            end = new(Math.Round(end.X, MidpointRounding.ToEven), Math.Round(end.Y, MidpointRounding.ToEven));
            int speed = checked((int)SourceDecimal.Parse(effect.Text("fEffectVal")).TruncateInt64());
            Self.SetMotion(body, end, speed, now, 3); Self.ForcedUntil = Self.Motion!.Value.End;
            Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, speed, 3));
        }
        else
        {
            var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false);
            Self.Position = stopped ? body : start; Self.Motion = null;
            _ready = new(Self.Generation, start, dest, power);
            Arena.Schedule(now + row.Int("iReadyTime"), new KitTickEvent(Self.Id, _ready));
            Arena.Emit(new PositionFact(Self.Id, start)); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1));
        }
        Cooldown(slot, now);
    }
    public override IReadOnlyList<BattleFactEnvelope> Presentation(long now) => _ready is { } cast && Self.Alive
        ? [new(new SkillFact(Self.Id, 302801, cast.Start, cast.Destination, Ready: 1))] : [];
}
