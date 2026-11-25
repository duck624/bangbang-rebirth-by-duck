namespace BangBang.Domain;

/// <summary>Local source Sponge: point-target bubbles and one persistent soap pickup per damaging area cast.</summary>
public sealed class SpongeSourceKit : SourceBattleKit
{
    public SpongeSourceKit(SourceActorState self) : base(self) => self.Cooldowns.Remove(10);
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 319100, [1] = 319201, [2] = 319301 };
    private sealed record Soap(uint Id, MapPoint Position, long End) : SourceKitEvent { public long Previous; }
    private readonly Dictionary<uint, Soap> _soaps = [];
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 2;
    internal IReadOnlyList<(MapPoint Position, long End)> BotSoaps =>
    _soaps.Values.Select(s => (s.Position, s.End)).ToArray();
    public override void Spawn(long now) => Self.Buff(319101, now);
    private void Lob(int template, MapPoint start, MapPoint dest, long now, SourceDecimal power)
    {
        dest = Rounded(dest); double factor = template != 319102 && Self.HasBuff(10400233, now) ? 1.15 : 1;
        int speed = Math.Max(1, (int)Math.Round(SourceBattleMap.Distance(start, dest) * factor, MidpointRounding.ToEven));
        long duration = (long)Math.Round(1000 / factor, MidpointRounding.ToEven);
        Arena.RegisterSourceFlight(Self, new(template, start, dest, now, now + duration, speed, now, start), 0, "energy", power);
    }
    private void Passive(long now, int generation)
    {
        if (Self.BorrowExecution is not null) return;
        if (!Self.Alive || Self.Generation != generation) return;
        var start = Self.PositionAt(now); var candidates = new List<MapPoint>();
        foreach (int radius in new[] { 72, 120, 168 })
            for (int i = 0; i < 16; i++)
            {
                double angle = Math.Tau * i / 16; var pos = Rounded(new(start.X + radius * Math.Cos(angle), start.Y + radius * Math.Sin(angle)));
                if (pos == Arena.Map.Clamp(pos) && Arena.Map.WallContact(pos, pos) is null) candidates.Add(pos);
            }
        if (candidates.Count == 0) throw new InvalidOperationException("Không có vị trí đáp xà phòng hợp lệ trên map đã hỗ trợ.");
        Self.RestoreHp(Self.MaxHp * D(".1"), now);
        Lob(319102, start, candidates[Math.Min(candidates.Count - 1, (int)(Arena.Random() * candidates.Count))], now, 0);
    }
    private void Area(MapPoint center, double radius, SourceDecimal raw, int buff, long now, int generation)
    {
        bool lost = false;
        foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(center, a.PositionAt(now)) <= radius).ToArray())
        { lost |= Self.Damage(target, raw, now, school: "energy"); Self.Buff(buff, now, target); }
        if (lost) Passive(now, generation);
    }
    public override void Event(SourceKitEvent value, long now)
    {
        if (value is not Soap soap || !_soaps.TryGetValue(soap.Id, out var live) || !ReferenceEquals(soap, live)) return;
        var contact = Arena.Actors.Where(a => a.Alive && !a.Untargetable).Select(a => (Actor: a, Hit: SourceGeometry.CircleContact(a.PositionAt(soap.Previous), a.PositionAt(now), soap.Position, soap.Position, 36)))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).FirstOrDefault();
        if (contact.Actor is not null || now >= soap.End)
        {
            _soaps.Remove(soap.Id); Arena.RemoveObject(soap.Id, contact.Actor is not null);
            if (contact.Actor is { } target)
            { if (target.Camp == Self.Camp) target.RestoreHp(target.MaxHp * D(".1"), now); else Self.Buff(319104, now, target); }
            return;
        }
        soap.Previous = now; Arena.Schedule(Math.Min(now + 50, soap.End), new KitTickEvent(Self.Id, soap));
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: "energy", basic: flight.Basic, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; if (path.Template == 319100) return false;
        if (path.Template == 319201)
        {
            var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
            var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
            foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp))
            {
                if (!(target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now)) && !target.HasBuff(351401, now) && !new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now))) continue;
                if (SourceProjectileRules.ActorContact(start, end, target.ProjectileView(path.Previous, now)) is null) continue;
                if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true;
            }
        }
        if (now < path.Finish) { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); return true; }
        Arena.EndFlight(flight.Id, true);
        if (path.Template == 319201) Area(path.Destination, 96, flight.Power * D("1.7"), 319211, now, flight.SourceLife.Generation);
        else
        {
            uint id = Arena.AddObject(Self, 319102, path.Destination); var soap = new Soap(id, path.Destination, now + 8000) { Previous = now };
            _soaps[id] = soap; Arena.Schedule(now + 50, new KitTickEvent(Self.Id, soap));
        }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        if (slot != 2 && (!Arena.Map.Inside(dest) || start == dest)) return;
        if (slot == 1 && SourceBattleMap.Distance(start, dest) > 360) dest = Rounded(SourceGeometry.PointAt(start, dest, 360 / SourceBattleMap.Distance(start, dest)));
        Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, _ => 20000 }, slot);
        var power = Self.Stat("iEgAtk", now);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true, power: power);
        else if (slot == 1) Lob(skill, start, dest, now, power);
        else { Arena.Emit(new SkillFact(Self.Id, skill, start, start, Self.Id)); Area(start, 288, power * D("3.8"), 319311, now, Self.Generation); }
        Cooldown(slot, now);
    }
    private static MapPoint Rounded(MapPoint p) => new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven));
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
