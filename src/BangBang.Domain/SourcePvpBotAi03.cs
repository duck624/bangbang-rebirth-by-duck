namespace BangBang.Domain;

/// <summary>
/// bot_ai03.py: Thor (10000039), Pikachu (10000047), Thánh Gióng (10000043),
/// Scorpion (10000069), Star Lord (10000089).
/// </summary>
internal sealed class SourcePvpBotAi03 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000039, 10000047, 10000043, 10000069, 10000089];

    public int BasicRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId == 10000043 &&
        context.Actor?.Kit is GiongSourceKit { BotHasEnhanced: true } &&
        context.Self.Buffs.Contains(317402)
            ? (int)Math.Round(context.Self.FireRange * 1.25, MidpointRounding.ToEven)
            : context.Self.FireRange;

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        Math.Min(410, self.FireRange - 36);

    public int DesiredRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId switch
        {
            10000047 when context.Actor?.Kit is PikachuSourceKit p && (p.BotDischarge || p.BotContact) => 175,
            10000089 when context.Actor?.Kit is StarLordSourceKit { BotSweep: true } => 210,
            _ => DesiredRange(context.Self)
        };

    public bool AllowBackpedal(SourcePvpBotSkillSelf self, int desiredRange) =>
        desiredRange >= 240;

    public IReadOnlyList<SourcePvpBotSkillChoice> StructureChoices(
        SourcePvpBotSkillContext context,
        MapPoint destination,
        bool retreat)
    {
        if (retreat)
            return [];

        return context.Self.TankId switch
        {
            10000043 when !context.Self.Buffs.Contains(317402) =>
                [new(10, destination, 0)],
            10000069 when !context.Self.Buffs.Contains(343201) =>
                [new(1, context.Self.Position, context.Self.Id)],
            _ => []
        };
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
        int marks = target.Marks;
        int cluster = seen.Count(row =>
            !row.Barrier && SourcePvpBotSkillPolicy.Distance(target.Position, row.Position) <= 180);
        bool controlled = target.Controlled;
        var result = new List<SourcePvpBotSkillChoice>();

        switch (self.TankId)
        {
            case 10000039:
                if (distance <= 600 &&
                    (marks == 2 || retreat || cluster >= 2 || distance < 320))
                {
                    result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));
                }
                if (distance <= 700 &&
                    context.Actor?.Kit is ThorSourceKit { BotHasFields: false } &&
                    (cluster >= 2 || controlled || target.HpRatio < .55))
                {
                    result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 720), target.Id));
                }
                if (distance <= 600)
                    result.Add(new(1, destination, target.Id));
                break;

            case 10000047:
                {
                    var pika = context.Actor?.Kit as PikachuSourceKit;
                    if (distance <= 230 && pika?.BotDischarge != true)
                        result.Add(new(2, pos, self.Id));

                    if ((retreat && distance < 300) ||
                        (!retreat && distance > 270 && distance < 540 && pika?.BotContact != true))
                    {
                        var end = JumpPoint(context, destination, target, seen, retreat);
                        if (end.HasValue)
                            result.Add(new(1, end.Value, target.Id));
                    }

                    if (distance <= 600 &&
                        (marks >= 3 || pika?.BotRCount == 2 || retreat || cluster >= 2))
                    {
                        result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));
                    }
                    break;
                }

            case 10000043:
                if (distance <= BasicRange(context) && !blocked &&
                    !self.Buffs.Contains(317402))
                {
                    result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 552), target.Id));
                }
                if (distance <= 480)
                    result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 480), target.Id));
                if (distance <= 940 && !retreat &&
                    (target.HpRatio < .55 || cluster >= 2 || controlled))
                {
                    result.Add(new(2, destination, target.Id));
                }
                break;

            case 10000069:
                {
                    int marked = seen.Count(row =>
                        row.Marks >= 4 &&
                        SourcePvpBotSkillPolicy.Distance(pos, row.Position) <= 600);

                    if (distance <= 600 &&
                        (marks >= 7 ||
                         marked >= 2 ||
                         (marks >= 4 && target.HpRatio < .55) ||
                         (distance < 360 && (retreat || self.HpRatio < .55))))
                    {
                        result.Add(new(2, pos, target.Id));
                    }

                    if (distance <= 480 && context.Actor?.Kit is ScorpionSourceKit { BotSpray: false })
                        result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 480), target.Id));

                    if (distance <= BasicRange(context) && !self.Buffs.Contains(343201))
                        result.Add(new(1, pos, self.Id));
                    break;
                }

            case 10000089:
                if (distance <= 270 && (!retreat || self.HpRatio < .5))
                    result.Add(new(2, pos, self.Id));

                if ((retreat && distance < 300) ||
                    (!retreat && distance > 300 && distance < 600))
                {
                    var end = JumpPoint(context, destination, target, seen, retreat);
                    if (end.HasValue)
                        result.Add(new(10, end.Value, target.Id));
                }

                if (distance <= 600 && !blocked)
                    result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));
                break;
        }

        return result;
    }

    private static MapPoint? JumpPoint(
        SourcePvpBotSkillContext context,
        MapPoint dest,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool retreat)
    {
        if (context.Actor is not { } actor)
            return null;

        var self = context.Self;
        var pos = self.Position;
        double distance = SourcePvpBotSkillPolicy.Distance(pos, target.Position);
        bool pika = self.TankId == 10000047;

        var direction = retreat
            ? SourceGeometry.PointAt(pos, target.Position, -1)
            : dest;

        direction = actor.Arena.Map.Clamp(direction);
        double dirDist = SourcePvpBotSkillPolicy.Distance(pos, direction);

        if (dirDist < 1)
            return null;

        double length = pika ? 360d : Math.Min(408d, dirDist);
        var end = actor.MoveDestination(
            pos, SourceGeometry.PointAt(pos, direction, length / dirDist));

        if (SourcePvpBotSkillPolicy.Distance(pos, end) < 96 ||
            !actor.Arena.Map.Inside(end))
        {
            return null;
        }

        double after = SourcePvpBotSkillPolicy.Distance(end, target.Position);
        var point = pika ? direction : end;

        if (retreat)
            return after > distance + 72 ? point : null;

        if (after >= distance - 72 || after > 220)
            return null;

        int friends = SourcePvpBotSkillPolicy.Friends(context, end);
        int threats = SourcePvpBotSkillPolicy.Near(end, seen, 360);

        return self.HpRatio > .55 && threats <= friends + 1 ? point : null;
    }
}