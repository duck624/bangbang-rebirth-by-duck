namespace BangBang.Domain;

/// <summary>
/// death_mode.survival_goal, death_mode.constrain_goal và death_city.evade
/// cho Map 30 (Sinh Tồn Mỏ) và Map 40 (Sinh Tồn Thành Phố).
/// </summary>
public static class SourcePvpBotSurvivalObjective
{
    private const double SafeRadius = 250d;

    public static SourcePvpBotCapturePlan? Goal(
        SourceBattleArena arena,
        SourceActorState actor)
    {
        if (arena.Map.Id is not (30 or 40))
            return null;

        var center = SafeCenter(arena);
        double angle = (actor.Id % 5) * Math.Tau / 5d;
        var point = new MapPoint(
            Math.Round(center.X + 130d * Math.Cos(angle), MidpointRounding.ToEven),
            Math.Round(center.Y + 130d * Math.Sin(angle), MidpointRounding.ToEven));

        return new("survive", arena.Map.CanWalkTo(point) ? point : center);
    }

    public static MapPoint ConstrainGoal(
        SourceBattleArena arena,
        SourceActorState actor,
        MapPoint goal,
        IReadOnlyList<SourcePvpBotTargetObservation> tanks)
    {
        if (arena.Map.Id is not (30 or 40) || tanks.Count == 0)
            return goal;

        long now = arena.Now;
        var pos = actor.PositionAt(now);

        var allies = arena.Actors
            .Where(ally =>
                ally != actor &&
                ally.Alive &&
                ally.Camp == actor.Camp &&
                ally.Info.Summon is null)
            .ToArray();

        if (actor.Hp / actor.MaxHp < SourceDecimal.Parse(".28") &&
            allies.Length > 0)
        {
            goal = allies
                .MinBy(ally => SourceBattleMap.Distance(pos, ally.PositionAt(now)))!
                .PositionAt(now);
        }

        if (arena.Match is SourcePkController { Survival: { } survival } &&
            now >= survival.CollapseAt - 5000 &&
            SourceBattleMap.Distance(goal, survival.SafeCenter) > SafeRadius - 45d)
        {
            goal = Goal(arena, actor)!.Position;
        }

        return goal;
    }

    public static SourcePvpBotWalkOverride? EvadeVents(
        SourceBattleArena arena,
        MapPoint position,
        MapPoint currentGoal,
        IReadOnlyList<SourcePvpBotVentObservation> vents,
        long now,
        Func<MapPoint, MapPoint, bool> canWalk)
    {
        if (arena.Map.Id != 40 || vents.Count == 0)
            return null;

        var hazards = vents
            .Where(vent => now < vent.EndAt && now - vent.ObservedAt < 2000)
            .ToArray();

        if (hazards.Length == 0)
            return null;

        bool threatened = hazards.Any(vent =>
            SourceBattleMap.Distance(position, vent.Position) < 180d ||
            SourceBattleMap.Distance(currentGoal, vent.Position) < 150d);

        if (!threatened)
            return null;

        bool collapsing =
            arena.Match is SourcePkController { Survival: { } survival } &&
            now >= survival.CollapseAt - 5000;
        var center = SafeCenter(arena);

        var choices = new List<MapPoint>();

        for (int i = 0; i < 8; i++)
        {
            double angle = i * Math.Tau / 8d;
            var point = new MapPoint(
                Math.Round(position.X + 192d * Math.Cos(angle), MidpointRounding.ToEven),
                Math.Round(position.Y + 192d * Math.Sin(angle), MidpointRounding.ToEven));

            if (!arena.Map.CanWalkTo(point) || !canWalk(position, point))
                continue;

            if (collapsing &&
                SourceBattleMap.Distance(point, center) > SafeRadius - 36d)
            {
                continue;
            }

            if (hazards.All(vent => SourceBattleMap.Distance(point, vent.Position) >= 160d))
                choices.Add(point);
        }

        if (choices.Count == 0)
            return null;

        var chosen = choices.MinBy(point =>
            SourceBattleMap.Distance(point, currentGoal));

        return new(chosen, ForceRepath: true);
    }

    private static MapPoint SafeCenter(SourceBattleArena arena) =>
        arena.Match is SourcePkController { Survival: { } survival }
            ? survival.SafeCenter
            : arena.Map.Id == 40
                ? new(1092, 840)
                : new(1092, 852);
}