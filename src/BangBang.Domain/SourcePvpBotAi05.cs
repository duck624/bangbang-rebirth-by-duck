namespace BangBang.Domain;

/// <summary>
/// bot_ai05.py (5 tank còn lại ngoài Zoro 10000077):
/// Zhao Yun (10000067), Lữ Bố (10000075), Sword God (10000081),
/// Kirito (10000096), Mulan (10000099).
/// </summary>
internal sealed class SourcePvpBotAi05 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000067, 10000075, 10000081, 10000096, 10000099];

    public int BasicRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000075 when self.Buffs.Contains(349111) => 480,
            10000096 => 408,
            _ => self.FireRange
        };

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000075 => self.Buffs.Contains(349204) ? 130 : 200,
            10000067 => 170,
            10000081 => 430,
            10000096 => 180,
            10000099 => 170,
            _ => 260
        };

    public bool AllowBackpedal(SourcePvpBotSkillSelf self, int desiredRange) =>
        desiredRange > 200;

    public bool PrefersSlot10LastStand(int tankId) =>
        tankId is 10000067 or 10000081;

    public bool NeedsAimSteer(int tankId) => tankId == 10000096;

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering)
    {
        if (context.Self.TankId == 10000081 && context.Self.AttackBlocked)
            return [new(10, context.Self.Position, context.Self.Id)];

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
        if (context.Self.TankId == 10000099 &&
            context.Actor?.Kit is MulanSourceKit { BotReady: not null })
        {
            return Choices(context, target, seen, bullets, destination, retreat, blocked, now);
        }

        return [];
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
        int cluster = SourcePvpBotSkillPolicy.Near(target.Position, seen, 180);
        var result = new List<SourcePvpBotSkillChoice>();

        switch (self.TankId)
        {
            case 10000067:
                if (distance <= 225)
                    result.Add(new(10, destination, target.Id));

                if (distance <= 470 &&
                    (cluster >= 2 || retreat || target.HpRatio < .55))
                {
                    result.Add(new(2, destination, target.Id));
                }

                if ((retreat && distance < 320) ||
                    (!retreat && distance > 240 && distance < 500))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 360, fixedLength: true);

                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }
                break;

            case 10000075:
                {
                    bool second = self.Buffs.Contains(349204);

                    if (second && distance <= 160)
                        result.Add(new(1, destination, target.Id));

                    if (!blocked && distance <= BasicRange(self) &&
                        self.Buffs.Contains(349111))
                    {
                        result.Add(new(0, destination, target.Id));
                    }

                    if (distance <= 160 && !retreat)
                        result.Add(new(1, destination, target.Id));

                    if (!second &&
                        ((retreat && distance < 320) ||
                         (!retreat && distance > 180 && distance < 390)))
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 240, blink: true);

                        if (point.HasValue)
                            result.Add(new(1, point.Value, target.Id));
                    }

                    if (distance <= 700 &&
                        (retreat || cluster >= 2 || target.HpRatio < .55))
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 720, blink: true);

                        if (point.HasValue)
                        {
                            result.Add(new(2, point.Value, target.Id));
                        }
                        else if (!retreat && distance < 180)
                        {
                            var closePoint = SourcePvpBotSkillPolicy.AimInRange(pos, destination, 120);
                            var end = context.BlinkDestination(pos, closePoint);
                            if (SourcePvpBotSkillPolicy.MobilityGoalOk(context, end))
                                result.Add(new(2, closePoint, target.Id));
                        }
                    }

                    if (distance <= 480)
                        result.Add(new(10, destination, target.Id));
                    break;
                }

            case 10000081:
                {
                    if ((retreat && distance < 450) ||
                        distance < 196 ||
                        (self.Mp < 25 && distance < 840))
                    {
                        result.Add(new(10, pos, self.Id));
                    }

                    bool hasSpaceTarget = seen.Any(row =>
                        !row.Objective &&
                        SourcePvpBotSkillPolicy.Distance(pos, row.Position) <= 1200 &&
                        (row.Marks > 0 || row.HpRatio < .5));

                    if (hasSpaceTarget)
                        result.Add(new(2, destination, target.Id));

                    if (distance <= 820)
                        result.Add(new(1, destination, target.Id));
                    break;
                }

            case 10000096:
                if (distance <= 210 && (!retreat || self.HpRatio < .5))
                    result.Add(new(2, destination, target.Id));

                if (!blocked && distance <= BasicRange(self) &&
                    self.Buffs.Contains(371121))
                {
                    result.Add(new(0, destination, target.Id));
                }

                if ((retreat && distance < 350) ||
                    (!retreat && distance > 230 && distance < 490))
                {
                    var direction = retreat
                        ? SourceGeometry.PointAt(pos, target.Position, -1)
                        : destination;
                    var requested = SourceMeleeRules.Aimed(
                        pos, direction, 336, fixedLength: true);

                    double? wall = context.Actor?.Arena.Map.WallContact(pos, requested, 36);

                    if (!wall.HasValue || wall.Value * 336d >= Math.Max(72d, distance - 50d))
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 336, fixedLength: true);

                        if (point.HasValue)
                            result.Add(new(1, point.Value, target.Id));
                    }
                }

                if ((retreat && distance < 350) ||
                    (!retreat && distance > 210 && distance < 450))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 360, blink: true);

                    if (point.HasValue)
                        result.Add(new(10, point.Value, target.Id));
                }
                break;

            case 10000099:
                {
                    var mulan = context.Actor?.Kit as MulanSourceKit;

                    if (mulan?.BotReady is { } ready)
                    {
                        long elapsed = now - ready.Begin;
                        double length = 120d + 360d * Math.Min(1d, elapsed / 3000d);

                        if (elapsed >= 700 &&
                            seen.Any(row => SourceMeleeRules.InStrip(
                                row.Position, pos, ready.Destination, length, 300)))
                        {
                            result.Add(new(2, ready.Destination, target.Id));
                        }

                        return result;
                    }

                    if (mulan is not null && mulan.BotRWindowEnd > now)
                    {
                        var selected = retreat
                            ? null
                            : MulanRecastPoint(context, seen);

                        if (selected is not null)
                            result.Add(new(10, selected.Position, selected.Id));
                    }
                    else if (distance <= 470)
                    {
                        result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 480), target.Id));
                    }

                    if ((retreat && distance < 320) ||
                        (!retreat && distance > 210 && distance < 500))
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 360, fixedLength: true);

                        if (point.HasValue)
                            result.Add(new(1, point.Value, target.Id));
                    }

                    if (!retreat && distance < 430 && (cluster >= 2 || distance < 230))
                        result.Add(new(2, destination, target.Id));
                    break;
                }
        }

        return result;
    }

    private static SourcePvpBotTargetObservation? MulanRecastPoint(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen)
    {
        if (context.Actor is not { } actor)
            return null;

        var pos = context.Self.Position;
        var marked = seen
            .Where(row =>
                row.Marks > 0 &&
                SourcePvpBotSkillPolicy.Distance(pos, row.Position) <= 600)
            .OrderBy(row => row.HpRaw)
            .ThenBy(row => row.Id)
            .FirstOrDefault();

        if (marked is null)
            return null;

        var first = actor.MoveDestination(pos, marked.Position);
        double dx = marked.Position.X - pos.X;
        double dy = marked.Position.Y - pos.Y;
        var end = actor.MoveDestination(
            first,
            SourceMeleeRules.Aimed(first, new(first.X + dx, first.Y + dy), 168, fixedLength: true));

        if (context.Self.HpRatio < .45 ||
            SourcePvpBotSkillPolicy.Near(end, seen, 360) > SourcePvpBotSkillPolicy.Friends(context, end) + 1 ||
            !SourcePvpBotSkillPolicy.MobilityGoalOk(context, end))
        {
            return null;
        }

        return marked;
    }
}