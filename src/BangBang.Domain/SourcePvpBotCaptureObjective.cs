namespace BangBang.Domain;

public sealed record SourcePvpBotCapturePlan(
    string Kind,
    MapPoint Position);

/// <summary>
/// Trạng thái đã lấy mẫu của từng bot đồng minh dùng cho phân công cứ điểm.
/// Không đọc trực tiếp vị trí địch ẩn ngoài danh sách Observations đã có độ trễ.
/// </summary>
public sealed record SourcePvpBotCapturePeer(
    int ActorId,
    bool Repairing,
    IReadOnlyList<SourcePvpBotTargetObservation> Observations);

/// <summary>
/// Bộ nhớ giữ lệnh phân công ngắn hạn (2400 ms) theo phe cho một trận.
/// </summary>
public sealed class SourcePvpBotCaptureOrders
{
    private sealed record Entry(
        string Signature,
        long Until,
        IReadOnlyDictionary<int, int> Assignments);

    private readonly Dictionary<int, Entry> _byCamp = [];

    public bool TryGet(
        int camp,
        string signature,
        long now,
        out IReadOnlyDictionary<int, int> assignments)
    {
        if (_byCamp.TryGetValue(camp, out var entry) &&
            entry.Signature == signature &&
            now < entry.Until)
        {
            assignments = entry.Assignments;
            return true;
        }

        assignments = default!;
        return false;
    }

    public void Set(
        int camp,
        string signature,
        long until,
        IReadOnlyDictionary<int, int> assignments)
    {
        _byCamp[camp] = new(
            signature,
            until,
            new Dictionary<int, int>(assignments));
    }

    public void Reset() => _byCamp.Clear();
}

/// <summary>
/// occupy_rules.assignments và occupy_rules.goal cho map một hoặc nhiều cứ điểm.
/// Chỉ đọc cờ công khai, đồng minh đủ điều kiện và báo cáo địch đã lấy mẫu.
/// </summary>
public static class SourcePvpBotCaptureObjective
{
    private const double CaptureRadius = 60;
    private const long OrderHoldMs = 2400;
    private const long FreshReportMs = 700;

