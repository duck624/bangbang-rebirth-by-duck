namespace BangBang.Domain;

public sealed record SourcePvpBotBasePlan(
    string Kind,
    MapPoint Position,
    int? SiegeTargetId = null);

/// <summary>
/// base_mode.goal và base_mode.targets cho 4 map Phá trụ/Căn cứ (12, 14, 50, 169).
/// Công trình là công khai; địch di động chỉ đọc từ bản quan sát đã có độ trễ.
/// </summary>
public static class SourcePvpBotBaseObjective
{
    public static SourcePvpBotBasePlan? Goal(
        SourceBattleArena arena,
        SourceActorState actor,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        SourcePvpBotFiringPosition firing,
        int reach)
    {
        if (!SourcePvpBotMapScope.IsBase(arena.Map.Id))
            return null;

        long now = arena.Now;
        var pos = actor.PositionAt(now);

        var home = arena.Actors.FirstOrDefault(candidate =>
            candidate.Info.MapNpc?.Base == true &&
            candidate.Camp == actor.Camp);

        var enemyHome = arena.Actors.FirstOrDefault(candidate =>
            candidate.Info.MapNpc?.Base == true &&
            candidate.Camp == 3 - actor.Camp);

        if (home is null || enemyHome is null)
            return null;

        // 1. Phòng thủ nhà chính nếu có địch quan sát được áp sát < 660 px.
        var threats = seen
            .Where(row =>
                !row.Barrier &&
                !row.Structure &&
                SourceBattleMap.Distance(row.Position, home.Position) < 660)
            .ToArray();

        if (threats.Length > 0)
        {
            var team = arena.Actors
                .Where(friend =>
                    friend.Alive &&
                    friend.Camp == actor.Camp &&
                    friend.Info.Summon is null)
                .OrderBy(friend =>
                    SourceBattleMap.Distance(
                        friend.PositionAt(now), home.Position))
                .ThenBy(friend => friend.Id)
                .ToArray();

            int defenders = Math.Min(3, threats.Length + 1);

            if (Array.IndexOf(team, actor) is >= 0 and var index &&
                index < defenders)
            {
                var nearest = threats
                    .OrderBy(row => SourceBattleMap.Distance(pos, row.Position))
                    .First();

                return new("base_defend", nearest.Position);
            }
        }

        // 2. Thứ tự đẩy công trình theo nguồn: nhà chính mở (0) -> trụ mở khóa nhà chính (1) -> trụ khác (2).
        var objects = (arena.Match as SourcePkController)?.Objects;

        var unlockedBy = objects is not null
            ? objects.UnlockedBy(enemyHome.Info.MapNpc!.Instance).ToHashSet()
            : new HashSet<int>();

        var structures = arena.Actors
            .Where(candidate =>
                candidate.Alive &&
                candidate.Camp != actor.Camp &&
                candidate.Info.MapNpc is { } npc &&
                (npc.Base || npc.Type == 4) &&
                !(objects?.IsLocked(npc) ?? false))
            .OrderBy(candidate =>
                candidate.Info.MapNpc!.Base ? 0 :
                unlockedBy.Contains(candidate.Id) ? 1 : 2)
            .ThenBy(candidate =>
                SourceBattleMap.Distance(pos, candidate.Position))
            .ThenBy(candidate => candidate.Id)
            .ToArray();

        var friends = arena.Actors
            .Where(friend =>
                friend != actor &&
                friend.Alive &&
                friend.Camp == actor.Camp &&
                friend.Info.MapNpc is null)
            .Select(friend => friend.PositionAt(now))
            .ToArray();

        foreach (var target in structures)
        {
            var probe = new SourcePvpBotTargetObservation(
                target.Id,
                target.Generation,
                target.Position,
                new(0, 0),
                1,
                1,
                now,
                false,
                true,
                false,
                false,
                false,
                false,
                Barrier: false,
                Rectangle: target.Info.MapNpc!.Rectangle,
                Structure: true);

            var dest = firing.Find(pos, probe, reach, friends);

            if (dest.HasValue)
                return new("base_push", dest.Value, target.Id);
        }

        // Chưa có ô bắn đi tới được: mở đường bằng nhánh clear_path.
        var fallback = structures.Length > 0 ? structures[0] : enemyHome;
        return new("clear_path", fallback.Position);
    }

    public static IReadOnlyList<SourcePvpBotTargetObservation> Targets(
        SourceBattleArena arena,
        SourceActorState actor,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        IReadOnlyList<SourcePvpBotTargetObservation> tanks,
        SourcePvpBotCapturePlan? objective,
        int? siegeTargetId)
    {
        long now = arena.Now;
        var pos = actor.PositionAt(now);

        if (objective?.Kind == "base_defend")
        {
            return seen
                .Where(row =>
                    !row.Barrier &&
                    !row.Structure &&
                    SourceBattleMap.Distance(row.Position, objective.Position) <= 360)
                .ToArray();
        }

        var allies = arena.Actors
            .Where(friend =>
                friend != actor &&
                friend.Alive &&
                friend.Camp == actor.Camp &&
                friend.Info.Summon is null)
            .ToArray();

        var close = tanks
            .Where(row =>
                SourceBattleMap.Distance(pos, row.Position) <= 360 ||
                (SourceBattleMap.Distance(pos, row.Position) <= 600 &&
                 allies.Any(ally =>
                     ally.Hp < ally.MaxHp * SourceDecimal.Parse(".6") &&
                     SourceBattleMap.Distance(
                         ally.PositionAt(now), row.Position) <= 240)))
            .ToArray();

        if (close.Length > 0)
            return close;

        if (siegeTargetId.HasValue)
        {
            var siege = seen
                .Where(row => row.Id == siegeTargetId.Value)
                .ToArray();

            if (siege.Length > 0)
                return siege;
        }

        // Dọn vật cản hoặc Robot địch ở gần <= 360 px trên đường; không đuổi tank ở xa.
        return seen
            .Where(row =>
                row.Barrier ||
                (row.Objective &&
                 !row.Structure &&
                 SourceBattleMap.Distance(pos, row.Position) <= 360))
            .ToArray();
    }
}