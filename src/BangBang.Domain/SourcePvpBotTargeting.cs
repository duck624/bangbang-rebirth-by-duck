namespace BangBang.Domain;

/// <summary>
/// Ghi nhận vật cản đã được chứng minh chặn một bước đi thật.
/// Không được tạo hint chỉ vì nhìn thấy scenery hoặc nhận BlockedAt.
/// Phần chứng minh tương ứng bot_obstacles.note_blockage sẽ nối sau.
/// </summary>
public sealed record SourcePvpBotRouteBlockerHint(
    ActorLife Target,
    MapPoint Origin);

public sealed record SourcePvpBotTargetDecision(
    SourcePvpBotTargetObservation? Target,
    SourcePvpBotRouteBlockerHint? RouteBlocker);

/// <summary>
/// Phần lựa chọn mục tiêu trong bot_ai.decide cho Robo.
/// Chỉ đọc bản quan sát; không đọc trạng thái mới của địch trong arena.
/// </summary>
public static class SourcePvpBotTargeting
{
    public static SourcePvpBotTargetDecision SelectRobo(
    MapPoint position,
    IReadOnlyList<SourcePvpBotTargetObservation> observations,
    IReadOnlyList<int>? allyFocusTargets = null,
    bool recovering = false,
    SourcePvpBotRouteBlockerHint? routeBlocker = null,
    MapPoint? objective = null,
    bool clearPath = false)
    {
        ArgumentNullException.ThrowIfNull(observations);

        if (!Finite(position))
            throw new ArgumentException("Vị trí bot không hợp lệ.");

        if (objective.HasValue && !Finite(objective.Value))
        {
            throw new ArgumentException(
                "Mục tiêu map không hợp lệ.");
        }

        foreach (var row in observations)
        {
            if (!Finite(row.Position) || !double.IsFinite(row.HpRatio))
                throw new ArgumentException("Bản quan sát mục tiêu không hợp lệ.");
        }

        // Nguồn dùng < 960 ở bước quyết định,
        // dù bước quan sát cho phép đúng ranh giới 960.
        var nearby = observations
            .Where(row => Distance(position, row.Position) < 960)
            .ToArray();

        // Theo nguồn, nhóm ưu tiên là những mục tiêu không mang cờ objective.
        // Không thay bằng IsTank vì hai cờ có ý nghĩa khác nhau.
        var combatTargets = nearby
            .Where(row => !row.Objective)
            .ToArray();

        SourcePvpBotTargetObservation? blocker = null;

        if (routeBlocker is not null)
        {
            if (!Finite(routeBlocker.Origin))
                throw new ArgumentException("Gợi ý vật cản không hợp lệ.");

            if (Distance(position, routeBlocker.Origin) > 96)
            {
                routeBlocker = null;
            }
            else
            {
                blocker = nearby.FirstOrDefault(row =>
                    row.Barrier &&
                    row.Id == routeBlocker.Target.ObjectId &&
                    row.Generation == routeBlocker.Target.Generation);

                if (blocker is null)
                    routeBlocker = null;
            }
        }

        // Trên Robo/PK thường, scenery chỉ được chọn khi là vật cản bị chặn bước đi;
        // trên map clear_path (34, 35), cho phép bắn vật cản nằm trên đoạn thẳng tới objective.
        var eligible = nearby.Where(row =>
            !row.Barrier ||
            (combatTargets.Length == 0 &&
             !recovering &&
             (ReferenceEquals(row, blocker) ||
              (clearPath &&
               objective.HasValue &&
               row.Rectangle.HasValue &&
               SourceGeometry.RectangleContact(
                   position,
                   objective.Value,
                   [row.Rectangle.Value]) is not null))));

        IEnumerable<SourcePvpBotTargetObservation> candidates =
            combatTargets.Length > 0 ? combatTargets : eligible;

        var focus = (allyFocusTargets ?? Array.Empty<int>())
            .GroupBy(id => id)
            .ToDictionary(group => group.Key, group => group.Count());

        SourcePvpBotTargetObservation? selected = null;
        double bestScore = double.PositiveInfinity;

        foreach (var candidate in candidates)
        {
            // Giữ công thức nguồn, thêm khoảng cách tới mục tiêu map.
            double score =
                Distance(position, candidate.Position) +
                candidate.HpRatio * 180 -
                focus.GetValueOrDefault(candidate.Id) * 40 +
                (objective.HasValue
                    ? Distance(
                        objective.Value,
                        candidate.Position) * .4
                    : 0);


            // Dùng < để giữ mục tiêu xuất hiện trước khi điểm bằng nhau,
            // tương ứng min() của Python. Không tự thêm ưu tiên theo ID.
            if (score < bestScore)
            {
                bestScore = score;
                selected = candidate;
            }
        }

        // Bộ điều khiển phải lưu lại RouteBlocker trả về.
        // Hint đã bị xóa không được tự phục hồi khi bot quay lại chỗ cũ.
        return new(selected, routeBlocker);
    }

    private static bool Finite(MapPoint point) =>
        double.IsFinite(point.X) && double.IsFinite(point.Y);

    private static double Distance(MapPoint a, MapPoint b) =>
        SourceBattleMap.Distance(a, b);
}