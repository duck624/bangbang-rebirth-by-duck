namespace BangBang.Domain;

/// <summary>
/// map_portals.approach và map_portals.route cho map 35 (và dùng lại cho map 40).
/// Chỉ dùng trạng thái cổng công khai và quan sát địch đã lấy mẫu trước đó.
/// </summary>
public static class SourcePvpBotPortalRouting
{
    public static bool Eligible(
        SourceBattleArena arena,
        SourceActorState actor,
        long now) =>
        actor.Alive &&
        actor.Info.Summon is null &&
        !actor.Untargetable &&
        !(arena.Match is SourcePkController pk && pk.HasPortalExit(actor.Id)) &&
        !actor.Blocked("move", now) &&
        !actor.Kit.CastLocked &&
        actor.ForcedUntil <= now &&
        !(actor.Motion is { } motion && motion.End > now && motion.Kind != 0);

    /// <summary>
    /// Chọn cổng vào ngắn hơn mục tiêu gốc (kể cả khi còn vật cản cần bắn phá trước cổng).
    /// </summary>
    public static MapPoint Approach(
        SourceBattleArena arena,
        SourceActorState actor,
        MapPoint goal,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        long now)
    {
        var portals = LivePortals(arena);
        if (portals.Count == 0)
            return goal;

        var byIndex = portals.ToDictionary(p => p.Index);
        var pos = actor.PositionAt(now);
        double best = SourceBattleMap.Distance(pos, goal);
        var chosen = goal;

        foreach (var portal in portals)
        {
            if (portal.State != 1 || portal.Destinations.Count == 0)
                continue;

            if (!byIndex.TryGetValue(portal.Destinations[0], out var exit))
                continue;

            double danger = ExitDanger(exit.Position, seen, now);
            double cost =
                SourceBattleMap.Distance(pos, portal.Position) +
                SourceBattleMap.Distance(exit.Position, goal) +
                96d +
                danger;

            if (cost < best)
            {
                best = cost;
                chosen = portal.Position;
            }
        }

        return chosen;
    }

    /// <summary>
    /// So sánh đường đi bộ thẳng với đường đi qua cổng đang mở; dùng quan sát cũ để tránh cổng ra có địch.
    /// </summary>
    public static IReadOnlyList<MapPoint> Route(
        SourceBattleArena arena,
        SourceActorState actor,
        SourceNpcNavigation navigation,
        IReadOnlyList<SourcePvpBotTargetObservation> observations,
        MapPoint goal,
        IReadOnlyList<MapPoint> direct,
        long now)
    {
        if (arena.Map.Id is not (35 or 40) || !Eligible(arena, actor, now))
            return direct;

        var portals = LivePortals(arena);
        if (portals.Count == 0)
            return direct;

        var byIndex = portals.ToDictionary(p => p.Index);
        var pos = actor.PositionAt(now);
        double best = PathCost(pos, direct, goal);
        IReadOnlyList<MapPoint> chosen = direct;

        foreach (var portal in portals)
        {
            if (portal.State != 1 || portal.Destinations.Count == 0)
                continue;

            if (!byIndex.TryGetValue(portal.Destinations[0], out var exit))
                continue;

            var enter = portal.Position;
            var leave = exit.Position;

            // Cắt nhanh khi ngay cả đường chim bay qua cổng cũng không ngắn hơn đường hiện tại.
            if (SourceBattleMap.Distance(pos, enter) +
                SourceBattleMap.Distance(leave, goal) + 96d >= best)
            {
                continue;
            }

            double danger = ExitDanger(leave, observations, now);

            if (SourceBattleMap.Distance(pos, enter) +
                SourceBattleMap.Distance(leave, goal) + danger + 96d >= best)
            {
                continue;
            }

            var first = navigation.Path(pos, enter);
            var second = navigation.Path(leave, goal);

            double total =
                PathCost(pos, first, enter) +
                PathCost(leave, second, goal) +
                danger +
                96d;

            if (total < best)
            {
                chosen = first;
                best = total;
            }
        }

        return chosen;
    }

    private static IReadOnlyList<SourcePortalStatus> LivePortals(
        SourceBattleArena arena)
    {
        if (arena.Match is SourcePkController pk && pk.PortalStates.Count > 0)
            return pk.PortalStates;

        var scriptPortals = arena.Map.Script?.Portals;

        return scriptPortals is null
            ? Array.Empty<SourcePortalStatus>()
            : scriptPortals
                .Select(p => new SourcePortalStatus(
                    p.Index, p.Position, p.Radius, p.State, p.Destinations))
                .ToArray();
    }

    private static double ExitDanger(
        MapPoint exit,
        IReadOnlyList<SourcePvpBotTargetObservation> observations,
        long now) =>
        observations
            .Where(row => !row.Barrier && now - row.ObservedAt <= 2000)
            .Sum(row => Math.Max(0d, 480d - SourceBattleMap.Distance(exit, row.Position)));

    private static double PathCost(
        MapPoint start,
        IReadOnlyList<MapPoint> path,
        MapPoint end)
    {
        if (path.Count == 0 || SourceBattleMap.Distance(path[^1], end) > 72)
            return double.PositiveInfinity;

        double total = 0;
        var current = start;

        foreach (var point in path)
        {
            total += SourceBattleMap.Distance(current, point);
            current = point;
        }

        return total;
    }
}