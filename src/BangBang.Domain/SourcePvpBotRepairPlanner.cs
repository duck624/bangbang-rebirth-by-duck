namespace BangBang.Domain;

// Chỉ dựng từ NPC sửa chữa Type 6 của map.
// Busy phản ánh việc điểm sửa chữa đang phục vụ một tank.
public sealed record SourcePvpBotRepairBox(
    int Id,
    int Camp,
    MapPoint Position,
    MapRectangle Rectangle,
    bool Alive = true,
    bool Busy = false);

// IsNpc phải phản ánh npc_template của nguồn.
// NPC không chiếm chỗ trong danh sách đồng đội tránh va chạm này.
public sealed record SourcePvpBotRepairNeighbor(
    int Id,
    int Camp,
    MapPoint Position,
    bool Alive = true,
    bool IsNpc = false);

// Chỉ dựng từ brain của bot còn thuộc trận hiện tại.
// Alive và Camp lấy từ actor tương ứng tại thời điểm chụp.
public sealed record SourcePvpBotRepairReservation(
    int ActorId,
    int Camp,
    bool Alive,
    int BoxId,
    long CheckAt);

public sealed record SourcePvpBotRepairContext(
    SourcePvpBotSkillSelf Self,
    long Now,
    long RepairReadyAt,
    IReadOnlyList<SourcePvpBotRepairBox> Boxes,
    IReadOnlyList<SourcePvpBotRepairNeighbor> Neighbors,
    IReadOnlyList<SourcePvpBotRepairReservation> Reservations,
    IReadOnlyList<SourcePvpBotTargetObservation> Seen,
    IReadOnlyList<MapRectangle> Water);

public sealed record SourcePvpBotRepairPlan(
    int BoxId,
    MapPoint Goal,
    IReadOnlyList<MapPoint> Threats,
    bool ForceRepath);

/// <summary>
/// Chọn điểm sửa chữa theo seek_repair trong bot_ai.py.
/// Không hồi HP, không cấp buff và không thay cooldown sửa chữa.
/// Mỗi brain bot giữ một planner; các bot dùng chung navigation của trận.
/// </summary>
public sealed class SourcePvpBotRepairPlanner
{
    private readonly SourceBattleMap _map;
    private readonly SourceNpcNavigation _navigation;

    private int? _boxId;
    private MapPoint? _goal;
    private IReadOnlyList<MapPoint> _threats = Array.Empty<MapPoint>();

    public long CheckAt { get; private set; }
    public int? BoxId => _boxId;
    public MapPoint? Goal => _goal;

    public SourcePvpBotRepairPlanner(
        SourceBattleMap map,
        SourceNpcNavigation navigation)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(navigation);

        SourcePvpBotMapScope.Require(map);

