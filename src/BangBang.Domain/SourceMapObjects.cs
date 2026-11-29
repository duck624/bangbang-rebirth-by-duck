namespace BangBang.Domain;

public sealed record SourceMapTurretState(int Hits, ActorLife? Target, long Next, int Serial);
internal sealed class SourceTurretShot(int serial) { public int Serial { get; } = serial; public bool Hit { get; set; } }

public sealed class SourceMapObjects
{
    private readonly SourceBattleArena _arena;
    private readonly SourcePkController? _mode;
    private readonly Action? _pveAmbush;
    private readonly SourceMapScript _script;
    private readonly List<SourceActorState> _nodes = [];
    private readonly IReadOnlyDictionary<int, int[]> _prerequisites;
    public IReadOnlyList<SourceActorState> Nodes => _nodes.AsReadOnly();
    private readonly Dictionary<int, long> _repairReady = [];
    private readonly Dictionary<uint, (int Template, MapPoint Position)> _drops = [];
    private long _airDropAt;
    private static readonly int[] Pickups = [105, 106, 412, 413, 414, 417, 418];
    public SourceMapObjects(SourceBattleArena arena, SourcePkController mode, SourceMapScript script)
        : this(arena, mode, script, null) { }
    internal static SourceMapObjects ForPve201(SourceBattleArena arena, SourceMapScript script, Action ambush)
    {
        if (arena.Map.Id != 201 || script.Pve is null || script.Npcs.Any(n => n.Base || n.SpiderNest != 0))
            throw new UnresolvedFormulaException("Callback vật thể này chỉ dành cho solo map201.");
        return new(arena, null, script, ambush);
    }
    private SourceMapObjects(SourceBattleArena arena, SourcePkController? mode, SourceMapScript script, Action? pveAmbush)
    {
        _arena = arena; _mode = mode; _pveAmbush = pveAmbush; _script = script; _airDropAt = arena.Now + 60000;
        _prerequisites = script.Npcs.SelectMany(n => (n.Unlocks ?? []).Select(id => (Child: id, Parent: (3 << 26) | n.Instance))).GroupBy(p => p.Child).ToDictionary(g => g.Key, g => g.Select(p => p.Parent).ToArray());
        // Các callback mở ổ nhện/cổng PvE phải được cung cấp bởi controller riêng, không giả làm vật cản thường.
        if (script.Npcs.Any(n => n.SpiderNest != 0 && arena.Map.Id != 1 || (n.PveGate || n.PveAmbush) && pveAmbush is null)) throw new UnresolvedFormulaException("Map cần callback nhiệm vụ/ổ nhện trước khi mở trận.");
        foreach (var npc in script.Npcs.Where(n => !n.ScriptOnly))
        {
            if (npc.Hp > 0) _nodes.Add(arena.AddMapNpc(npc, a => new SourceMapObjectKit(a, this, npc)));
            else arena.AddStaticObject(new((uint)((3 << 26) | npc.Instance), 0, npc.Template, npc.Position, npc.Camp, Hp: npc.Hp));
        }
    }
    internal bool Locked(SourceMapNpc definition) => (_prerequisites.GetValueOrDefault(definition.Instance) ?? []).Any(id => _arena.Actor(id)?.Alive == true);
    public bool IsLocked(SourceMapNpc definition) => Locked(definition);
    public IReadOnlyList<int> UnlockedBy(int instance) =>
        _prerequisites.TryGetValue(instance, out var list)
            ? list
            : Array.Empty<int>();
    internal void Destroyed(SourceActorState actor, long now)
    {
        if (actor.Info.MapNpc?.Base == true) { FinishBase(now); return; }
        foreach (int instance in actor.Info.MapNpc?.Removes ?? [])
        {
            var target = _nodes.SingleOrDefault(a => a.Info.MapNpc!.Instance == instance);
            if (target?.Alive == true) target.DespawnMapObject(now);
        }
        _arena.Map.RemoveObjects(_nodes.Where(a => !a.Alive).Select(a => a.Info.MapNpc!.Rectangle));
        double draw = _arena.Random(); if (draw < .3) Drop(Pickups[Math.Min(Pickups.Length - 1, (int)(draw / .3 * Pickups.Length))], actor.Position, now);
        Explode(actor, actor.CurrentDamageCredit, now);
        if (actor.Info.MapNpc?.SpiderNest is > 0 && _arena.Map.Id == 1) _mode!.Maya!.OpenNest(actor.Info.MapNpc.SpiderNest, now);
        if (actor.Info.MapNpc?.PveAmbush == true && !_arena.Match!.Finished) _pveAmbush?.Invoke();
    }
    internal void DismantlePveGate(int instance, long now)
    {
        if (_pveAmbush is null) throw new InvalidOperationException("Thiếu controller phụ bản.");
        var gate = _nodes.Single(n => n.Info.MapNpc!.Instance == instance);
        // Dismantling is not a kill: no reward/drop, damage or linked callback.
        _arena.Emit(new HpFact(gate.Id, 0, 0, gate.Id, false));
        gate.DespawnMapObject(now);
        _arena.Map.RemoveObjects(_nodes.Where(a => !a.Alive).Select(a => a.Info.MapNpc!.Rectangle));
    }
    private void Explode(SourceActorState source, ActorLife? credit, long now)
    {
        if (source.Info.MapNpc?.Explosion is not { } blast) return;
        // Chốt tập tiếp xúc trước khi vụ nổ phá vật che; vụ nổ dây chuyền tự chốt tập mới.
        var targets = _arena.Actors.Where(target => target != source && target.Alive && target.Kit.AreaTargetable && SourceBattleMap.Distance(source.Position, target.PositionAt(now)) <= blast.Radius)
            .Where(target => _arena.Map.WallContact(source.Position, target.PositionAt(now), exclude: target.Info.MapNpc is { } npc ? new HashSet<MapRectangle> { npc.Rectangle } : null) is null && SourceGeometry.RectangleContact(source.Position, target.PositionAt(now), _arena.WaterRectangles(now)) is null).OrderBy(target => target.Id).ToArray();
        var owner = credit.HasValue ? _arena.Actor(credit.Value.ObjectId) : null;
        foreach (var target in targets)
        {
            ActorLife award = owner is not null && (target.Info.MapNpc is not null || owner.Camp != target.Camp) ? credit!.Value : source.Life;
            source.Damage(target, blast.Damage, now, "physical", creditOverride: award, allowFriendly: true);
        }
    }
    internal void FinishBase(long now)
    {
        var bases = _nodes.Where(n => n.Info.MapNpc?.Base == true).ToDictionary(n => n.Camp);
        if (!bases.ContainsKey(1) || !bases.ContainsKey(2)) throw new InvalidOperationException("Thiếu căn cứ của một phe.");
        _mode!.Finish(now, bases[1].Hp / bases[1].MaxHp, bases[2].Hp / bases[2].MaxHp);
    }
    private void Drop(int template, MapPoint pos, long now)
    {
        uint id = _arena.NewId(4); _drops[id] = (template, pos); _arena.AddStaticObject(new(id, 0, template, pos, 0, Hp: 1)); _arena.Emit(new ObjectAddedFact(id, 0, template, pos, 0, Hp: 1));
    }
    internal long RepairReadyAt(int actorId) =>
        _repairReady.GetValueOrDefault(actorId);
    internal bool RepairReady(SourceActorState tank, long now) => now >= _repairReady.GetValueOrDefault(tank.Id);
    internal void RepairStarted(SourceActorState tank, long now) => _repairReady[tank.Id] = now + 15000;
    public void Tick(long now)
    {
        foreach (var node in _nodes.ToArray()) if (node.Alive) ((SourceMapObjectKit)node.Kit).MapTick(now);
        foreach (var (id, item) in _drops.ToArray()) foreach (var actor in _arena.Actors.Where(a => a.Info.Summon is null && a.Alive && !a.Stasis).OrderBy(a => a.Id))
        {
            if (SourceBattleMap.Distance(actor.PositionAt(now), item.Position) > 48) continue;
            bool used = true;
            switch (item.Template)
            {
                case 30110: if (actor.BattleLevel >= 20) { used = false; break; } SourceBattleLevels.Grant(actor, 150, now, item.Position); break;
                case 412: if (actor.Hp >= actor.MaxHp) { used = false; break; } actor.RestoreHp(actor.MaxHp * SourceDecimal.Parse(".1"), now); break;
                case 413: actor.Buff(30101, now, duration: -1); if (actor.HasBuff(30101, now)) actor.MapShieldHits = 3; break;
                case 414: foreach (int buff in new[] { 30102, 30108, 30109 }) actor.Buff(buff, now, duration: -1); break;
                case 417: actor.Buff(30105, now, duration: 10000); break;
                case 418: actor.Buff(30106, now, duration: 30000); break;
                case 105: case 106: actor.RemoveBuff(203, now); actor.RemoveBuff(204, now); actor.MapAmmo = (item.Template, 15, null); actor.Buff(item.Template == 105 ? 203 : 204, now, duration: -1); break;
                default: used = false; break;
            }
            if (used) { _drops.Remove(id); _arena.RemoveObject(id, true); break; }
        }
    }
    internal void SetAirDropAt(long now) => _airDropAt = now;
    public void AirDrops(long now)
    {
        if (_arena.Map.Id is 1 or 4 or 12 or 14 or 17 or 21 or 30 or 40 or 34 or 35 or 36 or 50 or 70 or 169 && _script.AirDrops.Count > 0 && now >= _airDropAt)
        {
            var choices = _arena.Map.Id is 12 or 14 or 50 or 169 ? Pickups.Append(30110).ToArray() : Pickups; int template = choices[Math.Min(choices.Length - 1, (int)(_arena.Random() * choices.Length))]; var pos = _script.AirDrops[Math.Min(_script.AirDrops.Count - 1, (int)(_arena.Random() * _script.AirDrops.Count))]; Drop(template, pos, now); _airDropAt += 60000;
        }
    }

}
public sealed class SourceMapObjectKit : SourceBattleKit
{
    private readonly SourceMapObjects _map;
    private readonly SourceMapNpc _definition;
    private Repair? _repair;
    internal bool RepairBusy =>
    _definition.Type == 6 && _repair is not null;
    private long _nextShot;
    private ActorLife? _turretTarget;
    private int _turretHits, _shotSerial;
    private readonly int _shotSkill, _shotInterval, _shotRange, _shotLifetime;
    private sealed record TurretResult(SourceTurretShot Shot) : SourceKitEvent;
    public SourceMapTurretState? TurretState => _definition.Type == 4 ? new(_turretHits, _turretTarget, _nextShot, _shotSerial) : null;
    private sealed record Repair(ActorLife Target, SourceDecimal Amount, long End) : SourceKitEvent;
    private sealed record RepairTick(Repair Repair, int Count) : SourceKitEvent;
    public SourceMapObjectKit(SourceActorState actor, SourceMapObjects map, SourceMapNpc definition) : base(actor)
    {
        _map = map; _definition = definition;
        if (definition.Type == 4)
        {
            var row = Arena.Data.Row("NpcTemplate_table", ("nTemplateId", definition.Template)); _shotSkill = row.Int("nPropsId"); _shotInterval = row.Int("nInterval"); _shotRange = row.Int("iAlertRange");
            _shotLifetime = Arena.Data.Row("SkillTemplate_table", ("nId", _shotSkill)).Int("iLifeTime");
            if (_shotInterval <= 0 || _shotLifetime <= 0) throw new UnresolvedFormulaException("Cấu hình nhịp bắn trụ không hợp lệ.");
        }
    }
    public static bool Ordinary(SourceMapNpc n) => n.Type == 1 && (n.Template is >= 2000 and <= 2041 or >= 3004 and <= 3009 or 5030 or 5031 or 9003) && n.Explosion is null && n.SpiderNest == 0 && !n.Base;
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int>();
    public override bool CcImmune(bool slow) => true;
    public override bool HealingSuppressed => true;
    public override bool ShieldsSuppressed => true;
    public override bool RejectBuff(SourceActorState caster, int template) => !(_definition.Type == 6 && caster == Self && template == 40001);
    public override bool DamageImmune(string school, long now, bool periodic) => _definition.PveGate || _map.Locked(_definition);
    public override SourceDecimal HealthBeforeCommit(SourceDecimal hp, long now) => !Self.Alive ? Self.Hp : hp < Self.Hp && (_definition.PveGate || _map.Locked(_definition)) ? Self.Hp : hp < Self.Hp && Ordinary(_definition) ? SourceDecimal.Max(0, Self.Hp - Self.MaxHp / 4) : hp;
    public override void DeathCommitted(long now) { CancelRepair(now); _map.Destroyed(Self, now); }
    private void CancelRepair(long now)
    {
        var old = _repair; _repair = null; Self.RemoveBuff(40001, now); if (old is not null && Arena.Actor(old.Target.ObjectId) is { } target && target.Life == old.Target) target.RemoveBuff(10, now);
    }
    public void MapTick(long now)
    {
        if (_definition.Type == 4) FireTurret(now);
        if (_definition.Type != 6 || !Self.Alive) return;
        if (_repair is { } previous) { var old = Arena.Actor(previous.Target.ObjectId); if (old?.Alive != true || old.Life != previous.Target) CancelRepair(now); else return; }
        foreach (var tank in Arena.Actors.Where(a => a.Info.Summon is null && a.Alive && !a.Stasis).OrderBy(a => a.Id))
        {
            if (Self.Camp != 0 && Self.Camp != tank.Camp || tank.Hp >= tank.MaxHp || !_map.RepairReady(tank, now)) continue;
            var pos = tank.PositionAt(now); var rect = _definition.Rectangle;
            if (SourceGeometry.RectangleContact(pos, pos, [rect], 59.999) is null) continue;
            double? contact = SourceGeometry.RectangleContact(pos, Self.Position, [rect], 36); var end = SourceGeometry.PointAt(pos, Self.Position, Math.Max(0, (contact ?? 0) - .0001));
            if (Arena.Map.WallContact(pos, end, 35.999) is not null || SourceGeometry.RectangleContact(pos, end, Arena.WaterRectangles(now), 35.999) is not null) continue;
            var repair = _repair = new(tank.Life, tank.MaxHp * SourceDecimal.Parse(".04"), now + 5000); _map.RepairStarted(tank, now);
            Self.Buff(40001, now, duration: 5000); Self.Buff(10, now, tank, duration: 5000); Self.Buff(11, now, tank, duration: 15000);
            for (int i = 1; i <= 5; i++) Arena.Schedule(now + i * 1000, new KitTickEvent(Self.Id, new RepairTick(repair, i))); break;
        }
    }
    private void FireTurret(long now)
    {
        if (!Self.Alive || now < _nextShot) return;
        var target = Arena.Actors.Where(a => a.Camp is 1 or 2 && a.Camp != Self.Camp && a.Info.MapNpc is null && a.Alive && !a.Untargetable)
            .Where(a => { var types = Arena.Controls.Types(a.ControlState(), now); return !types.Contains(26) || types.Contains(32); })
            .Select(a => (Actor: a, Position: a.PositionAt(now), Distance: SourceBattleMap.Distance(Self.Position, a.PositionAt(now))))
            .Where(v => v.Distance > 0 && v.Distance <= _shotRange && SourceGeometry.RectangleContact(Self.Position, v.Position, Arena.WaterRectangles(now)) is null)
            .OrderBy(v => v.Distance).ThenBy(v => v.Actor.Id).FirstOrDefault();
        if (target.Actor is null) return;
        if (_turretTarget != target.Actor.Life) { _turretTarget = target.Actor.Life; _turretHits = 0; }
        _nextShot = now + _shotInterval; var shot = new SourceTurretShot(++_shotSerial);
        var raw = Self.BaseStat("iAttack") * (_turretHits >= 5 ? SourceDecimal.Parse("1.2") : 1);
        var flight = Arena.Shoot(Self, _shotSkill, Self.Position, target.Position, raw, "physical", basic: true, throughWalls: true, target: _shotSkill == 301 ? target.Actor : null, speedMultiplier: Arena.MapTurretProjectileSpeedMultiplier);
        long resultAt = now + _shotLifetime;
        if (flight is not null)
        {
            flight.TurretShot = shot;
            // Free shots preserve range by deriving lifetime from speed. Resolve
            // a miss only after that longer flight; homing keeps its existing
            // chase/lifetime refresh in FlightStep without a new timeout rule.
            if (Arena.MapTurretProjectileSpeedMultiplier != 1 && !flight.Path.Target.HasValue)
                resultAt = Math.Max(resultAt, flight.Path.Finish);
        }
        Arena.Schedule(resultAt, new KitTickEvent(Self.Id, new TurretResult(shot)));
    }
    internal static bool MissileTargetPresent(SourceActorState target, long now)
    {
        if (!target.Alive || target.Stasis || target.Hidden && target.Immune) return false;
        return !target.Untargetable || target.Arena.Controls.Types(target.ControlState(), now).Contains(26);
    }
    public override bool ProjectileTargetable(SourceFlight flight, SourceActorState target, long now)
    {
        if (_definition.Type != 4) return base.ProjectileTargetable(flight, target, now);
        if (target.Info.MapNpc is not null) return false;
        return flight.Path.Target.HasValue && flight.Path.Template == 301 ? MissileTargetPresent(target, now) : base.ProjectileTargetable(flight, target, now);
    }
    public override bool FlightStep(SourceFlight flight, long now)
    {
        if (_definition.Type == 4 && flight.Path.Target is { } life && flight.Path.Template == 301)
        {
            var target = Arena.Actor(life.ObjectId);
            if (target is null || target.Life != life || !MissileTargetPresent(target, now)) { Arena.EndFlight(flight.Id, false); return true; }
            flight.Path = flight.Path with { Finish = now + 480 };
        }
        return false;
    }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now) { }
    public override void Event(SourceKitEvent value, long now)
    {
        if (value is TurretResult result)
        {
            if (Self.Alive && result.Shot.Serial == _shotSerial && !result.Shot.Hit)
            {
                if (Arena.Flights.Any(f => f.Owner == Self && f.Path.Target.HasValue && f.Path.Template == 301 && f.TurretShot == result.Shot)) Arena.Schedule(now + 480, new KitTickEvent(Self.Id, result));
                else _turretHits = 0;
            }
            return;
        }
        if (value is not RepairTick tick || tick.Repair != _repair) return;
        var target = Arena.Actor(tick.Repair.Target.ObjectId);
        if (!Self.Alive || target?.Alive != true || target.Life != tick.Repair.Target) { CancelRepair(now); return; }
        target.RestoreHp(tick.Repair.Amount, now); if (tick.Count == 5) CancelRepair(now);
    }
    public override bool Piercing(SourceFlight flight) => false;
    public override void Hit(SourceFlight flight, SourceActorState target, long now)
    {
        Self.Damage(target, flight.Raw, now, flight.School, basic: flight.Basic, sourceLife: flight.SourceLife, attackKey: flight.AttackKey, attackerAttack: flight.AttackerAttack);
        if (_definition.Type != 4 || flight.TurretShot is not { } shot) return;
        shot.Hit = true;
        if (Self.Alive && shot.Serial == _shotSerial)
        {
            if (_turretTarget != target.Life) { _turretTarget = target.Life; _turretHits = 0; }
            _turretHits = Math.Min(5, _turretHits + 1);
        }
    }
}