    public static IReadOnlyDictionary<int, int> Assignments(
        SourceBattleArena arena,
        SourceActorState actor,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        SourcePvpBotCaptureOrders? orders = null,
        IReadOnlyList<SourcePvpBotCapturePeer>? peers = null)
    {
        var flags = LiveFlags(arena);

        if (flags.Count < 2)
        {
            throw new InvalidOperationException(
                "Phân công nhiều cứ điểm cần ít nhất hai cứ điểm.");
        }

        long now = arena.Now;
        int camp = actor.Camp;
        var peerList = peers ?? Array.Empty<SourcePvpBotCapturePeer>();

        var repairing = peerList
            .Where(peer => peer.Repairing)
            .Select(peer => peer.ActorId)
            .ToHashSet();

        // Chỉ tính bot cùng phe đủ điều kiện và không đang đi hồi phục.
        var friends = arena.Actors
            .Where(friend =>
                !friend.Info.Human &&
                friend.Info.Summon is null &&
                friend.Camp == camp &&
                Eligible(arena, friend) &&
                !repairing.Contains(friend.Id))
            .ToArray();

        string signature =
            string.Join(',', flags.Select(flag => flag.Camp)) +
            "|" +
            string.Join(',', friends.Select(friend => friend.Id));

        if (orders is not null &&
            orders.TryGet(camp, signature, now, out var cached))
        {
            return cached;
        }

        // Gộp chỉ các báo cáo đã lấy mẫu trước đó của đồng đội và bản thân (<= 700 ms).
        var friendIds = friends.Select(friend => friend.Id).ToHashSet();
        var reports = new Dictionary<int, SourcePvpBotTargetObservation>();

        foreach (var peer in peerList)
        {
            if (!friendIds.Contains(peer.ActorId))
                continue;

            foreach (var report in peer.Observations)
                reports[report.Id] = report;
        }

        foreach (var report in seen)
            reports[report.Id] = report;

        var enemies = reports.Values
            .Where(report =>
                !report.Objective &&
                now - report.ObservedAt <= FreshReportMs)
            .ToArray();

        var tasks = new List<(SourceFlagStatus Flag, int Count, int Near)>();

        foreach (var flag in flags)
        {
            int near = enemies.Count(enemy =>
                SourceBattleMap.Distance(enemy.Position, flag.Position) < 240);

            // Chỉ tính đồng đội người thật làm người giữ khi họ thực sự đứng trong bán kính chiếm.
            int present = arena.Actors.Count(friend =>
                friend.Info.Human &&
                friend.Camp == camp &&
                Eligible(arena, friend) &&
                SourceBattleMap.Distance(
                    friend.PositionAt(now), flag.Position) <= CaptureRadius);

            int count = flag.Camp != camp || near > 0
                ? Math.Max(0, Math.Min(4, near + 1) - present)
                : 0;

            if (count > 0)
                tasks.Add((flag, count, near));
        }

        var available = new List<SourceActorState>(friends);
        var result = new Dictionary<int, int>();

        while (tasks.Count > 0 && available.Count > 0)
        {
            // Ưu tiên điểm gần, điểm số cao và tránh lao vào điểm địch đông hơn quân hiện có.
            var chosen = tasks
                .OrderBy(task =>
                    available.Min(bot =>
                        SourceBattleMap.Distance(
                            bot.PositionAt(now), task.Flag.Position))
                    - task.Flag.Score * 12d
                    + (task.Near >= available.Count ? 450d : 0d))
                .First();

            tasks.Remove(chosen);

            var squad = available
                .OrderBy(bot =>
                    SourceBattleMap.Distance(
                        bot.PositionAt(now), chosen.Flag.Position))
                .ThenBy(bot => bot.Id)
                .Take(chosen.Count)
                .ToArray();

            foreach (var bot in squad)
            {
                result[bot.Id] = chosen.Flag.Index;
                available.Remove(bot);
            }
        }

        foreach (var bot in available)
        {
            var fallback = flags
                .OrderBy(flag =>
                    SourceBattleMap.Distance(
                        bot.PositionAt(now), flag.Position)
                    + result.Values.Count(index => index == flag.Index) * 450d
                    + (flag.Camp == camp ? 450d : 0d)
                    - flag.Score * 12d)
                .First();

            result[bot.Id] = fallback.Index;
        }

        orders?.Set(camp, signature, now + OrderHoldMs, result);
        return result;
    }