        _map = map;
        _navigation = navigation;
    }

    // Dùng khi chiến thuật không còn ở nhánh tìm hồi máu.
    // Nguồn giữ repair_check_at, chỉ bỏ lựa chọn và vùng nguy hiểm.
    public void Release()
    {
        _boxId = null;
        _goal = null;
        _threats = Array.Empty<MapPoint>();
    }

    // Dùng khi bắt đầu trận/đời actor mới.
    public void Reset()
    {
        Release();
        CheckAt = 0;
    }

    public SourcePvpBotRepairPlan? Find(
        SourcePvpBotRepairContext context)
    {
        var self = context.Self;

        if (!SourcePvpBotTankRegistry.Supports(self.TankId))
        {
            throw new NotSupportedException(
                "Planner hồi máu chỉ dùng cho tank bot đã mở chính sách AI legacy.");
        }

        // Hai điều kiện này đứng trước cả việc đọc lựa chọn đã cache.
        // Không xóa ký ức ở đây vì nguồn cũng không xóa.
        if (context.Now < context.RepairReadyAt ||
            self.Buffs.Contains(10))
        {
            return null;
        }

        bool forceRepath = false;

        if (context.Now >= CheckAt)
        {
            CheckAt = context.Now + 1000;

            // Chỉ dùng vị trí địch từ snapshot đã quan sát.
            // Robot/mục tiêu map được đánh dấu Objective không cộng nguy hiểm.
            var threats = context.Seen
                .Where(target => !target.Objective)
                .Select(target => target.Position)
                .ToArray();

            var friends = context.Neighbors
                .Where(ally =>
                    ally.Id != self.Id &&
                    ally.Camp == self.Camp &&
                    ally.Alive &&
                    !ally.IsNpc)
                .Select(ally => ally.Position)
                .ToArray();

            var options = new List<(
                double Score,
                int BoxId,
                MapPoint Point)>();

            foreach (var box in context.Boxes)
            {
                if (!box.Alive ||
                    box.Camp != 0 && box.Camp != self.Camp)
                {
                    continue;
                }

                bool waiting = box.Busy ||
                    context.Reservations.Any(reservation =>
                        reservation.ActorId < self.Id &&
                        reservation.BoxId == box.Id &&
                        reservation.Alive &&
                        reservation.Camp == self.Camp &&
                        reservation.CheckAt > context.Now);

                double gap = waiting ? 144 : 36;
                var rectangle = box.Rectangle;

                MapPoint[] candidates =
                [
                    new(rectangle.Left - gap, box.Position.Y),
                    new(rectangle.Right + gap, box.Position.Y),
                    new(box.Position.X, rectangle.Top - gap),
                    new(box.Position.X, rectangle.Bottom + gap)
                ];

                foreach (var candidate in candidates)
                {
                    var nearest = _navigation.Nearest(candidate);

                    if (nearest is not { } point)
                        continue;

                    // Điểm chờ không bắt buộc ở trong tầm hồi máu.
                    // Điểm nhận hồi máu phải có tiếp xúc hợp lệ.
                    if (!waiting &&
                        !CanContact(_map, box, point, context.Water))
                    {
                        continue;
                    }

                    if (friends.Any(friend =>
                        Distance(point, friend) < 64))
                    {
                        continue;
                    }

                    double danger = threats.Sum(threat =>
                        Math.Max(0, 400 - Distance(point, threat)) * 3);

                    double score =
                        Distance(self.Position, point) +
                        danger +
                        (waiting ? 120 : 0);

                    options.Add((score, box.Id, point));
                }
            }

            // Giống nguồn: lượt quét mới bỏ đích cũ trước khi chọn.
            _boxId = null;
            _goal = null;

            if (options.Count > 0 &&
                _navigation.Nearest(self.Position) is { } source)
            {
                // Python sắp tuple: score, box ID, rồi tọa độ x/y.
                var ordered = options
                    .OrderBy(option => option.Score)
                    .ThenBy(option => option.BoxId)
                    .ThenBy(option => option.Point.X)
                    .ThenBy(option => option.Point.Y);

                foreach (var option in ordered)
                {
                    if (!_navigation.CanReachCell(source, option.Point))
                        continue;

                    _boxId = option.BoxId;
                    _goal = option.Point;

                    // Sao chép để không phụ thuộc collection đầu vào.
                    _threats = Array.AsReadOnly(threats);
                    forceRepath = true;
                    break;
                }
            }
        }

        if (_boxId is not { } boxId || _goal is not { } goal)
            return null;

        return new(boxId, goal, _threats, forceRepath);
    }

    // Công thức repair_contact trong map_objects.py.
    // Giữ riêng việc chọn điểm và việc thực sự bắt đầu hồi máu.
    public static bool CanContact(
        SourceBattleMap map,
        SourcePvpBotRepairBox box,
        MapPoint position,
        IReadOnlyList<MapRectangle> water)
    {
        if (SourceGeometry.RectangleContact(
                position,
                position,
                [box.Rectangle],
                59.999) is null)
        {
            return false;
        }

        double? contact = SourceGeometry.RectangleContact(
            position,
            box.Position,
            [box.Rectangle],
            36);

        var end = SourceGeometry.PointAt(
            position,
            box.Position,
            Math.Max(0, (contact ?? 0) - .0001));

        return map.WallContact(position, end, 35.999) is null &&
               SourceGeometry.RectangleContact(
                   position, end, water, 35.999) is null;
    }

    private static double Distance(MapPoint a, MapPoint b) =>
        SourceBattleMap.Distance(a, b);
}