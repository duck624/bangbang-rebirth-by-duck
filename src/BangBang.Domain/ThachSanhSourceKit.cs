using System.Globalization;

namespace BangBang.Domain;

/// <summary>Local source Thạch Sanh: per-victim raw arrow budget, snapshotted crit/vamp and existing-form extensions.</summary>
public sealed class ThachSanhSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>
    { [0] = 338100, [1] = 338201, [2] = 338301, [10] = 338101 };
    private static readonly int[] SpaceBuffs = [338302, 338303, 338304, 338305, 338306];
    private sealed record Roll(int Generation) : SourceKitEvent;
    private Roll? _roll;
    public override bool CastLocked => _roll is not null;
    internal bool BotRoll => _roll is not null;
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 2;
    public override SkillStatus Status(int slot, long now) => new(slot == 0 && Self.HasBuff(338302, now) ? 338311 : Slots[slot], slot, -1, Self.Cooldowns[slot], 0);
    private void BasicSlot(long now) { Cooldown(0, now, true); Cooldown(0, now); }
    public override void Spawn(long now)
    { foreach (int buff in new[] { 338411, 338412, 338413 }) Self.Buff(buff, now); BasicSlot(now); }
    public override void BuffRemovedState(int template, bool existed, long now)
    { if (template == 338302 && existed) BasicSlot(now); }
    public override void Interrupt(long now)
    {
        if (_roll is null) return; _roll = null;
        Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = now;
        Arena.Emit(new PositionFact(Self.Id, Self.Position)); Self.RemoveBuff(338106, now);
    }
    private SourceDecimal Bonus(int attribute, long now) => Arena.Controls.AttributeBonus(Self.ControlState(), new HashSet<int> { attribute }, now, Self.CrystalBonus(attribute));
    private void Reward(long now, int generation)
    {
        if (Self.BorrowExecution is not null) return;
        if (!Self.Alive || Self.Generation != generation) return;
        Self.Buff(338421, now); if (!Self.HasBuff(338305, now)) return;
        foreach (int buff in SpaceBuffs)
        { var live = Self.Buffs.Get(buff, now); if (live is not null) Self.Buff(buff, now, duration: checked((int)(live.End - now + 5000))); }
        Self.Buff(338405, now); Self.Buff(338406, now); Self.Cooldowns[10] = 0; Cooldown(10, now);
    }
    private void Impact(SourceFlight flight, SourceActorState target, long now)
    {
        var raw = flight.Raw;
        if (flight.Path.Template == 338201)
        {
            var budget = flight.RawBudget!; var used = budget.GetValueOrDefault(target.Life);
            raw = SourceDecimal.Min(raw, SourceDecimal.Max(0, flight.Power * D("2.25") - used)); budget[target.Life] = used + raw;
        }
        if (raw != 0)
        {
            bool wasAlive = target.Alive; var steal = flight.SourceLife.Generation == Self.Generation ? flight.Lifesteal : 0;
            Self.Damage(target, raw, now, basic: flight.Basic, lifesteal: steal, criticalHandled: flight.Basic, crystalVamp: !flight.Basic, criticalDisplay: flight.CriticalDisplay);
            if (wasAlive && !target.Alive) Reward(now, flight.SourceLife.Generation);
        }
        if (flight.Path.Template == 338201) Self.Buff(338202, now, target);
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Impact(flight, target, now);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        double? wall = Arena.Map.WallContact(start, end);
        var contacts = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !flight.Hits.Contains(a.Life))
            .Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous, now))))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).ToArray();
        foreach (var (target, hit) in contacts)
        {
            if (wall.HasValue && hit >= wall) break;
            flight.Hits.Add(target.Life);
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)))
            { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            Impact(flight, target, now);
            if (path.Template != 338311) { Arena.EndFlight(flight.Id, true); return true; }
        }
        if (now >= path.Finish || wall.HasValue) Arena.EndFlight(flight.Id, wall.HasValue);
        else { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Event(SourceKitEvent value, long now)
    {
        if (value is not Roll roll || !ReferenceEquals(_roll, roll)) return;
        SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); Interrupt(now);
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || !Self.Alive || _roll is not null || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || slot != 10 && Self.Blocked("attack", now)) return;
        if (slot != 2 && (!Arena.Map.Inside(dest) || start == dest)) return;
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot == 0 ? Self.FireInterval(now) : slot == 2 ? 30000 : 8000, slot); Cooldown(slot, now);
        var power = Self.Stat("iAttack", now);
        if (slot == 0)
        {
            bool critical = Arena.Random() < double.Parse(SourceDecimal.Min(1, Bonus(27, now)).ToString(), CultureInfo.InvariantCulture);
            var ratio = critical ? SourceDecimal.Max(1, 2 + Bonus(31, now)) : 1;
            var flight = Arena.Shoot(Self, Self.HasBuff(338302, now) ? 338311 : 338100, start, dest, power * D("1.5") * ratio, "physical", basic: true,
                power: power, speedMultiplier: 1.5, lifesteal: Bonus(28, now)); if (flight is not null) flight.CriticalDisplay = critical; return;
        }
        if (slot == 1)
        {
            var budget = new Dictionary<ActorLife, SourceDecimal>(); double angle = Math.Atan2(dest.Y - start.Y, dest.X - start.X);
            foreach (double offset in new[] { -15, -7.5, 0, 7.5, 15 })
            {
                double rad = angle + offset * Math.PI / 180;
                var aim = new MapPoint(Math.Round(start.X + 600 * Math.Cos(rad), MidpointRounding.ToEven), Math.Round(start.Y + 600 * Math.Sin(rad), MidpointRounding.ToEven));
                var flight = Arena.Shoot(Self, skill, start, aim, power * D("1.5"), "physical", power: power); if (flight is not null) flight.RawBudget = budget;
            }
            return;
        }
        if (slot == 2)
        { Self.RestoreHp(Self.MaxHp * D(".25"), now); foreach (int buff in SpaceBuffs) Self.Buff(buff, now); BasicSlot(now); return; }
        var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); if (!stopped) body = start;
        foreach (var buff in Self.Buffs.All().ToArray())
        {
            var row = Arena.Data.Row("BuffTemplate_table", ("nBuffId", buff.Template)); int effect = row.Int("nEffectType");
            if (row.Int("iAspect") == -1 && (effect is 30 or 35 or 36 or 66 || effect == 201 && row.Int("nTypeParam") == 11 && D(row.Text("fEffectValA")) < 0)) Self.RemoveBuff(buff.Template, now);
        }
        Self.Cooldowns[1] = 0; Cooldown(1, now);
        foreach (int buff in new[] { 338103, 338104, 338105, 338106 }) Self.Buff(buff, now);
        dest = SourceGeometry.PointAt(start, dest, 264 / SourceBattleMap.Distance(start, dest)); Self.SetMotion(body, dest, 720, now, 4); Self.ForcedUntil = Self.Motion!.Value.End;
        _roll = new(Self.Generation); Arena.Schedule(Self.Motion.Value.End, new KitTickEvent(Self.Id, _roll));
        Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 720, 4)); Arena.Emit(new SkillFact(Self.Id, skill, start, Self.Motion.Value.Destination));
    }
    private static SourceDecimal D(string value) => SourceDecimal.Parse(string.IsNullOrEmpty(value) ? "0" : value);
}
