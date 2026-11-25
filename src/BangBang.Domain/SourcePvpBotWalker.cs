namespace BangBang.Domain;

public enum SourcePvpBotWalkKind
{
    None,
    Stop,
    Move
}

/// <summary>
/// Dữ liệu đầu vào của một lần lập lệnh.
/// Bộ điều khiển sẽ tạo dữ liệu này từ trạng thái hợp lệ của bot.
/// Allies phải loại chính bot và chỉ chứa vị trí đồng đội.
/// </summary>
public sealed record SourcePvpBotWalkInput(
    int Generation,
    long Now,
    MapPoint Position,
    MapPoint Goal,
    bool Alive = true,
    bool CanMove = true,
    bool MotionActive = false,
    IReadOnlyList<MapPoint>? Allies = null,
    IReadOnlyList<MapRectangle>? Water = null,
    IReadOnlyList<MapPoint>? RepairThreats = null);

/// <summary>
/// Ý định di chuyển, chưa được áp dụng vào thế giới.
/// BlockedAt báo vị trí bị kẹt để bộ điều khiển xử lý sau.
/// </summary>
public readonly record struct SourcePvpBotWalkDecision(
    SourcePvpBotWalkKind Kind,
    int Direction,
    MapPoint Start,
    MapPoint Destination,
    MapPoint? BlockedAt = null);

/// <summary>
/// Chuyển phần đi bộ legacy thông thường từ bot_ai.walk.
/// Giai đoạn này giới hạn Robo; chưa gồm PRO, portal hoặc PvE.
/// Không sửa tọa độ, không phát packet và không gọi Arena.Advance.
/// </summary>
public sealed class SourcePvpBotWalker
{
    private readonly SourceBattleMap _map;
    private readonly SourceNpcNavigation _navigation;
    private readonly Func<MapPoint, MapPoint, IReadOnlyList<MapPoint>, IReadOnlyList<MapPoint>>? _routeAdjuster;
    private readonly List<MapPoint> _path = [];

    private int _generation = -1;
    private long _lastNow = -1;
    private long _repathAt;
    private long _avoidUntil;
    private long _avoidRepathAt;

    public SourcePvpBotWalker(
        SourceBattleMap map,
        SourceNpcNavigation navigation,
        Func<MapPoint, MapPoint, IReadOnlyList<MapPoint>, IReadOnlyList<MapPoint>>? routeAdjuster = null)
    {
        SourcePvpBotMapScope.Require(map);

        // navigation phải được tạo từ chính map này.
        // Bộ điều khiển sẽ dùng chung navigation trong một trận,
        // còn mỗi bot có một walker để giữ đường và timer riêng.
        _map = map;
        _navigation = navigation;
        _routeAdjuster = routeAdjuster;
    }

    public void Reset()
    {
        // Không mang đường/timer của lần sống hoặc trận cũ sang lần mới.
        _path.Clear();
        _generation = -1;
        _lastNow = -1;
        _repathAt = 0;
        _avoidUntil = 0;
        _avoidRepathAt = 0;
    }

    public void RequestRepath()
    {
        // Tương ứng brain['repath_at'] = 0 trong nguồn.
        // Không xóa generation hoặc tự thay đổi vị trí nhân vật.
        _repathAt = 0;
    }

    public void ClearPathAndRepath()
    {
        // Tương ứng map_portals.tick: xóa path cũ ngay sau khi dịch chuyển qua cổng.
        _path.Clear();
        _repathAt = 0;
    }

