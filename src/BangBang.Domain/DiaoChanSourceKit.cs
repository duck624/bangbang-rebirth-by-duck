namespace BangBang.Domain;

/// <summary>Local source Diao Chan: nonrecursive fifth-mark burst, charm and returning fan projectiles.</summary>
public sealed class DiaoChanSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 348100, [1] = 348201, [2] = 348301, [10] = 348401 };
    public override IReadOnlySet<int> ChargedSlots { get; } = new HashSet<int> { 2 };
    private sealed record CastState(int Slot, MapPoint Destination, SourceDecimal Power, int Generation);
    private sealed record Prepared(CastState Cast) : SourceKitEvent;
    private sealed record DashEnd(CastState Cast) : SourceKitEvent;
    private sealed record Flowers(CastState Cast, int Index) : SourceKitEvent;
    private sealed record Charm(ActorLife Target, int Version, long End) : SourceKitEvent;
    private CastState? _ready, _dash; private int _spaceCount = 3; private long _spaceNext;
    public override bool CastLocked => _ready is not null || _dash is not null;
    public override bool WalkingLocked => CastLocked;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(2,_spaceCount,_spaceNext)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==2){_spaceCount=s.Count;_spaceNext=s.NextCharge;}}}
public override SkillStatus Status(int slot, long now) => new(Slots[slot], slot, slot == 2 ? _spaceCount : -1, Self.Cooldowns[slot], slot == 2 ? _spaceNext : 0);
    public override void Spawn(long now) { Self.Buff(348101, now); Self.Buff(348102, now); }
    public override void Interrupt(long now) { if (_ready is { } cast) Arena.Emit(new InterruptFact(Self.Id, Slots[cast.Slot])); _ready = _dash = null; if (Self.Motion is not null) { Self.Position = Self.PositionAt(now); Self.Motion = null; Self.ForcedUntil = now; Arena.Emit(new PositionFact(Self.Id, Self.Position)); } Self.SyncSpeed(now); }
    public override void Update(long now) { if (_ready is { } cast && Self.Sealed(cast.Slot, now)) Interrupt(now); while (_spaceNext != 0 && _spaceNext <= now) { _spaceCount = Math.Min(3, _spaceCount + 1); _spaceNext = _spaceCount < 3 ? _spaceNext + Self.SkillCooldown(8000) : 0; Cooldown(2, now); } }
    private void Mark(SourceActorState target, SourceDecimal power, int generation, long now)
    { if(Self.BorrowExecution is not null)return;
        if (!target.Alive || target.Kit.RejectBuff(Self, 348111)) return; int count = Enumerable.Range(0, 4).Where(i => target.HasBuff(348111 + i, now)).Select(i => i + 1).DefaultIfEmpty(0).Max(); foreach (int buff in Enumerable.Range(348111, 4)) if (target.HasBuff(buff, now)) target.RemoveBuff(buff, now);
        if (count < 4) { Self.Buff(348111 + count, now, target); return; }
        var pos = target.PositionAt(now); Self.Buff(348122, now, target); foreach (var victim in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 192).ToArray()) { Self.Damage(victim, power, now, school: "true", lifesteal: Self.Alive && Self.Generation == generation ? D(".25") : 0); Self.Buff(348123, now, victim); }
    }
    private void Impact(SourceFlight flight, SourceActorState target, long now)
    {
        Self.Damage(target, flight.Raw, now, school: "energy", lifesteal: Self.Alive && Self.Life == flight.SourceLife ? D(".25") : 0); Mark(target, flight.Power, flight.SourceLife.Generation, now);
        int skill = flight.Path.Template; if (skill is 348211 or 348301 or 348311) Self.Buff(348313, now, target);
        if (skill is 348301 or 348311 && Self.Alive && Self.Life == flight.SourceLife) foreach (int slot in new[] { 1, 10 }) { Self.Cooldowns[slot] = now + (long)Math.Round(Math.Max(0, Self.Cooldowns[slot] - now) * .7, MidpointRounding.ToEven); Cooldown(slot, now); }
        if (skill == 348401 && target.Alive) { foreach (int buff in new[] { 348402, 348403, 348404 }) Self.Buff(buff, now, target); if (target.HasBuff(348402, now) && target.Buffs.LastCaster(348402) == Self.Id) { var cast = new Charm(target.Life, target.Buffs.Version(348402), now + 1000); SourceMeleeRules.PrepareDisplacement(target, now); CharmTick(cast, now); } }
    }
    private void CharmTick(Charm cast, long now)
    {
        var target = Arena.Actor(cast.Target.ObjectId); if (target?.Alive != true || target.Life != cast.Target || !target.HasBuff(348402, now) || target.Buffs.Version(348402) != cast.Version) return;
        var start = target.PositionAt(now); var center = Self.PositionAt(now); double distance = SourceBattleMap.Distance(start, center); int speed = Math.Max(1, (int)Math.Round(target.BaseStat("iSpeed").TruncateInt64() * .5, MidpointRounding.ToEven)); long step = Math.Min(100, cast.End - now);
        if (distance > 72) { var (origin, _) = SourceMeleeRules.PrepareDisplacement(target, now, interrupt: false); double remaining = SourceBattleMap.Distance(origin, center); var dest = SourceGeometry.PointAt(origin, center, Math.Min(speed * step / 1000.0, Math.Max(0, remaining - 72)) / Math.Max(1, remaining)); target.SetMotion(origin, dest, speed, now, 1); target.ForcedUntil = target.Motion!.Value.End; Arena.Emit(new PositionFact(target.Id, target.Motion.Value.Destination, speed, 1)); }
        if (now + step < cast.End) Arena.Schedule(now + step, new KitTickEvent(Self.Id, cast));
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: "energy", basic: true, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override bool FlightStep(SourceFlight flight, long now)
    {
        var p = flight.Path; if (p.Template == 348100) return false; bool returning = p.Template == 348311, fan = p.Template is 348301 or 348311; if (fan && (!Self.Alive || Self.Life != flight.SourceLife)) { Arena.EndFlight(flight.Id, false); return true; }
        var homing = returning ? Self : p.Target.HasValue ? Arena.Actor(p.Target.Value.ObjectId) : null; MapPoint start, end; bool reached;
        if (homing is not null)
        {
            if (!homing.Alive || homing.Life != p.Target || !returning && homing.Untargetable) { Arena.EndFlight(flight.Id, false); return true; }
            start = p.Position; var dest = homing.PositionAt(now); end = SourceGeometry.PointAt(start, dest, Math.Min(1, p.Speed * (now - p.Previous) / 1000.0 / Math.Max(1, SourceBattleMap.Distance(start, dest)))); if (dest != p.Destination) { Arena.Emit(new ProjectileAimFact(flight.Id, Rounded(start), Rounded(dest))); p = p with { Destination = dest }; }
            reached = SourceBattleMap.Distance(end, dest) < 1;
        }
        else { start = SourceGeometry.PointAt(p.Start, p.Destination, (double)(p.Previous - p.Begin) / (p.Finish - p.Begin)); end = SourceGeometry.PointAt(p.Start, p.Destination, Math.Min(1, (double)(now - p.Begin) / (p.Finish - p.Begin))); reached = now >= p.Finish; }
        var candidates = homing is not null && !returning ? new[] { homing } : Arena.Actors.ToArray();
        var contacts = candidates.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && !flight.Hits.Contains(a.Life)).Select(a => (Actor: a, Hit: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(p.Previous,now), fan ? 84 : p.Template == 348401 ? 72 : 36))).Where(c => c.Hit.HasValue).OrderBy(c => c.Hit).ThenBy(c => c.Actor.Id).ToArray();
        foreach (var (target, _) in contacts) { if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now) || target.HasBuff(351401, now) || new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => target.HasBuff(t, now))) { if (target.HasBuff(351401, now)) target.Kit.Reflect(flight, now); Arena.EndFlight(flight.Id, false); return true; } flight.Hits.Add(target.Life); Impact(flight, target, now); if (!fan) { Arena.EndFlight(flight.Id, true); return true; } }
        if (reached || now >= p.Begin + 5000)
        {
            Arena.EndFlight(flight.Id, false); if (fan && !returning) { var pos = Rounded(end); var dest = Self.PositionAt(now); var bonus = Arena.Controls.AttributeBonus(Self.ControlState(), new HashSet<int> { 37 }, now, Self.CrystalBonus(37)); int speed = Math.Max(1, (int)Math.Round(240 * double.Parse((1 + bonus).ToString(), System.Globalization.CultureInfo.InvariantCulture), MidpointRounding.ToEven)); long duration = Math.Max(1, (long)Math.Ceiling(SourceBattleMap.Distance(pos, dest) * 1000 / speed)); var ret = Arena.RegisterSourceFlight(Self, new(348311, pos, dest, now, now + duration, speed, now, pos, Self.Life, true), flight.Power * D("1.8"), "energy", flight.Power); ret.AttackKey = flight.AttackKey; }
            return true;
        }
        if (homing is not null) p = p with { Finish = Math.Min(p.Begin + 5000, now + Math.Max(1, (long)Math.Ceiling(SourceBattleMap.Distance(end, homing.PositionAt(now)) * 1000 / p.Speed))) };
        flight.Path = p with { Position = end, Previous = now }; Arena.Schedule(Math.Min(now + 20, p.Finish), new ProjectileTickEvent(flight.Id)); return true;
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Flowers f:
                if (!Self.Alive || Self.Generation != f.Cast.Generation) return; var start = Self.PositionAt(now); var target = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && SourceBattleMap.Distance(start, a.PositionAt(now)) <= (f.Index == 0 ? 336 : 480) && Arena.TeamVisible(Self, a, now)).OrderBy(a => a.Info.Summon is not null).ThenBy(a => SourceBattleMap.Distance(start, a.PositionAt(now))).ThenBy(a => a.Id).FirstOrDefault(); if (f.Index == 0 && target is null) return; if (target is not null) Arena.Shoot(Self, 348211, start, target.PositionAt(now), f.Cast.Power * D(".5"), "energy", target: target, power: f.Cast.Power, throughWalls: true); if (f.Index < 3) Arena.Schedule(now + 150, new KitTickEvent(Self.Id, new Flowers(f.Cast, f.Index + 1))); break;
            case Charm c: CharmTick(c, now); break;
            case DashEnd d: if (!ReferenceEquals(_dash, d.Cast)) return; var (origin, _) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); _dash = null; Self.Position = origin; Self.Motion = null; Self.ForcedUntil = now; Self.SyncSpeed(now); break;
            case Prepared prepared:
                var cast = prepared.Cast; if (!ReferenceEquals(_ready, cast)) return; if (!Self.Alive || Self.Sealed(cast.Slot, now)) { Interrupt(now); return; }
                _ready = null; var pos = Self.PositionAt(now); Arena.Emit(new SkillFact(Self.Id, Slots[cast.Slot], pos, cast.Destination));
                if (cast.Slot == 1) { Self.SetMotion(pos, cast.Destination, 960, now, 3); Self.ForcedUntil = Self.Motion!.Value.End; _dash = cast; Arena.Schedule(Self.ForcedUntil, new KitTickEvent(Self.Id, new DashEnd(cast))); Arena.Schedule(now + 200, new KitTickEvent(Self.Id, new Flowers(cast, 0))); foreach (int buff in new[] { 348202, 348203, 348204, 348205, 348211 }) Self.Buff(buff, now, duration: buff == 348202 ? 1000 : null); Arena.Emit(new PositionFact(Self.Id, Self.Motion.Value.Destination, 960, 3)); }
                else if (cast.Slot == 10) Arena.Shoot(Self, 348401, pos, cast.Destination, cast.Power * D("1.52"), "energy", power: cast.Power, throughWalls: true);
                else { double theta = Math.Atan2(cast.Destination.Y - pos.Y, cast.Destination.X - pos.X); foreach (int offset in new[] { -15, 0, 15 }) { double angle = theta + offset * Math.PI / 180; var dest = new MapPoint(pos.X + Math.Round(480 * Math.Cos(angle), MidpointRounding.ToEven), pos.Y + Math.Round(480 * Math.Sin(angle), MidpointRounding.ToEven)); Arena.Shoot(Self, 348301, pos, dest, cast.Power * D(".6"), "energy", power: cast.Power, throughWalls: true); } }
                Self.SyncSpeed(now); break;
        }
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now || !Arena.Map.Inside(dest) || dest == start || slot == 2 && _spaceCount == 0) return;
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 6000, 2 => 3000, _ => 8000 }, slot); if (slot == 0) { Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true); Cooldown(0, now); return; }
        if (slot == 1) dest = Self.MoveDestination(start, SourceGeometry.PointAt(start, dest, 360 / SourceBattleMap.Distance(start, dest))); _ready = new(slot, dest, power, Self.Generation); var (body, stopped) = SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); Self.Position = stopped ? body : start; Self.Motion = null; Arena.Schedule(now + 100, new KitTickEvent(Self.Id, new Prepared(_ready))); if (slot == 2) { _spaceCount--; if (_spaceNext == 0) _spaceNext = now + Self.SkillCooldown(8000); Self.Buff(348321, now); }
        Cooldown(slot, now); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: 1)); Self.SyncSpeed(now);
    }
    private static MapPoint Rounded(MapPoint p) => new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven));
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
