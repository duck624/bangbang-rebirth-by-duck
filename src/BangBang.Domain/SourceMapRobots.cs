namespace BangBang.Domain;

/// <summary>robo_actions / base_mode.BaseRobot. NPC brains never inspect hidden enemy positions.</summary>
public sealed class SourceRobotKit : SourceBattleKit
{
    private readonly SourceRobotDefinition _definition;
    private readonly Queue<MapPoint> _route = [];
    private int _point;
    private int? _previous;
    private readonly List<MapPoint> _path = [];
    private long _noticeAt, _repathAt, _avoidUntil, _avoidRepathAt;
    private MapPoint? _goal;
    private int _brainGeneration = -1;
    private List<Observation> _observations = [];
    private sealed record Observation(int Id, int Generation, MapPoint Position, MapPoint Velocity, long At);
    private sealed record Heal(int Generation) : SourceKitEvent;
    public bool Activated { get; private set; }
    private int ShotSkill => _definition.Role == SourceRobotRole.Chief ? 1000041 : 1000006;
    private string ShotSchool => _definition.Role == SourceRobotRole.Chief ? "physical" : "energy";
    private sealed record Shot(int Generation, MapPoint Aim) : SourceKitEvent;
    public SourceRobotKit(SourceActorState self, SourceRobotDefinition definition) : base(self) { _definition = definition; _point = definition.Point; }
    public override IReadOnlyDictionary<int, int> Slots { get; } = new Dictionary<int, int> { { 0, 1000006 } };
    public override bool MovableSummon => true;
    public override ObjectAddedFact? NpcSnapshot(long now) => new((uint)Self.Id, 0, _definition.Template, Self.PositionAt(now), Self.Camp, Hp: (int)Self.Hp.CeilingInt64(), MaxHp: (int)Self.MaxHp.CeilingInt64());
    public override IReadOnlyList<BattleFactEnvelope> Presentation(long now) => Self.Alive && Self.Motion is { } m && m.End > now ? [new(new PositionFact(Self.Id, m.Start, Self.Speed(now), 0, Direction(m.Start, m.Destination)))] : [];
    public override bool Respawn(ActorLife life, long now)
    {
        if (_definition.Base || _definition.Role == SourceRobotRole.Spider || Self.Alive || Self.Life != life) return true;
        Self.RestoreObjective(now); _point = _definition.Point; _previous = null; _route.Clear(); Self.Cooldowns[0] = now; Arena.Emit(NpcSnapshot(now)!); if (_definition.Role == SourceRobotRole.Mascot) { Self.Cooldowns.Clear(); Spawn(now); }
        return true;
    }
    public override void Spawn(long now)
    { if (_definition.Role == SourceRobotRole.Mascot) { Self.Buff(Self.Camp == 1 ? 249 : 250, now, duration: -1); Arena.Schedule(now + 10000, new KitTickEvent(Self.Id, new Heal(Self.Generation))); } }
    internal void Activate(MapPoint position, long now)
    { Activated = true; Self.Position = position; Self.SetSummonHealth(Self.MaxHp); Arena.Emit(NpcSnapshot(now)!); }
    public override void Cast(int slot, MapPoint start, MapPoint dest, int target, long now)
    {
        if (_definition.Role == SourceRobotRole.Mascot) return;
        if (_definition.Role == SourceRobotRole.Spider) { SpiderAttack(slot, start, target, now); return; }
        if (slot != 0 || !Self.Alive || Self.Blocked("attack", now) || Self.Cooldowns[0] > now || start == dest) return;
        Self.Cooldowns[0] = now + (_definition.Base ? 2400 : _definition.Role == SourceRobotRole.Chief ? 4000 : 2250);
        if (!_definition.Base)
        {
            Arena.Shoot(Self, ShotSkill, start, dest, 100, ShotSchool, basic: true);
            foreach (int delay in new[] { 300, 600 }) Arena.Schedule(now + delay, new KitTickEvent(Self.Id, new Shot(Self.Generation, dest)));
            return;
        }
        int duration = Math.Max(1, (int)Math.Round(SourceBattleMap.Distance(start, dest) * 1000 / 217, MidpointRounding.ToEven));
        var end = new MapPoint(Math.Round(dest.X, MidpointRounding.ToEven), Math.Round(dest.Y, MidpointRounding.ToEven));
        var flight = Arena.RegisterSourceFlight(Self, new(1000165, start, end, now, now + duration, 217, now, start), SourceDecimal.Parse("730.8"), "physical", SourceDecimal.Parse("730.8"), basic: true);
        flight.AttackKey = $"{Self.Id}:{Self.Generation}:1000165:{flight.Id}";
    }
    private void SpiderAttack(int slot, MapPoint start, int target, long now)
    {
        var tank = Arena.Actor(target); if (slot != 0 || !Self.Alive || Self.Blocked("attack", now) || tank is null || tank.Info.Summon is not null || !tank.Alive || tank.Untargetable || SourceBattleMap.Distance(start, tank.PositionAt(now)) > 100) return;
        var types = Arena.Controls.Types(tank.ControlState(), now); if (types.Contains(26) && !types.Contains(32) || !Clear(start, tank.PositionAt(now), now)) return;
        var targets = Arena.Actors.Where(a => a.Info.Summon is null && a.Alive && a.Kit.AreaTargetable && SourceBattleMap.Distance(start, a.PositionAt(now)) <= 144 && Clear(start, a.PositionAt(now), now)).ToArray();
        Self.StopAt(start, now); foreach (var a in targets) { Self.Damage(a, 500, now); if (Arena.Match?.Finished == true) return; }
        Self.CommitExternalHealth(0, now, Self.Id);
    }
    private bool Clear(MapPoint from, MapPoint to, long now) => Arena.Map.WallContact(from, to) is null && SourceGeometry.RectangleContact(from, to, Arena.WaterRectangles(now)) is null;
    public override void Event(SourceKitEvent e, long now)
    {
        if (e is Heal heal)
        {
            if (heal.Generation != Self.Generation || !Self.Alive || Arena.Match?.Finished == true) return;
            Arena.Schedule(now + 10000, new KitTickEvent(Self.Id, new Heal(Self.Generation))); if (Self.Blocked("skill", now) || Self.Sealed(1, now)) return;
            var pos = Self.PositionAt(now); foreach (var a in Arena.Actors.Where(a => a.Info.Summon is null && a.Camp == Self.Camp && a.Alive && a.Kit.AreaTargetable && a.Hp < a.MaxHp && SourceBattleMap.Distance(pos, a.PositionAt(now)) <= 216 && Clear(pos, a.PositionAt(now), now)))
            { a.RestoreHp(300 + a.MaxHp * SourceDecimal.Parse(".05"), now); Arena.Emit(new SkillFact(Self.Id, 1000058, pos, a.PositionAt(now), a.Id)); }
            return;
        }
        if (e is Shot s && s.Generation == Self.Generation && Self.Alive && !Self.Blocked("attack", now)) { var start = Self.PositionAt(now); if (start != s.Aim) Arena.Shoot(Self, ShotSkill, start, s.Aim, 100, ShotSchool, basic: true); }
    }
    public override bool Piercing(SourceFlight f) => false;
    public override void Hit(SourceFlight f, SourceActorState target, long now) => Self.Damage(target, f.Raw, now, f.School, basic: f.Basic, sourceLife: f.SourceLife, attackKey: f.AttackKey, attackerAttack: f.AttackerAttack);
    public override bool FlightStep(SourceFlight f, long now)
    {
        if (!_definition.Base) return false; var p = f.Path;
        var start = SourceGeometry.PointAt(p.Start, p.Destination, (double)(p.Previous - p.Begin) / (p.Finish - p.Begin)); var end = SourceGeometry.PointAt(p.Start, p.Destination, Math.Min(1, (double)(now - p.Begin) / (p.Finish - p.Begin)));
        var targets = Arena.Actors.Where(a => a.Alive && a.Camp != Self.Camp && !a.Untargetable).ToArray();
        var contacts = targets.Select(a => (Actor: a, At: SourceProjectileRules.ActorContact(start, end, a.ProjectileView(p.Previous, now)))).Where(c => c.At.HasValue).OrderBy(c => c.At).ThenBy(c => c.Actor.Id).ToArray();
        double? wall = Arena.Map.WallContact(start, end); var hit = contacts.FirstOrDefault(); bool contact = hit.Actor is not null && (wall is null || hit.At <= wall);
        if (contact && BlockedProjectile(hit.Actor!, f, now)) { Arena.EndFlight(f.Id, false); return true; }
        if (contact || wall is not null || now >= p.Finish)
        {
            var pos = SourceGeometry.PointAt(start, end, contact ? hit.At!.Value : wall ?? 1);
            foreach (var a in targets)
            {
                if (!a.Kit.AreaTargetable || SourceBattleMap.Distance(pos, a.PositionAt(now)) > 90) continue;
                if (Arena.Map.WallContact(pos, a.PositionAt(now), exclude: a.Info.MapNpc is { } n ? new HashSet<MapRectangle> { n.Rectangle } : null) is not null || SourceGeometry.RectangleContact(pos, a.PositionAt(now), Arena.WaterRectangles(now)) is not null) continue;
                var raw = f.Raw * (a.Info.MapNpc is { } d && (d.Base || d.Type == 4) ? SourceDecimal.Parse("1.5") : 1);
                Self.Damage(a, raw, now, "physical", basic: true, sourceLife: f.SourceLife, attackKey: f.AttackKey, attackerAttack: f.Raw);
            }
            Arena.EndFlight(f.Id, true); return true;
        }
        f.Path = p with { Previous = now }; Arena.Schedule(Math.Min(now + 20, p.Finish), new ProjectileTickEvent(f.Id)); return true;
    }
    private static bool BlockedProjectile(SourceActorState a, SourceFlight f, long now)
    {
        if (a.Kit.AvoidProjectile(f, now) || a.Kit.TryReflectProjectile(f, now)) return true;
        if (a.HasBuff(351401, now)) { a.Kit.Reflect(f, now); return true; }
        return new[] { 323401, 382121, 334212, 341401, 318402 }.Any(t => a.HasBuff(t, now));
    }
    private bool Visible(SourceActorState a, long now)
    {
        bool turret = Arena.Map.Id is 1 or 9 or 10 or 12 or 14 or 17 or 21 or 35 or 36 or 37 or 50 or 70 or 169 or 170 && a.Info.MapNpc?.Type == 4 || Arena.Map.Id is 12 or 14 or 50 or 169 && a.Info.MapNpc?.Base == true;
        if (Arena.Map.Id == 35 && a.Info.MapNpc is not null) return false;
        if (_definition.Base && a.Info.Summon is not null && a.Info.Robot?.Base != true && !turret) return false;
        if (a.Info.MapNpc is not null && !turret) return false;
        if (turret && ((SourcePkController)Arena.Match!).Objects!.Locked(a.Info.MapNpc!)) return false;
        if (_definition.Role == SourceRobotRole.Spider && a.Info.Summon is not null) return false;
        if (!a.Alive || a.Camp == Self.Camp || a.Untargetable) return false;
        var types = Arena.Controls.Types(a.ControlState(), now); if (types.Contains(26) && !types.Contains(32)) return false;
        var start = Self.PositionAt(now); var dest = a.PositionAt(now);
        return SourceMayaController.Visible(Arena, Self, a, now) && SourceBattleMap.Distance(start, dest) <= (_definition.Base ? 650 : 600) && Arena.Map.WallContact(start, dest, exclude: turret ? new HashSet<MapRectangle> { a.Info.MapNpc!.Rectangle } : null) is null;
    }
    private void Observe(long now)
    {
        var old = _observations.ToDictionary(o => o.Id); _observations = [];
        foreach (var a in Arena.Actors.Where(a => Visible(a, now)))
        {
            var pos = a.PositionAt(now); var velocity = new MapPoint(0, 0);
            if (old.TryGetValue(a.Id, out var previous) && previous.Generation == a.Generation) { double dt = Math.Max(1, now - previous.At) / 1000d; velocity = new(Math.Clamp((pos.X - previous.Position.X) / dt, -400, 400), Math.Clamp((pos.Y - previous.Position.Y) / dt, -400, 400)); }
            _observations.Add(new(a.Id, a.Generation, pos, velocity, now));
        }
    }
    private void Decide(long now, SourceNpcRandom rng)
    {
        var pos = Self.PositionAt(now); var target = _observations.Where(o => _definition.Role != SourceRobotRole.Mascot && SourceBattleMap.Distance(pos, o.Position) <= (_definition.Base ? 650 : 600)).MinBy(o => SourceBattleMap.Distance(pos, o.Position));
        if (target is not null)
        {
            double distance = SourceBattleMap.Distance(pos, target.Position); int reach = (int)Self.BaseStat("nFireRange").TruncateInt64(); _goal = _definition.Base || distance <= reach - 60 ? pos : target.Position;
            if (distance <= reach)
            {
                // Source samples aim even when the native performer later rejects a cooldown.
                double travel = Math.Min(.65, distance / 850), lead = .5 + rng.Next() * .45, error = rng.Gauss(8 + distance * .025), angle = Math.Atan2(target.Position.Y - pos.Y, target.Position.X - pos.X);
                var aim = Arena.Map.Clamp(new(target.Position.X + target.Velocity.X * travel * lead - Math.Sin(angle) * error, target.Position.Y + target.Velocity.Y * travel * lead + Math.Cos(angle) * error));
                if (!Self.Sealed(0, now) && Self.Cooldowns[0] <= now) { Arena.PerformNpcCast(Self, () => Cast(0, pos, aim, target.Id, now)); }
            }
            return;
        }
        if (_route.Count == 0)
        {
            var node = _definition.Logic.SingleOrDefault(n => n.Id == _point); if (node is null || node.Next.Count == 0) { _goal = pos; return; }
            var options = node.Next.Where(i => i != _previous).ToArray(); if (options.Length == 0) options = node.Next.ToArray(); int next = options[rng.Index(options.Length)];
            var edge = _definition.Paths.First(e => e.From == _point && e.To == next || e.To == _point && e.From == next);
            foreach (var p in edge.From == _point ? edge.Points : edge.Points.Reverse()) _route.Enqueue(p); _previous = _point; _point = next;
        }
        while (_route.TryPeek(out var point) && SourceBattleMap.Distance(pos, point) < 24) _route.Dequeue(); if (_route.TryPeek(out var goal)) _goal = goal;
    }
    public void Tick(long now, SourceNpcNavigation nav, SourceNpcRandom rng)
    {
        if (!Self.Alive) return;
        if (_brainGeneration < 0) { _brainGeneration = Self.Generation; _noticeAt = now + rng.Int(180, 350); }
        else if (_brainGeneration != Self.Generation) { _brainGeneration = Self.Generation; _noticeAt = now + 250; _observations = []; _path.Clear(); _goal = null; _repathAt = _avoidUntil = _avoidRepathAt = 0; }
        if (now >= _noticeAt) { Decide(now, rng); Observe(now); _noticeAt = now + rng.Int(180, 350); }
        if (_goal.HasValue) Walk(_goal.Value, now, nav);
    }
    private static int Direction(MapPoint a, MapPoint b) => Array.FindIndex(SourceNpcNavigation.Directions, d => Math.Sign(b.X - a.X) == d.X && Math.Sign(b.Y - a.Y) == d.Y);
    private void Stop(long now) { if (Self.Motion is { Kind: 0 }) Self.StopAt(Self.PositionAt(now), now); }
    private void Walk(MapPoint goal, long now, SourceNpcNavigation nav)
    {
        if (Self.Blocked("move", now) || Self.Speed(now) <= 0 || Self.Motion is { } m && m.End > now) return; var pos = Self.PositionAt(now);
        if (SourceBattleMap.Distance(pos, goal) < 20) { Stop(now); return; }
        var friends = Arena.Actors.Where(a => a != Self && a.Camp == Self.Camp && a.Alive && a.Info.MapNpc is null && a.Info.Objective is null).Select(a => a.PositionAt(now)).ToArray(); var nearby = friends.Where(p => SourceBattleMap.Distance(pos, p) < 240).ToArray();
        if (now >= _repathAt) { _path.Clear(); _path.AddRange(nav.Path(pos, goal, now < _avoidUntil ? nearby : [])); _repathAt = now + 1000; }
        while (_path.Count > 0 && SourceBattleMap.Distance(pos, _path[0]) < 18) _path.RemoveAt(0); if (_path.Count == 0) return;
        (MapPoint Point, int Direction)? Step(MapPoint waypoint) => SourceNpcNavigation.Directions.Select((d, i) => (Point: new MapPoint(pos.X + d.X * 24, pos.Y + d.Y * 24), Direction: i)).OrderBy(p => SourceBattleMap.Distance(p.Point, waypoint)).ThenBy(p => p.Direction).Where(p => SourceBattleMap.Distance(p.Point, waypoint) < SourceBattleMap.Distance(pos, waypoint) && Arena.Map.WalkEnd(pos, p.Point, Arena.WaterRectangles(now)) == p.Point).Cast<(MapPoint Point, int Direction)?>().FirstOrDefault();
        var step = Step(_path[0]); if (step is null && _path.Count > 1 && SourceBattleMap.Distance(pos, _path[0]) < 24) { step = Step(_path[1]); if (step.HasValue) _path.RemoveAt(0); }
        if (step is null) { _path.Clear(); _repathAt = now + 500; Stop(now); return; }
        if (friends.Any(p => SourceBattleMap.Distance(step.Value.Point, p) < 64 && SourceBattleMap.Distance(step.Value.Point, p) < SourceBattleMap.Distance(pos, p) - 1))
        { _avoidUntil = now + 2000; if (now >= _avoidRepathAt) { _path.Clear(); _path.AddRange(nav.Path(pos, goal, nearby)); _repathAt = _avoidRepathAt = now + 1000; } Stop(now); return; }
        int speed = Self.Speed(now); Self.Position = pos; Self.Motion = SourceMotion.Create(pos, step.Value.Point, speed, now, 0); Arena.Emit(new PositionFact(Self.Id, pos, speed, 0, step.Value.Direction));
    }
}
public sealed class SourceNpcRandom(Func<double> random)
{
    private double? _gauss;
    public double Next() => random();
    public int Index(int count) => Math.Min(count - 1, (int)(Next() * count));
    public int Int(int min, int max) => min + Index(max - min + 1);
    public double Gauss(double sigma)
    {
        double z; if (_gauss.HasValue) { z = _gauss.Value; _gauss = null; } else { double angle = Next() * Math.Tau, r = Math.Sqrt(-2 * Math.Log(1 - Next())); z = Math.Cos(angle) * r; _gauss = Math.Sin(angle) * r; }
        return z * sigma;
    }
}
