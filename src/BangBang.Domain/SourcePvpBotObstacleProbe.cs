namespace BangBang.Domain;

// Resolver phải chụp từ actor hiện tại trong arena.
// Không dùng lại trạng thái sống/generation từ bản quan sát cũ.
public sealed record SourcePvpBotObstacleState(
    ActorLife Life,
    int Camp,
    bool Alive,
    SourceMapNpc Definition);

/// <summary>
/// bot_obstacles.note_blockage và _without trong phạm vi Robo.
///
/// Chỉ kiểm chứng vật cản đã quan sát tại một lần walker báo kẹt.
/// Bản đồ giả định chỉ dùng thử bước đi, tuyệt đối không áp dụng lên actor.
/// </summary>
public sealed class SourcePvpBotObstacleProbe
{
    private readonly SourceBattleMap _map;
    private IReadOnlyList<MapRectangle> _movementWalls;

    // Tối đa 16 bản đồ giả định, loại bản được tạo sớm nhất.
    // Giữ các rectangle trùng nhau vì số lượng bản sao có ý nghĩa.
    private readonly List<(
        MapRectangle[] Removed,
        SourceBattleMap Probe)> _cache = [];

    public SourcePvpBotObstacleProbe(SourceBattleMap map)
    {
        ArgumentNullException.ThrowIfNull(map);

        SourcePvpBotMapScope.Require(map);

        _map = map;
        _movementWalls = map.MovementWalls;
    }

    public void Reset()
    {
        _cache.Clear();
        _movementWalls = _map.MovementWalls;
    }

    public SourcePvpBotRouteBlockerHint? Find(
        SourcePvpBotSkillSelf self,
        SourcePvpBotWalkDecision walk,
        IReadOnlyList<SourcePvpBotTargetObservation> observations,
        Func<int, SourcePvpBotObstacleState?> resolve,
        IReadOnlyList<MapRectangle>? water = null)
    {
        ArgumentNullException.ThrowIfNull(observations);
        ArgumentNullException.ThrowIfNull(resolve);

        if (!SourcePvpBotTankRegistry.Supports(self.TankId))
        {
            throw new NotSupportedException(
                "Bộ kiểm chứng vật cản chỉ dùng cho tank bot đã mở chính sách AI legacy.");
        }

        Finite(self.Position);

        // Không suy ra vật cản chỉ vì nhìn thấy scenery.
        // Chỉ xử lý quyết định đứng/dừng có báo điểm kẹt.
        if (walk.BlockedAt is not { } waypoint ||
            walk.Kind is not (
                SourcePvpBotWalkKind.None or
                SourcePvpBotWalkKind.Stop) ||
            walk.Start != self.Position)
        {
            return null;
        }

        Finite(waypoint);
        water ??= Array.Empty<MapRectangle>();

        var observed = new List<(
            SourcePvpBotTargetObservation Row,
            SourcePvpBotObstacleState Live)>();

        foreach (var row in observations)
        {
            if (!row.Barrier)
                continue;

            Finite(row.Position);

            var live = resolve(row.Id);

            if (live is null ||
                !live.Alive ||
                live.Life != new ActorLife(row.Id, row.Generation) ||
                live.Camp == self.Camp ||
                !SourceMapObjectKit.Ordinary(live.Definition) ||
                Distance(self.Position, row.Position) >= 480)
            {
                continue;
            }

            observed.Add((row, live));
        }

        if (observed.Count == 0)
            return null;

        double currentDistance = Distance(self.Position, waypoint);

        var steps = SourceNpcNavigation.Directions
            .Select((direction, index) =>
            {
                var point = new MapPoint(
                    self.Position.X + direction.X * 24,
                    self.Position.Y + direction.Y * 24);

                return (
                    Point: point,
                    Direction: index,
                    Distance: Distance(point, waypoint));
            })
            .OrderBy(step => step.Distance)
            .ThenBy(step => step.Direction);

        foreach (var step in steps)
        {
            if (step.Distance >= currentDistance)
                continue;

            var blocked = observed
                .Where(item =>
                    SourceGeometry.RectangleContact(
                        step.Point,
                        step.Point,
                        [item.Live.Definition.Rectangle],
                        35.999) is not null)
                .ToArray();

            if (blocked.Length == 0)
                continue;

            var probe = Without(blocked.Select(
                item => item.Live.Definition.Rectangle));

            // Bỏ đúng các vật cản đã quan sát mà vẫn không đi được:
            // nguyên nhân còn là địa hình, nước hoặc vật thể khác.
            if (probe.WalkEnd(self.Position, step.Point, water) != step.Point)
                continue;

            var selected = blocked
                .Where(item =>
                    _map.WallContact(
                        self.Position,
                        item.Row.Position,
                        12,
                        exclude: new HashSet<MapRectangle>
                        {
                            item.Live.Definition.Rectangle
                        },
                        bullets: true) is null)
                .OrderBy(item =>
                    Distance(self.Position, item.Row.Position))
                .ThenBy(item => item.Row.Id)
                .Select(item => item.Row)
                .FirstOrDefault();

            if (selected is not null)
            {
                return new(
                    new(selected.Id, selected.Generation),
                    self.Position);
            }
        }

        return null;
    }

    private SourceBattleMap Without(
        IEnumerable<MapRectangle> rectangles)
    {
        if (!ReferenceEquals(_movementWalls, _map.MovementWalls))
        {
            _cache.Clear();
            _movementWalls = _map.MovementWalls;
        }

        // Không Distinct: hai vật thể có thể có cùng rectangle.
        var key = rectangles
            .OrderBy(rectangle => rectangle.Left)
            .ThenBy(rectangle => rectangle.Top)
            .ThenBy(rectangle => rectangle.Right)
            .ThenBy(rectangle => rectangle.Bottom)
            .ToArray();

        foreach (var entry in _cache)
        {
            if (entry.Removed.SequenceEqual(key))
                return entry.Probe;
        }

        // Tìm các bản sao rectangle đã bị gỡ khỏi map thật trước đó.
        var remaining = _map.MovementWalls
            .GroupBy(rectangle => rectangle)
            .ToDictionary(group => group.Key, group => group.Count());

        var removed = new List<MapRectangle>();

        foreach (var rectangle in _map.Definition.MovementWalls)
        {
            if (remaining.TryGetValue(rectangle, out int count) &&
                count > 0)
            {
                remaining[rectangle] = count - 1;
            }
            else
            {
                removed.Add(rectangle);
            }
        }

        removed.AddRange(key);

        // Constructor và RemoveObjects chỉ tác động lên bản sao.
        // Lớp địa hình bất biến của SourceBattleMap vẫn được giữ.
        var probe = new SourceBattleMap(_map.Definition);
        probe.RemoveObjects(removed);

        if (_cache.Count >= 16)
            _cache.RemoveAt(0);

        _cache.Add((key, probe));
        return probe;
    }

    private static double Distance(MapPoint a, MapPoint b) =>
        SourceBattleMap.Distance(a, b);

    private static void Finite(MapPoint point)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
            throw new ArgumentException("Tọa độ kiểm chứng không hợp lệ.");
    }
}