    public SourcePvpBotWalkDecision Next(SourcePvpBotWalkInput input)
    {
        if (input.Generation < 0 || input.Now < 0)
            throw new ArgumentException("Thời gian hoặc thế hệ bot không hợp lệ.");

        if (!_map.Inside(input.Position) || !Finite(input.Goal))
            throw new ArgumentException("Vị trí hoặc đích bot không hợp lệ.");

        var friends = input.Allies ?? [];
        var water = input.Water ?? [];
        var threats = input.RepairThreats ?? [];

        if (friends.Any(point => !Finite(point)) ||
            threats.Any(point => !Finite(point)))
        {
            throw new ArgumentException("Dữ liệu quan sát bot không hợp lệ.");
        }

        if (_generation != input.Generation)
        {
            Reset();
            _generation = input.Generation;
        }

        if (input.Now < _lastNow)
            throw new ArgumentException("Thời gian bot không được chạy lùi.");

        _lastNow = input.Now;

        var pos = input.Position;
        var goal = input.Goal;
        long now = input.Now;

        SourcePvpBotWalkDecision None(MapPoint? blocked = null) =>
            new(SourcePvpBotWalkKind.None, 8, pos, pos, blocked);

        SourcePvpBotWalkDecision Stop(MapPoint? blocked = null) =>
            new(SourcePvpBotWalkKind.Stop, 8, pos, pos, blocked);

        if (!input.Alive)
        {
            Reset();
            return None();
        }

        // Không ra thêm bước đi khi đang bị khóa hoặc bước cũ chưa kết thúc.
        if (!input.CanMove || input.MotionActive)
            return None();

        if (Distance(pos, goal) < 20)
            return Stop();

        var nearby = friends
            .Where(point => Distance(pos, point) < 240)
            .ToArray();

        // Legacy tìm lại đường sau 1 giây, không chạy A* mỗi tick.
        if (now >= _repathAt)
        {
            IReadOnlyList<MapPoint> planned = _navigation.Path(
                pos,
                goal,
                blockers: now < _avoidUntil ? nearby : [],
                threats: threats);

            if (_routeAdjuster is not null)
                planned = _routeAdjuster(pos, goal, planned);

            _path.Clear();
            _path.AddRange(planned);
            _repathAt = now + 1000;
        }

        // Loại các nút đường đã đến gần, không dịch chuyển bot tới nút đó.
        while (_path.Count > 0 && Distance(pos, _path[0]) < 18)
            _path.RemoveAt(0);

        if (_path.Count == 0)
            return None(goal);

        (MapPoint Point, int Direction)? ForwardStep(MapPoint waypoint)
        {
            double currentDistance = Distance(pos, waypoint);

            var candidates = SourceNpcNavigation.Directions
                .Select((direction, index) => (
                    Point: new MapPoint(
                        pos.X + direction.X * 24,
                        pos.Y + direction.Y * 24),
                    Direction: index))
                .OrderBy(candidate => Distance(candidate.Point, waypoint))
                .ThenBy(candidate => candidate.Direction);

            foreach (var candidate in candidates)
            {
                // Bước đi phải tiến gần nút đường và qua kiểm va chạm thật.
                if (Distance(candidate.Point, waypoint) >= currentDistance)
                    continue;

                if (_map.WalkEnd(pos, candidate.Point, water) ==
                    candidate.Point)
                {
                    return candidate;
                }
            }

            return null;
        }

        var step = ForwardStep(_path[0]);

        // Sau lướt/khống chế, bot có thể lệch khỏi lưới.
        // Thử hướng nút kế tiếp bằng bước thật; không snap về lưới.
        if (step is null &&
            _path.Count > 1 &&
            Distance(pos, _path[0]) < 24)
        {
            step = ForwardStep(_path[1]);

            if (step.HasValue)
                _path.RemoveAt(0);
        }

        if (step is null)
        {
            var blocked = _path[0];
            _path.Clear();
            _repathAt = now + 500;

            return Stop(blocked);
        }

        bool approachesFriend = friends.Any(friend =>
            Distance(step.Value.Point, friend) < 64 &&
            Distance(step.Value.Point, friend) < Distance(pos, friend) - 1);

        if (approachesFriend)
        {
            // Giữ đường vòng trong 2 giây để tránh lắc qua lại ở chỗ đông.
            _avoidUntil = now + 2000;

            if (now >= _avoidRepathAt)
            {
                _path.Clear();
                _path.AddRange(_navigation.Path(
                    pos,
                    goal,
                    blockers: nearby,
                    threats: threats));

                _repathAt = now + 1000;
                _avoidRepathAt = now + 1000;
            }

            return Stop();
        }

        return new(
            SourcePvpBotWalkKind.Move,
            step.Value.Direction,
            pos,
            step.Value.Point);
    }

    private static bool Finite(MapPoint point) =>
        double.IsFinite(point.X) && double.IsFinite(point.Y);

    private static double Distance(MapPoint a, MapPoint b) =>
        SourceBattleMap.Distance(a, b);
}