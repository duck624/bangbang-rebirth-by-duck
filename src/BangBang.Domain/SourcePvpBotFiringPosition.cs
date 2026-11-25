namespace BangBang.Domain;

/// <summary>
/// base_mode.firing_position trong phạm vi Robo.
///
/// Target phải là vật cản tĩnh đã quan sát.
/// Friends là vị trí hiện tại của đồng minh còn sống, loại chính bot
/// và loại map_object; vẫn bao gồm đồng minh thuộc loại robot/summon.
///
/// Không di chuyển actor, không thi triển chiêu và không sửa hình học.
/// Có thể dùng chung một instance giữa các bot trong cùng trận.
/// </summary>
public sealed class SourcePvpBotFiringPosition
{
    private readonly SourceBattleMap _map;
    private readonly SourceNpcNavigation _navigation;

    private IReadOnlyList<MapRectangle> _walls;

    private readonly Dictionary<CacheKey, MapPoint[]> _rings = [];
    private readonly Dictionary<CacheKey, MapPoint[]> _near = [];

    private readonly record struct CacheKey(
        ActorLife Target,
        int Reach,
        MapPoint Position,
        MapRectangle Rectangle);

    public SourcePvpBotFiringPosition(
        SourceBattleMap map,
        SourceNpcNavigation navigation)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(navigation);

        SourcePvpBotMapScope.Require(map);

        // Navigation phải được tạo từ chính map này.
        _map = map;
        _navigation = navigation;
        _walls = map.Walls;
    }

    public void Reset()
    {
        _rings.Clear();
        _near.Clear();
        _walls = _map.Walls;
    }

    public MapPoint? Find(
        MapPoint position,
        SourcePvpBotTargetObservation target,
        int reach,
        IReadOnlyList<MapPoint>? friends = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        Finite(position);
        Finite(target.Position);

        if (reach <= 0)
            throw new ArgumentOutOfRangeException(nameof(reach));

        if ((!target.Barrier && !target.Structure) ||
            target.Rectangle is not { } rectangle)
        {
            throw new ArgumentException(
                "Vị trí bắn công trình cần mục tiêu Barrier hoặc Structure có Rectangle.",
                nameof(target));
        }

        Finite(new(rectangle.Left, rectangle.Top));
        Finite(new(rectangle.Right, rectangle.Bottom));

        if (rectangle.Left > rectangle.Right ||
            rectangle.Top > rectangle.Bottom)
        {
            throw new ArgumentException(
                "Hình chữ nhật vật cản không hợp lệ.",
                nameof(target));
        }

        friends ??= Array.Empty<MapPoint>();

        foreach (var friend in friends)
            Finite(friend);

        Invalidate();

        var source = _navigation.Nearest(position);

        if (source is null)
            return null;

        var key = new CacheKey(
            new(target.Id, target.Generation),
            reach,
            target.Position,
            rectangle);

        IReadOnlySet<MapRectangle> exclude =
            new HashSet<MapRectangle> { rectangle };

        if (!_rings.TryGetValue(key, out var ringCells))
        {
            ringCells = BuildRings(target.Position, reach, exclude);
            _rings.Add(key, ringCells);
        }

        var cells = Reachable(source.Value, ringCells);

        if (cells.Length == 0)
        {
            // Lối hẹp có thể không chứa ô nào trên hai vòng lấy mẫu.
            // Chỉ lúc đó mới tìm toàn bộ lưới gần mục tiêu.
            if (!_near.TryGetValue(key, out var nearCells))
            {
                nearCells = BuildNear(target.Position, reach, exclude);
                _near.Add(key, nearCells);
            }

            cells = Reachable(source.Value, nearCells);
        }

        if (cells.Length == 0)
            return null;

        // Nguồn kiểm điều kiện đứng yên sau khi xác nhận có ô bắn tới được.
        // Không kiểm ô hiện tại bằng cách loại vật cản khỏi đường đi.
        if (Distance(position, target.Position) <= reach - 12 &&
            ClearShot(position, target.Position, exclude) &&
            friends.All(friend => Distance(position, friend) >= 64))
        {
            return position;
        }

        MapPoint? best = null;
        double bestScore = double.PositiveInfinity;

        foreach (var cell in cells)
        {
            double crowding = friends.Sum(friend =>
                Math.Max(0, 96 - Distance(cell, friend)) * 4);

            double score = Distance(position, cell) + crowding;

            // Cells được sắp xếp x/y như nguồn.
            // Dùng < để giữ ứng viên đầu khi bằng điểm.
            if (score < bestScore)
            {
                best = cell;
                bestScore = score;
            }
        }

        return best;
    }

    private void Invalidate()
    {
        if (ReferenceEquals(_walls, _map.Walls))
            return;

        _walls = _map.Walls;
        _rings.Clear();
        _near.Clear();
    }

    private MapPoint[] Reachable(
        MapPoint source,
        IEnumerable<MapPoint> cells) =>
        cells
            .Where(cell => _navigation.CanReachCell(source, cell))
            .ToArray();

    private MapPoint[] BuildRings(
        MapPoint target,
        int reach,
        IReadOnlySet<MapRectangle> exclude)
    {
        var cells = new HashSet<MapPoint>();

        double[] radii =
        [
            Math.Max(72, reach - 36d),
            Math.Max(72, reach * .65)
        ];

        foreach (double radius in radii)
        {
            for (int step = 0; step < 32; step++)
            {
                double angle = step * Math.Tau / 32;

                var point = Grid(new(
                    target.X + Math.Cos(angle) * radius,
                    target.Y + Math.Sin(angle) * radius));

                if (ValidCell(point, target, reach, exclude))
                    cells.Add(point);
            }
        }

        return cells
            .OrderBy(point => point.X)
            .ThenBy(point => point.Y)
            .ToArray();
    }

    private MapPoint[] BuildNear(
        MapPoint target,
        int reach,
        IReadOnlySet<MapRectangle> exclude)
    {
        var centre = Grid(target);
        int steps = (int)Math.Ceiling(reach / 24d);
        var cells = new List<MapPoint>();

        // Giữ thứ tự dx rồi dy của Python.
        for (int dx = -steps; dx <= steps; dx++)
        {
            for (int dy = -steps; dy <= steps; dy++)
            {
                var point = new MapPoint(
                    centre.X + dx * 24,
                    centre.Y + dy * 24);

                if (ValidCell(point, target, reach, exclude))
                    cells.Add(point);
            }
        }

        return cells.ToArray();
    }

    private bool ValidCell(
        MapPoint point,
        MapPoint target,
        int reach,
        IReadOnlySet<MapRectangle> exclude) =>
        Distance(point, target) <= reach - 12 &&
        _navigation.Clear(point, point) &&
        ClearShot(point, target, exclude);

    private bool ClearShot(
        MapPoint start,
        MapPoint target,
        IReadOnlySet<MapRectangle> exclude) =>
        _map.WallContact(
            start,
            target,
            12,
            exclude: exclude,
            bullets: true) is null;

    private static MapPoint Grid(MapPoint point) =>
        new(
            Math.Round(
                (point.X - 12) / 24,
                MidpointRounding.ToEven) * 24 + 12,
            Math.Round(
                (point.Y - 12) / 24,
                MidpointRounding.ToEven) * 24 + 12);

    private static double Distance(MapPoint a, MapPoint b) =>
        SourceBattleMap.Distance(a, b);

    private static void Finite(MapPoint point)
    {
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
            throw new ArgumentException("Tọa độ không hợp lệ.");
    }
}