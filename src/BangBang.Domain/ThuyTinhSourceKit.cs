namespace BangBang.Domain;

/// <summary>Local source Thuy Tinh: five marks, one reward per freeze and native water-wall obstacles.</summary>
public sealed class ThuyTinhSourceKit(SourceActorState self) : SourceBattleKit(self)
{
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { [0] = 353100, [1] = 353201, [2] = 353301, [10] = 353101 };
    private static readonly int[] Marks = [353200, 353201, 353202, 353204], IceBuffs = [353121, 353122, 353123, 353125];
    private sealed record Ice(int Generation);
    private sealed record Ready(MapPoint Destination, SourceDecimal Power) : SourceKitEvent;
    private sealed class Wall(uint prop, long end) { public readonly uint Prop = prop; public readonly long End = end; public List<(uint Id, MapPoint Position)> Blocks = []; }
    private sealed record WallEnd(Wall Cast) : SourceKitEvent;
    private sealed record IceTick(Ice Cast, int Index) : SourceKitEvent;
    private sealed record Area(uint Id, MapPoint Position, SourceDecimal Power, int Generation, int Index) : SourceKitEvent;
    private sealed record Expire(uint Id) : SourceKitEvent;
    private Ice? _ice; private Ready? _ready; private Wall? _wall; private long _passiveAt;
    public override bool CastLocked => _ready is not null;
    public override bool WalkingLocked => _ready is not null || _ice is not null;
    public override bool CcImmune(bool slow) => _ice is not null;
    public override bool RejectBuff(SourceActorState caster, int template) => _ice is not null && caster.Camp != Self.Camp;
    public override bool AcceptsOutsideAim(int slot, long now) => slot == 1 && Cancel(now);
    internal bool BotIce => _ice is not null;
    internal bool BotHasWall => _wall is not null;
    internal IReadOnlyList<MapRectangle> BotWallRects =>
        _wall is { } w
            ? w.Blocks.Select(b => new MapRectangle(
                b.Position.X - 36, b.Position.Y - 36,
                b.Position.X + 36, b.Position.Y + 36)).ToArray()
            : [];
    private bool Cancel(long now) => _wall is not null && Self.HasBuff(353501, now);
    public override SkillStatus Status(int slot, long now) => new(slot == 1 && Cancel(now) ? 353501 : Slots[slot], slot, -1, slot == 1 && Cancel(now) ? 0 : Self.Cooldowns[slot], 0);
    public override IReadOnlyList<MapRectangle> WaterRectangles(long now) => _wall is { } w && w.End > now ? w.Blocks.Select(b => new MapRectangle(b.Position.X - 36, b.Position.Y - 36, b.Position.X + 36, b.Position.Y + 36)).ToArray() : [];
    public override void Spawn(long now) { Self.Buff(353111, now); Cooldown(1, now, true); }
    private void EndIce(long now) { if (_ice is null) return; _ice = null; foreach (int buff in IceBuffs) Self.RemoveBuff(buff, now); Self.Buff(353131, now); Self.SyncSpeed(now); }
    public override bool InterceptLethal(long now)
    {
        if (_ice is not null || now < _passiveAt) return false; Interrupt(now); Self.Cleanse(now); _passiveAt = now + 15000; Self.CommitFormHealth(1, now); _ice = new(Self.Generation); for (int i = 1; i <= 4; i++) Arena.Schedule(now + i * 500, new KitTickEvent(Self.Id, new IceTick(_ice, i))); foreach (int buff in IceBuffs) Self.Buff(buff, now, duration: 2000); Self.Buff(353124, now, duration: 15000); Self.SyncSpeed(now); return true;
    }
    public override void Interrupt(long now) { if (_ready is not null) { _ready = null; Arena.Emit(new InterruptFact(Self.Id, 353301)); } if (!Self.Alive) EndIce(now); Self.SyncSpeed(now); }
    public override void Update(long now) { if (_ready is not null && Self.Sealed(2, now)) Interrupt(now); }
    private void Mark(SourceActorState target, long now, int count = 1)
    {
        if (Self.BorrowExecution is not null) return;
        if (!target.Alive || target.HasBuff(353403, now) || target.Kit.RejectBuff(Self, 353200)) return; int stage = Enumerable.Range(0, 4).Where(i => target.HasBuff(Marks[i], now)).Select(i => i + 1).DefaultIfEmpty(0).Max(); foreach (int buff in Marks) if (target.HasBuff(buff, now)) target.RemoveBuff(buff, now); if (stage + count < 5) Self.Buff(Marks[stage + count - 1], now, target); else foreach (int buff in new[] { 353401, 353403, 353205 }) Self.Buff(buff, now, target);
    }
    private void RemoveWall(long now) { var wall = _wall; _wall = null; if (wall is null) return; foreach (var block in wall.Blocks) Arena.RemoveObject(block.Id, true); Arena.RemoveObject(wall.Prop); Self.RemoveBuff(353501, now); Cooldown(1, now, true); Cooldown(1, now); }
    private void CreateWall(MapPoint start, MapPoint center, SourceDecimal power, long now)
    {
        double length = SourceBattleMap.Distance(start, center); var normal = new MapPoint((center.X - start.X) / length, (center.Y - start.Y) / length); var axis = new MapPoint(-normal.Y, normal.X);
        foreach (var target in Arena.Actors.ToArray()) { var pos = target.PositionAt(now); double x = pos.X - center.X, y = pos.Y - center.Y; if (target.Alive && target.Camp != Self.Camp && Math.Abs(x * axis.X + y * axis.Y) <= 108 && Math.Abs(x * normal.X + y * normal.Y) <= 36) { Self.Damage(target, power * D("2.21"), now, school: "energy"); Mark(target, now, 2); } }
        var centers = Enumerable.Range(-4, 9).Select(i => new MapPoint(Math.Round(center.X + axis.X * i * 72, MidpointRounding.ToEven), Math.Round(center.Y + axis.Y * i * 72, MidpointRounding.ToEven))).Where(p => Arena.Map.Clamp(p) == p).ToArray();
        var rects = centers.Select(p => new MapRectangle(p.X - 36, p.Y - 36, p.X + 36, p.Y + 36)).ToArray(); var wall = _wall = new Wall(Arena.AddObject(Self, 353205, center), now + 4000);
        for (int i = 0; i < centers.Length; i++)
        {
            var pushes = new Dictionary<int, MapPoint>(); bool skip = false;
            foreach (var target in Arena.Actors.ToArray()) { var current = target.PositionAt(now); if (!target.Alive || SourceGeometry.RectangleContact(current, current, [rects[i]], 35.999) is null) continue; if (target.Info.Summon is not null) { skip = true; break; } var occupied = Arena.Actors.Where(a => a.Alive && a.Id != target.Id).Select(a => pushes.GetValueOrDefault(a.Id, a.PositionAt(now))).ToArray(); var dest = Arena.FreePosition(current, now, rects, occupied); if (!dest.HasValue) { skip = true; break; } pushes[target.Id] = dest.Value; }
            if (skip) continue;
            foreach (var (id, dest) in pushes) { var target = Arena.Actor(id)!; target.Kit.Interrupt(now); target.Position = dest; target.Motion = null; target.ForcedUntil = now; Arena.Emit(new PositionFact(id, dest)); }
            uint block = Arena.AddSourceObject(Self, 353201, centers[i], 3, -1); wall.Blocks.Add((block, centers[i]));
        }
        foreach (var target in Arena.Actors.ToArray())
        {
            if (!target.Alive || target.Motion is not { } motion || motion.End <= now) continue; var origin = target.PositionAt(now); var dest = motion.Destination;
            if (motion.Kind == 0 && target.ForcedUntil <= now && SourceGeometry.RectangleContact(origin, dest, Arena.WaterRectangles(now), 35.999) is null) continue;
            var clipped = Arena.ClipMotion(origin, dest); if (clipped == dest) continue; var old = target.Motion; var lineage = target.WaterMotionOrigin is { } history && target.WaterReclippedMotion == old && target.WaterMotionGeneration == target.Generation ? history : motion;
            int speed = Math.Max(1, (int)Math.Round(SourceBattleMap.Distance(origin, dest) * 1000 / (motion.End - now), MidpointRounding.ToEven)); var (body, _) = SourceMeleeRules.PrepareDisplacement(target, now, interrupt: false); clipped = Arena.ClipMotion(body, dest); target.SetMotion(body, clipped, speed, now, motion.Kind); target.ForcedUntil = Math.Min(target.ForcedUntil, target.Motion!.Value.End);
            if (motion.Kind == 1) { target.WaterMotionOrigin = lineage; target.WaterReclippedMotion = target.Motion; target.WaterMotionGeneration = target.Generation; }
            Arena.Emit(new PositionFact(target.Id, clipped, speed, motion.Kind));
        }
        Arena.Schedule(now + 4000, new KitTickEvent(Self.Id, new WallEnd(wall))); Self.Buff(353501, now); Cooldown(1, now, true);
    }
    public override void Event(SourceKitEvent value, long now)
    {
        switch (value)
        {
            case IceTick i: if (!ReferenceEquals(_ice, i.Cast) || !Self.Alive || Self.Generation != i.Cast.Generation) return; Self.RestoreHp(Self.MaxHp * D(".0375"), now); if (i.Index == 4) EndIce(now); break;
            case WallEnd w: if (ReferenceEquals(_wall, w.Cast)) RemoveWall(now); break;
            case Expire e: Arena.RemoveObject(e.Id); break;
            case Ready r: if (!ReferenceEquals(_ready, r)) return; if (!Self.Alive || Self.Sealed(2, now)) { Interrupt(now); return; } _ready = null; Arena.Shoot(Self, 353301, Self.PositionAt(now), r.Destination, 0, "energy", power: r.Power, throughWalls: true, fixedDestination: true); Self.SyncSpeed(now); break;
            case Area a:
                foreach (var target in Arena.Actors.Where(t => t.Alive && t.Camp != Self.Camp && SourceBattleMap.Distance(a.Position, t.PositionAt(now)) <= 288).ToArray()) { Self.Damage(target, a.Power * D(".81"), now, school: "energy", periodic: true); Mark(target, now); Self.Buff(353304, now, target); }
                if (Self.Alive && Self.Generation == a.Generation && SourceBattleMap.Distance(a.Position, Self.PositionAt(now)) <= 288) Self.RestoreHp(a.Power * D(".5"), now); if (a.Index == 8) Arena.RemoveObject(a.Id); else Arena.Schedule(now + 500, new KitTickEvent(Self.Id, a with { Index = a.Index + 1 })); break;
        }
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now) { Self.Damage(target, flight.Raw, now, school: "energy", basic: true, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack); Mark(target, now); }
    public override bool FlightStep(SourceFlight flight, long now) { if (flight.Path.Template == 353100) return false; if (now < flight.Path.Finish) { flight.Path = flight.Path with { Previous = now }; Arena.Schedule(Math.Min(now + 20, flight.Path.Finish), new ProjectileTickEvent(flight.Id)); } else { uint id = Arena.AddObject(Self, 353301, flight.Path.Destination); Arena.Schedule(now + 500, new KitTickEvent(Self.Id, new Area(id, flight.Path.Destination, flight.Power, flight.SourceLife.Generation, 1))); Arena.EndFlight(flight.Id, true); } return true; }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int targetId, long now)
    {
        if (!Slots.TryGetValue(slot, out int skill) || Self.Blocked("attack", now) || Self.Sealed(slot, now)) return; bool cancel = slot == 1 && Cancel(now); if (!cancel && (Self.Cooldowns[slot] > now || !Arena.Map.Inside(dest) || slot is 0 or 1 && start == dest || slot != 0 && SourceBattleMap.Distance(start, dest) > 600)) return;
        if (cancel) { EndIce(now); Arena.Emit(new SkillFact(Self.Id, 353501, start, start, Self.Id)); RemoveWall(now); return; }
        var power = Self.Stat("iEgAtk", now); Self.Cooldowns[slot] = now + Self.SkillCooldown(slot switch { 0 => Self.FireInterval(now), 1 => 10000, 2 => 25000, _ => 6000 }, slot); if (slot == 0) { Arena.Shoot(Self, skill, start, dest, power, "energy", basic: true); Cooldown(0, now); return; }
        EndIce(now); Arena.Emit(new SkillFact(Self.Id, skill, start, dest, Ready: slot == 2 ? 1 : 0));
        if (slot == 10) foreach (var target in Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && SourceBattleMap.Distance(dest, a.PositionAt(now)) <= 192).ToArray()) { var missing = target.MaxHp - target.Hp; Self.Buff(353300, now, target); Mark(target, now); int version = target.Buffs.Version(353205); bool extra = target.HasBuff(353205, now) && target.FreezeConsumedVersion != version; if (extra) target.FreezeConsumedVersion = version; Self.Damage(target, power * D("1.75"), now, school: "energy"); if (extra) { Self.Damage(target, power * D("2.25") + missing * D(".15"), now, school: "energy"); Self.Buff(353601, now, target); Self.Cooldowns[10] = now; } }
        else if (slot == 1) CreateWall(start, dest, power, now);
        else { SourceMeleeRules.PrepareDisplacement(Self, now, interrupt: false); uint id = Arena.AddObject(Self, 353801, dest); Arena.Schedule(now + 50, new KitTickEvent(Self.Id, new Expire(id))); _ready = new(dest, power); Arena.Schedule(now + 50, new KitTickEvent(Self.Id, _ready)); }
        Cooldown(slot, now); Self.SyncSpeed(now);
    }
    private static SourceDecimal D(string s) => SourceDecimal.Parse(s);
}
