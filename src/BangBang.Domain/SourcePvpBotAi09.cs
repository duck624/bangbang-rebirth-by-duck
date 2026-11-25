namespace BangBang.Domain;

/// <summary>
/// bot_ai09.py: Sát Thủ (10000048), Dark Knight (10000030), Joker (10000071),
/// NightWing (10000114), Shadowblade (10000108).
/// </summary>
internal sealed class SourcePvpBotAi09 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000048, 10000030, 10000071, 10000114, 10000108];

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000048 => 220,
            10000030 => 240,
            10000071 => 330,
            10000114 => 220,
            _ => 200
        };

    public bool HoldStealth(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        bool retreat)
    {
        var self = context.Self;
        if (!Hidden(self))
            return false;

        if (retreat)
            return true;

        double reach = target.Structure || target.Barrier
            ? self.FireRange
            : DesiredRange(self) + 60;

        return SourcePvpBotSkillPolicy.Distance(self.Position, target.Position) > reach;
    }

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets)
    {
        var self = context.Self;

        if (self.TankId is not (10000048 or 10000030 or 10000114) ||
            Hidden(self))
        {
            return [];
        }

        long now = context.Actor?.Arena.Now ?? 0;

        if (self.TankId == 10000114 &&
            context.Actor?.Kit is NightWingSourceKit nw &&
            nw.BotChannelEnd > now)
        {
            return [];
        }

        var pos = self.Position;
        var combat = seen.Where(row => row.IsTank).ToArray();
        double distance = combat.Length > 0
            ? combat.Min(row => SourcePvpBotSkillPolicy.Distance(pos, row.Position))
            : 10000d;

        if (distance < 600 &&
            (recovering ||
             SourcePvpBotSkillPolicy.Incoming(self, bullets, now) ||
             (distance > 300 && distance < 600)))
        {
            return [new(1, pos, self.Id)];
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
        var result = new List<SourcePvpBotSkillChoice>();

        switch (self.TankId)
        {
            case 10000048:
                {
                    if (context.Actor?.Kit is AssassinSourceKit { BotReady: true } or AssassinSourceKit { BotDash: true })
                        return result;

                    bool recast = self.Buffs.Contains(322302);

                    if (!retreat && recast)
                    {
                        var stab = StabChoice(context, seen, destination);
                        if (stab.HasValue)
                        {
                            if (target.Marks == 0 && distance <= 600)
                                result.Add(new(10, destination, target.Id));
                            result.Add(stab.Value);
                        }
                    }
                    else if ((retreat && distance < 420) ||
                             (!retreat && distance > 320 && distance < 550))
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 240, fixedLength: true);

                        if (point.HasValue && !recast)
                            result.Add(new(2, point.Value, target.Id));
                    }

                    if (distance <= 600)
                        result.Add(new(10, destination, target.Id));

                    if (!Hidden(self) && !retreat && distance > 180 && distance <= 300)
                        result.Add(new(1, pos, self.Id));
                    break;
                }

            case 10000030:
                if (context.Actor?.Kit is DarkKnightSourceKit { BotChanneling: true })
                    return result;

                if (distance <= 240 && context.Actor is { } dkActor)
                {
                    var end = dkActor.MoveDestination(
                        pos,
                        SourceMeleeRules.Aimed(
                            pos, SourceGeometry.PointAt(pos, destination, -1), 192, fixedLength: true));

                    if (SourcePvpBotSkillPolicy.Distance(pos, end) >= 72 &&
                        SourcePvpBotSkillPolicy.MobilityGoalOk(context, end) &&
                        SourcePvpBotSkillPolicy.Near(end, seen, 300) <=
                            SourcePvpBotSkillPolicy.Near(pos, seen, 300))
                    {
                        result.Add(new(2, destination, target.Id));
                    }
                }

                if (distance <= 600)
                    result.Add(new(10, destination, target.Id));
                break;

            case 10000071:
                if ((retreat && distance < 450) ||
                    (distance < 230 &&
                     (SourcePvpBotSkillPolicy.Incoming(self, bullets, now) || self.HpRatio < .65)))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, true, 336, blink: true);

                    if (point.HasValue)
                        result.Add(new(10, point.Value, target.Id));
                }

                if (distance <= 600)
                    result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));

                double targetSpeed = Math.Sqrt(
                    target.Velocity.X * target.Velocity.X +
                    target.Velocity.Y * target.Velocity.Y);

                if (distance <= 650 &&
                    (target.HpRatio < .65 ||
                     SourcePvpBotSkillPolicy.Near(target.Position, seen, 180) >= 2 ||
                     targetSpeed > 50))
                {
                    result.Add(new(2, destination, target.Id));
                }
                break;

            case 10000114:
                if (context.Actor?.Kit is NightWingSourceKit { BotReady: true })
                    return result;

                if (self.Buffs.Contains(390204) && distance <= 280 && !blocked)
                    result.Add(new(0, destination, target.Id));

                if (distance <= 480 && (target.HpRatio < .65 || self.HpRatio < .65 || distance < 320))
                    result.Add(new(2, destination, target.Id));

                if (distance <= 408)
                    result.Add(new(10, destination, target.Id));

                if (!Hidden(self) && distance <= 280)
                    result.Add(new(1, pos, self.Id));
                break;

            case 10000108:
                if (context.Actor?.Kit is ShadowbladeSourceKit { BotReady: true } or ShadowbladeSourceKit { BotDash: true })
                    return result;

                if (self.Buffs.Contains(383203) && distance <= self.FireRange)
                    result.Add(new(0, destination, target.Id));

                if (distance <= 216)
                    result.Add(new(10, pos, self.Id));

                if ((retreat && distance < 450) ||
                    (!retreat && distance > 260 && distance < 650))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 720);

                    if (point.HasValue)
                        result.Add(new(2, point.Value, target.Id));
                }

                if ((retreat && distance < 400) ||
                    (!retreat && (distance > 240 || !self.Buffs.Contains(383203))))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 240, blink: true);

                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }
                break;
        }

        return result;
    }

    private static bool Hidden(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000048 => self.Buffs.Contains(322201),
            10000030 => self.Buffs.Contains(305202),
            10000071 => self.Buffs.Contains(451403),
            10000114 => self.Buffs.Contains(390201) || self.Buffs.Contains(390304),
            _ => false
        };

    private static SourcePvpBotSkillChoice? StabChoice(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint cursor)
    {
        if (context.Actor is not { } actor)
            return null;

        var pos = context.Self.Position;
        var tanks = seen
            .Where(row =>
                row.IsTank &&
                SourcePvpBotSkillPolicy.Distance(pos, row.Position) is > 0 and <= 300)
            .ToArray();

        if (tanks.Length == 0)
            return null;

        var close = tanks
            .Where(row => SourcePvpBotSkillPolicy.Distance(cursor, row.Position) <= 72)
            .ToArray();

        var chosen = close.Length > 0
            ? close
                .OrderBy(row => SourcePvpBotSkillPolicy.Distance(cursor, row.Position))
                .ThenBy(row => SourcePvpBotSkillPolicy.Distance(pos, row.Position))
                .ThenBy(row => row.Id)
                .First()
            : tanks
                .OrderBy(row => row.HpRatio)
                .ThenBy(row => SourcePvpBotSkillPolicy.Distance(pos, row.Position))
                .ThenBy(row => row.Id)
                .First();

        double dist = SourcePvpBotSkillPolicy.Distance(pos, chosen.Position);
        var end = actor.MoveDestination(
            chosen.Position,
            SourceMeleeRules.Aimed(pos, chosen.Position, dist + 240d, fixedLength: true));

        if (!SourcePvpBotSkillPolicy.MobilityGoalOk(context, end) ||
            SourcePvpBotSkillPolicy.Near(end, seen, 360) > SourcePvpBotSkillPolicy.Friends(context, end) + 1)
        {
            return null;
        }

        return new(2, cursor, chosen.Id);
    }
}
