namespace BangBang.Domain;

/// <summary>Local source Transformer: owner-bound E/R reactions, charged piercing shots and delayed beam.</summary>
public sealed class TransformerSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 324100, [1] = 324201, [2] = 324301, [10] = 324401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 10 };
    private sealed record Ready(int Slot, MapPoint Destination, SourceDecimal Power, int Generation) : SourceKitEvent;
    private sealed record Beam(Ready Cast, uint Id) : SourceKitEvent;
    private Ready? _ready; private int _rCount = 2; private long _rNext;
    internal bool BotReady => _ready is not null;
    public override bool CastLocked => _ready is not null;
    public override bool WalkingLocked => CastLocked;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(10,_rCount,_rNext)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==10){_rCount=s.Count;_rNext=s.NextCharge;}}}
public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 10 ? _rCount : -1, Self.Cooldowns[slot], slot == 10 ? _rNext : 0);
    public override void Spawn(long now) => Self.Buff(324101, now);
    public override void Interrupt(long now) { var cast = _ready; _ready = null; if (cast is null) return; Arena.Emit(new InterruptFact(Self.Id, Slots[cast.Slot])); Self.SyncSpeed(now); }
    public override void Update(long now) { if (_ready is { } cast && Self.Sealed(cast.Slot, now)) Interrupt(now); while (_rNext != 0 && _rNext <= now) { _rCount = Math.Min(2, _rCount + 1); _rNext = _rCount < 2 ? _rNext + Self.SkillCooldown(6000) : 0; Cooldown(10, now); } }
    private void Passive(int generation, long now) { if(Self.BorrowExecution is not null)return; if (Self.Alive && Self.Generation == generation) { Self.Buff(324111, now); Self.Buff(324112, now); } }
    private void SkillHit(SourceActorState target, int slot, SourceDecimal power, int generation, long now)
    {
        Self.Damage(target, power * D(slot == 1 ? "2.12" : "1.92"), now, school: "energy"); int other = slot == 1 ? 324402 : 324203;
        if (target.HasBuff(other, now) && target.Buffs.LastCaster(other) == Self.Id) { target.RemoveBuff(other, now); Self.Buff(324411, now, target); Self.Damage(target, target.MaxHp * D(".15"), now, school: "energy"); Self.Buff(324413, now, target); }
        foreach (int buff in slot == 1 ? new[] { 324202, 324203 } : new[] { 324402, 324403, 324404 }) Self.Buff(buff, now, target);
        if (slot == 10 && Self.Alive && Self.Generation == generation) { Self.Cooldowns[1] = Math.Max(now, Self.Cooldowns[1] - 1200); if (_rNext != 0) _rNext = Math.Max(now, _rNext - 900); Cooldown(1, now); Cooldown(10, now); }
        Passive(generation, now);
    }
    public override void Event(SourceKitEvent value, long now)
    {
        if (value is Ready cast) { if (!ReferenceEquals(_ready, cast) || !Self.Alive) return; _ready = null; var start = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, Slots[cast.Slot], start, cast.Destination)); if (cast.Slot == 2) { uint id = Arena.AddObject(Self, 324301, cast.Destination); Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Beam(cast, id))); } else Arena.Shoot(Self, Slots[cast.Slot], start, cast.Destination, 0, "energy", power: cast.Power, throughWalls: true); Self.SyncSpeed(now); }
        else if (value is Beam beam) { Arena.RemoveObject(beam.Id, true); foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(beam.Cast.Destination, a.PositionAt(now)) <= 192).ToArray()) { var raw = beam.Cast.Power * D("2.5") + target.MaxHp * D(".15"); if (target.HasBuff(324413, now) && target.Buffs.LastCaster(324413) == Self.Id) raw *= D("1.5"); Self.Damage(target, raw, now, school: "energy"); Self.Buff(324313, now, target); Passive(beam.Cast.Generation, now); } }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    { Self.Damage(target, flight.Raw, now, school: "energy", basic: flight.Basic, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack); if (flight.Path.Template == 324201) { var pos = target.PositionAt(now); foreach (var enemy in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 144).ToArray()) SkillHit(enemy, 1, flight.Power, flight.SourceLife.Generation, now); } }
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var p = flight.Path; if (p.Template != 324401) return false; var start = SourceGeometry.PointAt(p.Start, p.Destination, (double)(p.Previous - p.Begin) / (p.Finish - p.Begin)); var end = SourceGeometry.PointAt(p.Start, p.Destination, Math.Min(1, (double)(now - p.Begin) / (p.Finish - p.Begin)));
        var contacts = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && !flight.Hits.Contains(a.Life)).Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(p.Previous,now), 84))).Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).ToArray();
        foreach (var (target, _) in contacts) { if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now))) { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; } flight.Hits.Add(target.Life); SkillHit(target, 10, flight.Power, flight.SourceLife.Generation, now); }
        if (now >= p.Finish) Arena.EndFlight(flight.Id, false); else { flight.Path = p with { Previous = now }; Arena.Schedule(Math.Min(now + 20, p.Finish), new ProjectileTickEvent(flight.Id)); }
        return true;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || !Arena.Map.Inside(dest) || slot != 2 && dest == start || slot == 10 && _rCount == 0 || slot == 2 && SourceBattleMap.Distance(start, dest) > 960) return;
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 8000, 2 => 20000, _ => 3000 }, slot);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true);
        else { if (slot == 10) { _rCount--; if (_rNext == 0) _rNext = now + Self.SkillCooldown(6000); } var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); Self.Position = stopped ? body : start; Self.Motion = null; _ready = new(slot, dest, power, Self.Generation); Arena.Schedule(now + 100, new KitTickEvent(Self.Id, _ready)); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); Self.SyncSpeed(now); }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
