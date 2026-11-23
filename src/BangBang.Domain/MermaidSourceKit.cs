namespace BangBang.Domain;

/// <summary>Local source Mermaid: placed geyser, one owned-mark proc per skill hit and a piercing wave.</summary>
public sealed class MermaidSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 340100, [1] = 340201, [2] = 340301, [10] = 340401 };
    private sealed record Wave(int Generation, MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed record Geyser(uint Id, MapPoint Position, SourceDecimal Power) : SourceKitEvent;
    private Wave? _ready;
    public override bool CastLocked => _ready is not null;
    public override bool WalkingLocked => _ready is not null;
    public override void Spawn(long now) => Self.Buff(340101, now);
    public override void Update(long now) { if (_ready is not null && Self.Sealed(2, now)) Interrupt(now); }
    public override void Interrupt(long now) { if (_ready is not null) { _ready = null; Arena.Emit(new InterruptFact(Self.Id, 340301)); } Self.SyncSpeed(now); }
    private SourceActorState[] Enemies(MapPoint center, int radius, long now) => Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && SourceBattleMap.Distance(center, a.PositionAt(now)) <= radius).ToArray();
    private void SkillHit(SourceActorState target, SourceDecimal raw, long now)
    {if(Self.BorrowExecution is not null){Self.Damage(target,raw,now,"energy");return;}
        bool marked = target.HasBuff(340103, now) && target.Buffs.LastCaster(340103) == Self.Id;
        if (!Self.Damage(target, raw, now, school: "energy")) return;
        if (marked && target.Alive) Self.Damage(target, target.MaxHp * D(".1"), now, school: "true");
        foreach (int buff in new[] { 340102, 340103, 340104 }) Self.Buff(buff, now, target);
    }
    private void Burst(SourceFlight flight, MapPoint center, long now)
    {
        var targets = Enemies(center, 120, now); foreach (var target in targets) SkillHit(target, flight.Raw, now);
        if (targets.Length > 0 && Self.Alive && Self.Life == flight.SourceLife)
        { Self.Cooldowns[10] = Math.Max(now, Self.Cooldowns[10] - 3000); Self.AddShield(340403, flight.Power * D("1.5"), now); Cooldown(10, now); }
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Geyser cast:
                Arena.RemoveObject(cast.Id); uint id = Arena.AddObject(Self, 340202, cast.Position); Arena.RemoveObject(id, true);
                foreach (var target in Enemies(cast.Position, 120, now)) { SkillHit(target, cast.Power * D("2.16"), now); Self.Buff(340212, now, target); }
                break;
            case Wave cast:
                if (!ReferenceEquals(_ready, cast) || !Self.Alive || Self.Generation != cast.Generation) return;
                if (Self.Sealed(2, now)) { Interrupt(now); return; }
                _ready = null; Self.SyncSpeed(now); Arena.Shoot(Self, 340301, Self.PositionAt(now), cast.Destination, cast.Power * D("4.44"), "energy", power: cast.Power, throughWalls: true); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: "energy", basic: flight.Basic, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var path = flight.Path; if (path.Template == 340100) return false; bool wave = path.Template == 340301;
        var start = SourceGeometry.PointAt(path.Start, path.Destination, (double)(path.Previous - path.Begin) / (path.Finish - path.Begin));
        var end = SourceGeometry.PointAt(path.Start, path.Destination, Math.Min(1, (double)(now - path.Begin) / (path.Finish - path.Begin)));
        var contacts = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && !flight.Hits.Contains(a.Life))
            .Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(path.Previous,now), wave ? 156 : 84)))
            .Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).ToArray();
        foreach (var (target, hit) in contacts)
        {
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now)))
            { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; }
            if (!wave) { Burst(flight, Rounded(SourceGeometry.PointAt(start, end, hit!.Value)), now); Arena.EndFlight(flight.Id, true); return true; }
            flight.Hits.Add(target.Life); SkillHit(target, flight.Raw, now); Self.Buff(340302, now, target);
        }
        if (now >= path.Finish) { if (!wave) Burst(flight, path.Destination, now); Arena.EndFlight(flight.Id, !wave); }
        else { flight.Path = path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, path.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || !Arena.Map.Inside(dest) || start == dest) return;
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, 2 => 25000, _ => 6000 }, slot);
        if (slot is 0 or 10) Arena.Shoot(Self, skill, start, dest, power * (slot == 10 ? D("2.05") : 1), "energy", basic: slot == 0, power: power, throughWalls: slot == 10);
        else if (slot == 1)
        {
            if (SourceBattleMap.Distance(start, dest) > 600) dest = Rounded(SourceGeometry.PointAt(start, dest, 600 / SourceBattleMap.Distance(start, dest)));
            uint id = Arena.AddObject(Self, skill, dest); Arena.Schedule(now + 800, new KitTickEvent(Self.Id, new Geyser(id, dest, power))); Arena.Emit(new SkillFact(Self.Id, skill, start, dest));
        }
        else
        {
            _ready = new(Self.Generation, dest, power); var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); Self.Position = stopped ? body : start; Self.Motion = null;
            Arena.Schedule(now + 500, new KitTickEvent(Self.Id, _ready)); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); Self.SyncSpeed(now);
        }
        Cooldown(slot, now);
    }
    private static MapPoint Rounded(MapPoint p) => new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven));
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
