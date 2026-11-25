namespace BangBang.Domain;

/// <summary>
/// bot_ai01.py: Panda (10000003), Chopper (10000029), Teddy (10000032),
/// Legolas (10000041), Thạch Sanh (10000063).
/// </summary>
internal sealed class SourcePvpBotAi01 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000003, 10000029, 10000032, 10000041, 10000063];

    public int DesiredRange(SourcePvpBotSkillSelf self)
    {
        int distance = self.TankId == 10000003
            ? 140
            : self.TankId == 10000029 ? 340 : 420;

        return Math.Min(distance, self.FireRange - 36);
    }

    public bool AllowBackpedal(SourcePvpBotSkillSelf self, int desiredRange) =>
        self.TankId != 10000003 && desiredRange > 200;

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering)
    {
        if (context.Actor is not { Alive: true } actor)
            return [];

        if (actor.Kit is PandaSourceKit { BotReady: true } or PandaSourceKit { BotRoll: true } ||
            actor.Kit is LegolasSourceKit { BotReady: true } ||
            actor.Kit is ThachSanhSourceKit { BotRoll: true })
        {
            return [];
        }

        long now = actor.Arena.Now;
        var pos = actor.PositionAt(now);
        bool control = actor.Blocked("move", now) || actor.Blocked("attack", now);

        switch (context.Self.TankId)
        {
            case 10000003:
                bool threatened = seen.Any(row =>
                    SourcePvpBotSkillPolicy.Distance(pos, row.Position) <= 192);
                if (control || (threatened && context.Self.HpRatio < .8))
                    return [new(1, pos, actor.Id)];
                break;

            case 10000029:
                {
                    var inRange = actor.Arena.Actors
                        .Where(a =>
                            a.Alive &&
                            a.Camp == actor.Camp &&
                            a.Info.MapNpc is null &&
                            !a.Untargetable &&
                            SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 480)
                        .ToArray();

                    var wounded = inRange
                        .Where(a => SourcePvpBotSkillPolicy.Ratio(a) < .78)
                        .ToArray();

                    var group = wounded
                        .Where(a => SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 300)
                        .ToArray();

                    var list = new List<SourcePvpBotSkillChoice>();
                    bool hasAura = actor.Kit is ChopperSourceKit { BotAura: true };

                    if (!hasAura &&
                        (group.Length >= 2 ||
                         group.Any(a => SourcePvpBotSkillPolicy.Ratio(a) < .4)))
                    {
                        list.Add(new(2, pos, actor.Id));
                    }

                    if (wounded.Length > 0)
                    {
                        var target = wounded
                            .OrderBy(SourcePvpBotSkillPolicy.Ratio)
                            .ThenByDescending(a =>
                                double.Parse((a.MaxHp - a.Hp).ToString(),
                                    System.Globalization.CultureInfo.InvariantCulture))
                            .ThenBy(a => a.Id)
                            .First();

                        list.Add(new(1, target.PositionAt(now), target.Id));
                    }

                    return list;
                }

            case 10000032:
                {
                    var recipients = actor.Arena.Actors
                        .Where(a =>
                            a.Id != actor.Id &&
                            a.Camp == actor.Camp &&
                            a.Alive &&
                            a.Info.MapNpc is null)
                        .OrderBy(a => SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)))
                        .ThenBy(a => a.Id)
                        .Take(2)
                        .Prepend(actor);

                    if (control || recipients.Any(a => SourcePvpBotSkillPolicy.Ratio(a) <= .78))
                        return [new(1, pos, actor.Id)];
                    break;
                }

            case 10000063:
                if (context.Self.HpRatio < .55 && !actor.HasBuff(338302, now))
                    return [new(2, pos, actor.Id)];
                break;
        }

        return [];
    }

    public IReadOnlyList<SourcePvpBotSkillChoice> StructureChoices(
        SourcePvpBotSkillContext context,
        MapPoint destination,
        bool retreat)
    {
        if (context.Self.TankId == 10000063 &&
            !retreat &&
            !context.Self.Buffs.Contains(338302))
        {
            return [new(2, context.Self.Position, context.Self.Id)];
        }

        return [];
    }

    public IReadOnlyList<SourcePvpBotSkillChoice> CcBreakChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets,
        MapPoint destination,
        bool retreat,
        bool blocked,
        long now)
    {
        if (context.Self.TankId != 10000063)
            return [];

        return Choices(context, target, seen, bullets, destination, retreat, blocked, now)
            .Where(c => c.Slot == 10)
            .ToArray();
    }

    public IReadOnlyList<SourcePvpBotSkillChoice> Choices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets,
        MapPoint destination,
        bool retreat,
        bool blocked,
        long now)
    {
        var self = context.Self;
        var pos = self.Position;
        double distance = SourcePvpBotSkillPolicy.Distance(pos, target.Position);
        int cluster = seen.Count(row =>
            SourcePvpBotSkillPolicy.Distance(target.Position, row.Position) <= 180);
        var result = new List<SourcePvpBotSkillChoice>();

        switch (self.TankId)
        {
            case 10000003:
                {
                    if (distance <= 192)
                        result.Add(new(1, pos, self.Id));
                    if (!retreat && !blocked && distance <= 336)
                        result.Add(new(2, destination, target.Id));

                    bool hasAura = context.Actor?.Kit is PandaSourceKit { BotAura: true };
                    MapPoint? direction = retreat && distance < 300
                        ? SourceGeometry.PointAt(pos, target.Position, -1)
                        : !retreat && distance > 210 && distance < 450 && !hasAura
                            ? destination
                            : null;

                    if (direction.HasValue && context.Actor is { } actor)
                    {
                        var end = DashPoint(actor, pos, direction.Value, 336);
                        if (end.HasValue)
                            result.Add(new(10, end.Value, target.Id));
                    }
                    break;
                }

            case 10000029:
                if (!blocked && distance <= 550 &&
                    (distance < 300 || retreat || cluster >= 2))
                {
                    result.Add(new(10, destination, target.Id));
                }
                break;

            case 10000032:
                if (distance <= 528 &&
                    (cluster >= 2 || target.HpRatio < .65 || retreat || distance < 360))
                {
                    result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 528), target.Id));
                }
                break;

            case 10000041:
                {
                    int marks = target.Marks;
                    var legolas = context.Actor?.Kit as LegolasSourceKit;
                    bool rooted = legolas?.BotHasRootNear(target.Position) == true;
                    int eCount = legolas?.BotECount ?? 0;

                    if (distance <= 600 &&
                        (retreat || distance < 280 || marks >= 2 || cluster >= 2))
                    {
                        result.Add(new(2, destination, target.Id));
                    }
                    if (distance <= 600 && (rooted || marks >= 2 || cluster >= 2))
                    {
                        result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));
                    }
                    if (distance <= 600 &&
                        (marks > 0 || eCount == 3 || target.HpRatio < .4 || retreat))
                    {
                        result.Add(new(1, destination, target.Id));
                    }
                    break;
                }

            case 10000063:
                {
                    bool rolling = context.Actor?.Kit is ThachSanhSourceKit { BotRoll: true };
                    bool moveBlocked = context.Actor?.Blocked("move", now) == true;

                    if ((retreat || distance < 250 || moveBlocked) &&
                        !rolling &&
                        context.Actor is { } actor)
                    {
                        var direction = SourceGeometry.PointAt(pos, target.Position, -1);
                        var end = DashPoint(actor, pos, direction, 264);

                        if (end.HasValue &&
                            SourcePvpBotSkillPolicy.Distance(end.Value, target.Position) > distance + 48)
                        {
                            result.Add(new(10, end.Value, target.Id));
                        }
                    }

                    if (!blocked && distance <= self.FireRange &&
                        !self.Buffs.Contains(338302) &&
                        (!retreat || self.HpRatio < .75))
                    {
                        result.Add(new(2, pos, self.Id));
                    }

                    if (!blocked && distance <= 600)
                        result.Add(new(1, destination, target.Id));
                    break;
                }
        }

        return result;
    }

    private static MapPoint? DashPoint(
        SourceActorState actor,
        MapPoint pos,
        MapPoint direction,
        double length)
    {
        double dist = SourcePvpBotSkillPolicy.Distance(pos, direction);
        if (dist < 1)
            return null;

        var end = actor.MoveDestination(
            pos, SourceGeometry.PointAt(pos, direction, length / dist));

        return SourcePvpBotSkillPolicy.Distance(pos, end) >= 96 ? end : null;
    }
}