namespace BangBang.Domain;

/// <summary>
/// escort_mode.goal và escort_mode.targets cho Map 70 (Hộ Tống Bom).
/// Chỉ dùng tuyến xe bom công khai và mục tiêu địch đã qua quan sát.
/// </summary>
public static class SourcePvpBotEscortObjective
{
    public static SourcePvpBotCapturePlan? Goal(
        SourceBattleArena arena,
        SourceActorState actor,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        SourceNpcNavigation navigation)
    {
        if (arena.Map.Id != 70)
            return null;

        SourceActorState? own = null;
        SourceActorState? enemy = null;

        foreach (var row in arena.Actors)
        {
            if (row.Info.Objective?.Kind != SourceObjectiveKind.BombCart ||
                row.Kit is not SourceBombCartKit)
            {
                continue;
            }

            if (row.Camp == actor.Camp)
                own = row;
            else if (row.Camp == 3 - actor.Camp)
                enemy = row;
        }

        if (own is null || enemy is null)
            return null;

        long now = arena.Now;
        var pos = own.Alive ? own.PositionAt(now) : own.Info.Spawn;
        var threshold = SourceDecimal.Parse(".4");

        var friends = arena.Actors
            .Where(ally =>
                ally.Camp == actor.Camp &&
                SourceBombCartKit.Eligible(ally, now) &&
                (ally == actor || ally.Hp / ally.MaxHp >= threshold))
            .ToArray();

        var volunteers = friends
            .Where(ally =>
                !ally.Info.Human ||
                SourceBattleMap.Distance(ally.PositionAt(now), pos) <= 200d)
            .ToArray();

        int opposition = seen.Count(row =>
            !row.Objective &&
            SourceBattleMap.Distance(row.Position, pos) <= 300d);

        int count = Math.Min(
            volunteers.Length,
            Math.Max(1, opposition == 0 ? 2 : Math.Min(3, opposition + 1)));

        var ownKit = (SourceBombCartKit)own.Kit;
        var escorts = volunteers
            .OrderBy(ally =>
                SourceBattleMap.Distance(ally.PositionAt(now), pos) -
                (ownKit.IsHerder(ally.Id) ? 180d : 0d))
            .ThenBy(ally => ally.Id)
            .Take(count)
            .ToArray();

        bool pushing = escorts.Contains(actor) || !enemy.Alive;
        var cart = pushing ? own : enemy;
        var cartKit = (SourceBombCartKit)cart.Kit;
        var center = cart.Alive ? cart.PositionAt(now) : cart.Info.Spawn;
        var dest = cartKit.NextWaypoint;

        double length = Math.Max(1d, SourceBattleMap.Distance(center, dest));
        double dx = (dest.X - center.X) / length;
        double dy = (dest.Y - center.Y) / length;

        var team = pushing
            ? escorts
            : volunteers.Where(ally => !escorts.Contains(ally)).ToArray();

        int index = Array.IndexOf(team, actor);
        int slot = index >= 0 ? index : 0;
        double side = (slot % 2 == 0 ? -1d : 1d) * (slot < 2 ? 64d : 120d);
        double ahead = pushing ? 48d : 96d;
        var wanted = new MapPoint(
            center.X + dx * ahead - dy * side,
            center.Y + dy * ahead + dx * side);

        var source = navigation.Nearest(actor.PositionAt(now));

        if (source.HasValue)
        {
            double baseX = Math.Round((center.X - 12d) / 24d, MidpointRounding.ToEven) * 24d + 12d;
            double baseY = Math.Round((center.Y - 12d) / 24d, MidpointRounding.ToEven) * 24d + 12d;

            MapPoint? bestCell = null;
            double bestDistance = double.PositiveInfinity;

            for (int x = -8; x <= 8; x++)
            {
                for (int y = -8; y <= 8; y++)
                {
                    var cell = new MapPoint(baseX + x * 24d, baseY + y * 24d);

                    if (SourceBattleMap.Distance(cell, center) > 180d ||
                        !navigation.CanReachCell(source.Value, cell))
                    {
                        continue;
                    }

                    double d = SourceBattleMap.Distance(cell, wanted);

                    if (bestCell is null ||
                        d < bestDistance ||
                        (d == bestDistance &&
                         (cell.X < bestCell.Value.X ||
                          (cell.X == bestCell.Value.X && cell.Y < bestCell.Value.Y))))
                    {
                        bestDistance = d;
                        bestCell = cell;
                    }
                }
            }

            if (bestCell.HasValue)
                wanted = bestCell.Value;
        }

        return new(
            pushing ? "bomb_escort" : "bomb_intercept",
            arena.Map.Clamp(wanted));
    }

    public static IReadOnlyList<SourcePvpBotTargetObservation> Targets(
        SourceActorState actor,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        IReadOnlyList<SourcePvpBotTargetObservation> tanks,
        SourcePvpBotCapturePlan? objective)
    {
        var pos = actor.PositionAt(actor.Arena.Now);

        var relevant = tanks
            .Where(row =>
                SourceBattleMap.Distance(row.Position, pos) <= 360d ||
                (objective is not null &&
                 SourceBattleMap.Distance(row.Position, objective.Position) <= 300d))
            .ToArray();

        if (relevant.Length > 0)
            return relevant;

        return seen
            .Where(row =>
                row.Barrier ||
                row.BombCart ||
                (row.Structure &&
                 (SourceBattleMap.Distance(pos, row.Position) <= 360d ||
                  (objective is not null &&
                   SourceBattleMap.Distance(row.Position, objective.Position) <= 360d))))
            .ToArray();
    }
}