    public static SourcePvpBotCapturePlan? Goal(
        SourceBattleArena arena,
        SourceActorState actor,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        SourcePvpBotCaptureOrders? orders = null,
        IReadOnlyList<SourcePvpBotCapturePeer>? peers = null)
    {
        if (!SourcePvpBotMapScope.IsCapture(arena.Map.Id))
            return null;

        var flags = LiveFlags(arena);

        if (SourcePvpBotMapScope.IsSingleCapture(arena.Map.Id) &&
            flags.Count != 1)
        {
            throw new InvalidOperationException(
                "Nhánh giữ cứ điểm đơn cần đúng một cứ điểm.");
        }

        if (SourcePvpBotMapScope.IsMultiCapture(arena.Map.Id) &&
            flags.Count < 2)
        {
            throw new InvalidOperationException(
                "Nhánh nhiều cứ điểm cần ít nhất hai cứ điểm.");
        }

        var peerList = peers ?? Array.Empty<SourcePvpBotCapturePeer>();
        var repairing = peerList
            .Where(peer => peer.Repairing)
            .Select(peer => peer.ActorId)
            .ToHashSet();

        IReadOnlyDictionary<int, int>? mapOrders = flags.Count > 1
            ? Assignments(arena, actor, seen, orders, peerList)
            : null;

        var flag = (mapOrders is not null &&
                    mapOrders.TryGetValue(actor.Id, out int assignedIndex)
            ? flags.FirstOrDefault(row => row.Index == assignedIndex)
            : null) ?? flags[0];

        var center = flag.Position;
        var pos = actor.PositionAt(arena.Now);

        double Distance(MapPoint point) =>
            SourceBattleMap.Distance(point, center);

        var enemies = seen
            .Where(row => Distance(row.Position) < 480)
            .ToArray();

        int needed = Math.Min(
            4,
            Math.Max(
                1,
                enemies.Count(row => Distance(row.Position) <= CaptureRadius) + 1));

        // Với map nhiều cứ điểm: điểm đã thuộc phe mình và không có địch gần thì chuyển sang che hướng.
        if (mapOrders is not null &&
            flag.Camp == actor.Camp &&
            enemies.Length == 0)
        {
            needed = 0;
        }

        var friends = arena.Actors
            .Where(friend =>
                friend.Camp == actor.Camp &&
                Eligible(arena, friend) &&
                (!friend.Info.Human ||
                 Distance(friend.PositionAt(arena.Now)) <= CaptureRadius) &&
                (mapOrders is null ||
                 friend.Info.Human ||
                 (mapOrders.TryGetValue(friend.Id, out int friendIndex) &&
                  friendIndex == flag.Index)) &&
                !repairing.Contains(friend.Id))
            .OrderBy(friend =>
                Distance(friend.PositionAt(arena.Now)) > CaptureRadius)
            .ThenBy(friend =>
                friend.Hp < friend.MaxHp * SourceDecimal.Parse(".4"))
            .ThenBy(friend =>
                friend.Info.TankId is not (10000056 or 10000031))
            .ThenBy(friend =>
                Distance(friend.PositionAt(arena.Now)))
            .ThenBy(friend => friend.Id)
            .ToArray();

        var holders = friends.Take(needed).ToArray();
        int slot = Array.IndexOf(holders, actor);

        if (slot >= 0)
        {
            MapPoint[] offsets =
            [
                new(-48, 0),
                new(48, 0),
                new(0, -48),
                new(0, 48)
            ];

            var offset = needed > 1
                ? offsets[slot]
                : new MapPoint(0, 0);

            var dest = new MapPoint(
                center.X + offset.X,
                center.Y + offset.Y);

            // Tránh dừng sát đích nhưng vẫn nằm ngoài bán kính chiếm.
            if (Distance(pos) > CaptureRadius &&
                SourceBattleMap.Distance(pos, dest) <= 24)
            {
                dest = center;
            }

            return new("flag_hold", dest);
        }

        var approach = enemies.Length > 0
            ? enemies.OrderBy(row => Distance(row.Position))
                .First().Position
            : arena.Map.Spawn(actor.Camp);

        double angle = Math.Atan2(
            approach.Y - center.Y,
            approach.X - center.X);

        var covers = friends.Skip(holders.Length).ToArray();

        slot = Array.IndexOf(covers, actor);

        if (slot < 0)
            slot = actor.Id % 4;

        angle += (slot - (covers.Length - 1) / 2.0) * .65;

        double distance = actor.Info.TankId == 10000056
            ? 180
            : 240;

        return new(
            "flag_cover",
            new(
                center.X + Math.Cos(angle) * distance,
                center.Y + Math.Sin(angle) * distance));
    }

    private static IReadOnlyList<SourceFlagStatus> LiveFlags(
    SourceBattleArena arena)
    {
        if (arena.Match is SourcePkController pk && pk.FlagStates.Count > 0)
            return pk.FlagStates;

        var scriptFlags = arena.Map.Script?.Flags;

        return scriptFlags is null
            ? Array.Empty<SourceFlagStatus>()
            : scriptFlags
                .Select(flag => new SourceFlagStatus(
                    flag.Index, flag.Position, flag.Camp, flag.Score))
                .ToArray();
    }

    private static bool Eligible(
        SourceBattleArena arena,
        SourceActorState friend) =>
        friend.Alive &&
        friend.Info.Summon is null &&
        !friend.Untargetable &&
        !friend.Stasis &&
        !arena.Controls.Types(
            friend.ControlState(), arena.Now).Contains(26);
}