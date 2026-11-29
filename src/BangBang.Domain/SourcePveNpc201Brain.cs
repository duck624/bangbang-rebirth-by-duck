namespace BangBang.Domain;

public sealed record SourcePveNpc201BrainState(long NoticeAt, long PlanAt, long MemoryUntil,
    ActorLife? Target, MapPoint? LastSeen, MapPoint? Goal, bool Patrolling, int Maneuvers, int RoutePoint);

/// <summary>M43 pve_tactics + pve_movement cho bốn NPC mặt đất map201.
/// Không gọi Arena.Advance hoặc đọc vị trí ẩn để lập lệnh.</summary>
public sealed class SourcePveNpc201Brain
{
    private readonly SourceActorState _self;
    private readonly SourceBattleArena _arena;
    private readonly SourcePveNpc201Kit _kit;
    private readonly SourceNpcNavigation _nav;
    private readonly SourcePveNpcWalker _walker;
    private readonly SourcePveDefinition _definition;
    private readonly Queue<MapPoint> _route = [];
    private long _notice, _plan, _memory;
    private int _generation, _maneuvers, _point;
    private int? _previous;
    private ActorLife? _target;
    private MapPoint? _lastSeen, _goal, _patrolPathGoal;
    private bool _patrolling;
    public SourcePveNpc201BrainState State => new(_notice, _plan, _memory, _target, _lastSeen, _goal, _patrolling, _maneuvers, _point);
    public SourcePveNpc201Brain(SourceActorState self, SourceNpcNavigation navigation)
    {
        _self = self; _arena = self.Arena; _kit = self.Kit as SourcePveNpc201Kit ?? throw new ArgumentException("Thiếu vũ khí NPC map201.");
        _definition = _arena.Map.Script?.Pve ?? throw new ArgumentException("Thiếu tuyến NPC phụ bản.");
        _nav = navigation; _walker = new(_arena.Map, navigation); _point = _kit.Definition.Point; _generation = self.Generation;
    }
    private static double Distance(MapPoint a, MapPoint b) => SourceBattleMap.Distance(a, b);
    private bool Visible(SourceActorState target, long now) => target.Info.MapNpc is null && target.Info.PveNpc?.Hostage != true &&
        Distance(_self.PositionAt(now), target.PositionAt(now)) <= 600 && _arena.Observable(_self, target, now);
    private bool Line(MapPoint start, MapPoint end, long now) => _arena.Map.WallContact(start, end) is null &&
        SourceGeometry.RectangleContact(start, end, _arena.WaterRectangles(now)) is null;
    public void Tick(long now)
    {
        if (_arena.Match?.Finished == true || !_self.Alive || _self.Stasis) return;
        if (_generation != _self.Generation)
        { _generation = _self.Generation; _notice = _plan = _memory = 0; _maneuvers = 0; _target = null; _lastSeen = null; _walker.Reset(); }
        if (now >= _notice)
        {
            _notice = now + 200;
            var pos = _self.PositionAt(now);
            var choices = _arena.Actors.Where(a => Visible(a, now)).ToArray();
            var nearest = choices.OrderBy(a => Distance(pos, a.PositionAt(now))).ThenBy(a => a.Id).FirstOrDefault();
            var prior = choices.FirstOrDefault(a => a.Life == _target);
            var target = prior is not null && nearest is not null && Distance(pos, prior.PositionAt(now)) <= Distance(pos, nearest.PositionAt(now)) + 96 ? prior : nearest;
            if (target is not null)
            {
                bool changed = _target != target.Life;
                _target = target.Life; _lastSeen = target.PositionAt(now); _memory = now + 1800;
                if (!Moving(now) && (changed || now >= _plan))
                {
                    _maneuvers++;
                    SetGoal(ChooseGoal(_lastSeen.Value, now, _self.Cooldowns[0] > now + 200 && _maneuvers % 3 != 0));
                    _plan = now + 800;
                }
                if (Distance(pos, _lastSeen.Value) <= _kit.FireRange && Line(pos, _lastSeen.Value, now))
                    _arena.PerformPveNpcCast(_self, () => _kit.Cast(0, pos, _lastSeen.Value, target.Id, now));
            }
            else
            {
                var remembered = _target.HasValue ? _arena.Actor(_target.Value.ObjectId) : null;
                if (remembered?.Alive == true && remembered.Life == _target && now < _memory && _lastSeen.HasValue)
                {
                    if (!Moving(now) && now >= _plan) { SetGoal(_lastSeen.Value); _plan = now + 800; }
                }
                else { _target = null; _memory = 0; _plan = now; _goal = PatrolGoal(now); }
            }
        }
        if (_arena.Match?.Finished != true) Move(now);
    }
    private bool Moving(long now) => _self.Motion is { } m && m.End > now;
    private void SetGoal(MapPoint goal)
    { if (!_goal.HasValue || Distance(goal, _goal.Value) >= 24) _walker.ClearPathAndRepath(); _goal = goal; _patrolling = false; }
    private MapPoint ChooseGoal(MapPoint target, long now, bool strafe)
    {
        var pos = _self.PositionAt(now); double radius = _kit.FireRange; bool melee = radius <= 180;
        double ideal = melee ? Math.Max(48, radius * .65) : Math.Min(360, Math.Max(144, radius * .66));
        double distance = Distance(pos, target), dx = target.X - pos.X, dy = target.Y - pos.Y, length = Math.Max(1, Distance(pos, target));
        int side = _self.Id % 2 != 0 ? 1 : -1;
        var friends = _arena.Actors.Where(a => a != _self && a.Alive && a.Camp == _self.Camp && a.Info.MapNpc is null)
            .Select(a => a.PositionAt(now)).Where(p => Distance(pos, p) < 240).OrderBy(p => Distance(pos, p)).Take(8).ToArray();
        var choices = new List<MapPoint> { pos }; var water = _arena.WaterRectangles(now);
        foreach (int step in new[] { 48, 96 }) foreach (var d in SourceNpcNavigation.Directions)
        {
            var p = new MapPoint(Math.Round(pos.X + d.X * step, MidpointRounding.ToEven), Math.Round(pos.Y + d.Y * step, MidpointRounding.ToEven));
            if (_arena.Map.WalkEnd(pos, p, water) == p) choices.Add(p);
        }
        double Score(MapPoint p)
        {
            double gap = Distance(p, target), spacing = Math.Abs(gap - ideal);
            if (melee && gap <= radius) spacing *= .35;
            double lateral = ((p.Y - pos.Y) * dx - (p.X - pos.X) * dy) / length;
            return spacing + (Line(p, target, now) ? 0 : 300) + friends.Sum(f => Math.Max(0, 84 - Distance(p, f)) * 2) + Distance(pos, p) * .07 +
                (strafe && !melee && distance <= radius ? -Math.Min(24, Math.Max(0, side * lateral) * .35) : 0);
        }
        MapPoint Best(IEnumerable<MapPoint> points, Func<MapPoint, double> score) => points.OrderBy(score).ThenBy(p => Distance(pos, p)).ThenBy(p => p.X).ThenBy(p => p.Y).First();
        var goal = Best(choices, Score);
        if (!Line(pos, target, now))
        {
            var clear = choices.Where(p => Line(p, target, now)).ToArray(); if (clear.Length != 0) return Best(clear, Score);
            double limit = Math.Min(576, Math.Max(radius * 1.15, distance + 24));
            var probes = choices.Where(p => p != pos && Distance(p, target) <= limit).ToArray();
            double Probe(MapPoint p)
            {
                double lateral = ((p.Y - pos.Y) * dx - (p.X - pos.X) * dy) / length;
                return Math.Abs(Distance(p, target) - ideal) * .2 + friends.Sum(f => Math.Max(0, 84 - Distance(p, f)) * 2) - Math.Abs(lateral) - (side * lateral > 0 ? 16 : 0);
            }
            if (probes.Length != 0) return Best(probes, Probe);
        }
        if (Score(goal) < Score(pos) - 2) return goal;
        return distance > radius * .9 ? target : pos;
    }
    private MapPoint AdvanceRoute(long now)
    {
        var pos = _self.PositionAt(now);
        if (_route.Count == 0)
        {
            var graph = _definition.Routes.Single(r => r.Id == 1);
            var node = graph.Points.FirstOrDefault(p => p.Id == _point); if (node is null || node.Next.Count == 0) return pos;
            var options = node.Next.Where(p => p != _previous).ToArray(); if (options.Length == 0) options = node.Next.ToArray();
            int next = options[Math.Min(options.Length - 1, (int)(_arena.Random() * options.Length))];
            var edge = _definition.Paths.First(e => e.From == _point && e.To == next || e.To == _point && e.From == next);
            foreach (var p in (edge.From == _point ? edge.Points : edge.Points.Reverse()).Where(_arena.Map.CanWalkTo)) _route.Enqueue(p);
            _previous = _point; _point = next;
        }
        while (_route.TryPeek(out var p) && Distance(pos, p) < 24) _route.Dequeue();
        return _route.TryPeek(out var goal) ? goal : pos;
    }
    private MapPoint PatrolGoal(long now)
    {
        _patrolling = true; var pos = _self.PositionAt(now);
        if (Moving(now) || _self.Blocked("move", now) || _self.Speed(now) <= 0) return _goal ?? pos;
        var visited = new HashSet<(int?, int)>();
        while (true)
        {
            if (_route.Count == 0 && !visited.Add((_previous, _point))) return pos;
            var goal = AdvanceRoute(now); if (_route.Count == 0) continue;
            var cell = _nav.Nearest(goal); if (!cell.HasValue) return pos;
            if (Distance(pos, cell.Value) >= 20) return cell.Value;
            _route.Dequeue();
        }
    }
    private void Move(long now)
    {
        if (!_goal.HasValue || !_self.Alive) return;
        if (!_patrolling) _patrolPathGoal = null;
        if (_patrolling && !Moving(now) && !_self.Blocked("move", now) && _self.Speed(now) > 0)
        {
            _goal = PatrolGoal(now);
            if (_patrolPathGoal != _goal) { _walker.ClearPathAndRepath(); _patrolPathGoal = _goal; }
        }
        var friends = _arena.Actors.Where(a => a != _self && a.Alive && a.Camp == _self.Camp && a.Info.MapNpc is null).Select(a => a.PositionAt(now)).ToArray();
        var pos = _self.PositionAt(now);
        var decision = _walker.Next(new(_self.Generation, now, pos, _goal.Value, Alive: _self.Alive,
            CanMove: !_self.Blocked("move", now) && _self.Speed(now) > 0, MotionActive: Moving(now), Allies: friends, Water: _arena.WaterRectangles(now)));
        if (decision.Kind == SourcePvpBotWalkKind.Stop)
        { if (_self.Motion is { Kind: 0 }) _self.StopAt(pos, now); }
        else if (decision.Kind == SourcePvpBotWalkKind.Move)
        { int speed = _self.Speed(now); _self.Position = pos; _self.Motion = SourceMotion.Create(pos, decision.Destination, speed, now, 0); _arena.Emit(new PositionFact(_self.Id, pos, speed, 0, decision.Direction)); }
    }
}
