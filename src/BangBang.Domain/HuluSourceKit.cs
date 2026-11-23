namespace BangBang.Domain;

/// <summary>Local source Hulu: finite healing fields, remaining-shield conversion and native NPC20017.</summary>
public sealed class HuluSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 311100, [1] = 311201, [2] = 311301, [10] = 311401 };
    private sealed record Passive(int Generation) : SourceKitEvent;
    private sealed record Convert(ActorLife Target, int Version, SourceDecimal Amount) : SourceKitEvent;
    private sealed record Area(uint Id, MapPoint Position, SourceDecimal Power, long End) : SourceKitEvent;
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 1;
    public override void Spawn(long now) { Self.Buff(311101, now); Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, new Passive(Self.Generation))); }
    private void Field(Area cast, long now, bool heal)
    { foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp == Self.Camp && SourceBattleMap.Distance(cast.Position, a.PositionAt(now)) <= 264).ToArray()) { if (heal) target.RestoreHp(cast.Power * D(".5"), now); int duration = (int)Math.Min(550, cast.End - now); if (duration > 0) { Self.Buff(311312, now, target, duration: duration); Self.Buff(311313, now, target, duration: duration); } } }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case Passive p:
                if (!Self.Alive || Self.Generation != p.Generation) return; Arena.Schedule(now + 3000, new KitTickEvent(Self.Id, p)); var pos = Self.PositionAt(now); var power = Self.Stat("iEgAtk", now); Arena.Emit(new SkillFact(Self.Id, 311111, pos, pos, Self.Id)); foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp == Self.Camp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 360).ToArray()) target.RestoreHp(power * D(".5"), now); break;
            case Convert c:
                var ally = Arena.Actor(c.Target.ObjectId); if (ally?.Alive != true || ally.Life != c.Target || ally.Buffs.Version(311201) != c.Version) return;
                var converted = ally.ConvertShield(311201, c.Amount, now, true); ally.RestoreHp(converted, now); if (ally.Shields.Any(s => s.Id == "311201" && s.Remaining == 0)) ally.RemoveBuff(311201, now); break;
            case Area a: Field(a, now, true); if (now < a.End) Arena.Schedule(now + 500, new KitTickEvent(Self.Id, a)); else Arena.RemoveObject(a.Id); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) => Self.Damage(target, flight.Raw, now, school: "energy", basic: true, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now) || Self.Cooldowns[slot] > now) return;
        var target = Arena.Actor(targetId);
        if (slot == 1) { if (target?.Alive != true || target.Camp != Self.Camp || SourceBattleMap.Distance(start, target.PositionAt(now)) > 480) return; }
        else if (!Arena.Map.Inside(dest) || slot == 0 && start == dest || slot is 2 or 10 && SourceBattleMap.Distance(start, dest) > (slot == 2 ? 480 : 336)) return;
        if (slot == 10 && (dest != Arena.Map.Clamp(dest) || Arena.Map.WallContact(dest, dest, 36) is not null)) return;
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 6000, 2 => 25000, _ => 8000 }, slot);
        if (slot == 0) Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true);
        else
        {
            Arena.Emit(new SkillFact(Self.Id, skill, start, slot == 1 ? target!.PositionAt(now) : dest, slot == 1 ? target!.Id : 0));
            if (slot == 1) { int version = target!.Buffs.Version(311201) + 1; for (int i = 1; i <= 5; i++) Arena.Schedule(now + i * 1200, new KitTickEvent(Self.Id, new Convert(target.Life, version, power * D(".45")))); target.AddShield(311201, power * D("2.25"), now, caster: Self); if (target.HasBuff(311201, now) && target.Buffs.Version(311201) == version) foreach (int buff in new[] { 311202, 311203, 311204 }) Self.Buff(buff, now, target); }
            else if (slot == 2) { var area = new Area(Arena.AddObject(Self, 311301, dest), dest, power, now + 4000); Field(area, now, false); Arena.Schedule(now + 500, new KitTickEvent(Self.Id, area)); }
            else Arena.AddHuluTurret(Self, dest, now);
        }
        Cooldown(slot, now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}

public sealed class HuluTurretSourceKit : SourceBattleKit
{
    public HuluTurretSourceKit(SourceActorState self) : base(self) => self.Cooldowns.Clear();
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>();
    private sealed record Tick(int Index) : SourceKitEvent;
    private sealed record Reveal : SourceKitEvent;
    private long _attackAt;
    public override void Spawn(long now) { _attackAt = now + 1000; Self.Buff(311421, now); Self.Buff(311431, now); Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Tick(1))); Arena.Schedule(now + 250, new KitTickEvent(Self.Id, new Reveal())); }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) { }
    public override void TauntAttack(SourceActorState target, long now, MapPoint start, MapPoint dest)
    {
        start = Self.PositionAt(now); if (!Self.Alive || !target.Alive || target.Untargetable || Self.Blocked("attack", now) || Self.Sealed(0, now) || now < _attackAt || SourceBattleMap.Distance(start, target.PositionAt(now)) > 360 || Arena.Map.WallContact(start, target.PositionAt(now)) is not null) return;
        _attackAt = now + 1000; var pos = target.PositionAt(now); dest = SourceGeometry.PointAt(start, pos, 360 / Math.Max(1, SourceBattleMap.Distance(start, pos))); var wall = Arena.Map.WallContact(start, dest); if (wall.HasValue) dest = SourceGeometry.PointAt(start, dest, Math.Max(0, wall.Value - .001)); dest = new(Math.Round(dest.X, MidpointRounding.ToEven), Math.Round(dest.Y, MidpointRounding.ToEven)); uint id = Arena.NewId(2); Arena.Emit(new ProjectileFact(id, Self.Id, 311411, start, dest, 32767));
        foreach (var enemy in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp).ToArray()) if (SourceProjectileRules.ActorContact(start, dest, enemy.ProjectileView(now,now), 48) is not null) { Self.Damage(enemy, Self.Stat("iEgAtk", now) * SourceDecimal.Parse(".5"), now, school: "energy", basic: true); Self.Buff(311412, now, enemy); }
        Arena.Emit(new ProjectileAimFact(id, dest, dest)); Arena.Emit(new ProjectileEndFact(id, true));
    }
    public override void Event(SourceKitEvent value, long now)
    {
        if (!Self.Alive) return;
        if (value is Reveal) { foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(Self.PositionAt(now), a.PositionAt(now)) <= 480).ToArray()) Self.Buff(311422, now, target); Arena.Schedule(now + 250, new KitTickEvent(Self.Id, value)); return; }
        if (value is not Tick tick) return;
        if (tick.Index == 10) { Self.CommitFormHealth(0, now); return; }
        Self.CommitFormHealth(SourceDecimal.Max(0, Self.Hp - Self.MaxHp * SourceDecimal.Parse(".02")), now); if (!Self.Alive) return;
        var start = Self.PositionAt(now); var targetEnemy = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable && SourceBattleMap.Distance(start, a.PositionAt(now)) <= 360 && Arena.Map.WallContact(start, a.PositionAt(now)) is null).OrderBy(a => SourceBattleMap.Distance(start, a.PositionAt(now))).ThenBy(a => a.Id).FirstOrDefault();
        if (targetEnemy is not null && !Self.Blocked("attack", now) && !Self.Sealed(0, now) && now >= _attackAt)
        {
            TauntAttack(targetEnemy, now, start, targetEnemy.PositionAt(now));
        }
        Arena.Schedule(now + 1000, new KitTickEvent(Self.Id, new Tick(tick.Index + 1)));
    }
}
