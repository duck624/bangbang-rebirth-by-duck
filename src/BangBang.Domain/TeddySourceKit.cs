namespace BangBang.Domain;

/// <summary>Teddy source has only E/Space: no invented fourth active skill.</summary>
public sealed class TeddySourceKit : SourceBattleKit
{
    public TeddySourceKit(SourceActorState self) : base(self) { self.Cooldowns.Remove(10); }
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 306100, [1] = 306201, [2] = 306301 };
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    {
        Self.Damage(target, flight.Raw, now, school: flight.School, basic: flight.Basic, sourceLife: flight.SourceLife,
            attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
        if (flight.Path.Template == 306100) foreach (int t in new[] { 306101, 306102, 306103 }) Self.Buff(t, now, target);
    }
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var p = flight.Path; if (p.Template != 306301) return false;
        var start = SourceGeometry.PointAt(p.Start, p.Destination, (double)(p.Previous - p.Begin) / (p.Finish - p.Begin));
        var end = SourceGeometry.PointAt(p.Start, p.Destination, Math.Min(1, (double)(now - p.Begin) / (p.Finish - p.Begin)));
        foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp).ToArray())
        {
            bool blocked = target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now));
            if (blocked && SourceProjectileRules.ActorContact(start, end, target.ProjectileView(p.Previous,now)) is not null)
            {
                if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now);
                Arena.EndFlight(flight.Id, false); return true;
            }
        }
        if (now < p.Finish)
        { flight.Path = p with { Previous = now }; Arena.Schedule(Math.Min(now + 20, p.Finish), new ProjectileTickEvent(flight.Id)); return true; }
        Arena.EndFlight(flight.Id, true);
        foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp).ToArray())
        {
            double distance = SourceBattleMap.Distance(p.Destination, target.PositionAt(now)); if (distance > 216) continue;
            Self.Damage(target, flight.Raw, now, school: "energy", sourceLife: flight.SourceLife);
            if (distance <= 144) foreach (int t in new[] { 306311, 306321, 306331, 306341 }) Self.Buff(t, now, target);
        }
        return true;
    }
    public override void Event(SourceKitEvent value, long now) { }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || !Self.Alive || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (slot != 1 && Self.Blocked("attack", now)) return;
        if (slot != 1 && (!Arena.Map.Inside(dest) || start == dest) || slot == 2 && SourceBattleMap.Distance(start, dest) > 528) return;
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, _ => 25000 }, slot);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, Self.Stat("iEgAtk", now), "energy", basic: true);
        else if (slot == 1)
        {
            Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id));
            var allies = Arena.Actors.Where(a => a.Id != Self.Id && a.Camp == Self.Camp && a.Alive)
                .OrderBy(a => SourceBattleMap.Distance(start, a.PositionAt(now))).ThenBy(a => a.Id).Take(2).Prepend(Self).ToArray();
            foreach (var target in allies) target.RestoreHp(target.MaxHp * SourceDecimal.Parse(".2"), now);
            foreach (var b in Self.Buffs.All()) if (Arena.Data.Row("BuffTemplate_table", ("nBuffId", b.Template)).Int("iAspect") == -1) Self.RemoveBuff(b.Template, now);
        }
        else Arena.LaunchFlight(Self, skill, start, dest, Self.HasBuff(10400233, now) ? 1.15 : 1,
            Self.Stat("iEgAtk", now) * SourceDecimal.Parse("3.79"), "energy");
        Cooldown(slot, now);
    }
}
