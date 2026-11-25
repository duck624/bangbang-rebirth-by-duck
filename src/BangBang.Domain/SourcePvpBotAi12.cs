namespace BangBang.Domain;

/// <summary>
/// bot_ai12.py: Angel (10000061), Hades (10000092),
/// Naruto (10000044), Sasuke (10000093).
/// </summary>
internal sealed class SourcePvpBotAi12 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000061, 10000092, 10000044, 10000093];

    public bool PrefersSlot10LastStand(int tankId) =>
        tankId is 10000044 or 10000093;

    public int BasicRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId == 10000092 &&
        context.Actor?.Kit is HadesSourceKit { BotMelee: true }
            ? 168
            : context.Self.FireRange;

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000092 => 330,
            10000061 => 300,
            10000044 => Math.Min(380, self.FireRange - 36),
            _ => Math.Min(280, self.FireRange - 36)
        };

    public int DesiredRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId switch
        {
            10000092 => context.Actor?.Kit is HadesSourceKit { BotMelee: true } ? 120 : 330,
            10000061 => context.Actor?.Kit is AngelSourceKit { BotFallen: true } ? 190 : 300,
            10000044 => Math.Min(380, BasicRange(context) - 36),
            _ => Math.Min(280, BasicRange(context) - 36)
        };

    public bool HoldStealth(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        bool retreat) =>
        context.Self.TankId == 10000093 &&
        retreat &&
        context.Self.Buffs.Contains(368403);

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets)
    {
        var self = context.Self;
        var pos = self.Position;
        long now = context.Actor?.Arena.Now ?? 0;

        switch (self.TankId)
        {
            case 10000061:
                {
                    var angel = context.Actor?.Kit as AngelSourceKit;
                    if (angel is { BotReady: true } or { BotSanctuary: true })
                        return [];

                    if (angel is not { BotFallen: true })
                    {
                        var result = new List<SourcePvpBotSkillChoice>();
                        var liveAllies = context.Actor is { } actor
                            ? actor.Arena.Actors
                                .Where(a => a.Alive && a.Camp == self.Camp && a.Info.Summon is null)
                                .ToArray()
                            : Array.Empty<SourceActorState>();

                        bool wounded = liveAllies.Any(a =>
                            SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 240 &&
                            SourcePvpBotSkillPolicy.Ratio(a) < .6);

                        if ((wounded && SourcePvpBotSkillPolicy.Near(pos, seen, 480) > 0) ||
                            (self.HpRatio < .45 && SourcePvpBotSkillPolicy.Near(pos, seen, 360) > 0))
                        {
                            result.Add(new(2, pos, self.Id));
                        }

                        if (self.HpRatio < .85 ||
                            liveAllies.Any(a =>
                                SourcePvpBotSkillPolicy.Ratio(a) < .8 &&
                                SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 336))
                        {
                            result.Add(new(1, pos, self.Id));
                        }

                        return result;
                    }

                    if ((recovering || self.HpRatio < .45) && seen.Count > 0)
                    {
                        var nearest = seen.MinBy(s => SourcePvpBotSkillPolicy.Distance(pos, s.Position))!;
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, nearest, seen, nearest.Position, true, 360, fixedLength: true);
                        if (point.HasValue)
                            return [new(10, point.Value, nearest.Id)];
                    }

                    return [];
                }

            case 10000092:
                if (context.Actor?.Kit is HadesSourceKit { BotReady: true } or HadesSourceKit { BotVanish: true })
                    return [];

                if (context.Actor?.Kit is HadesSourceKit { BotMelee: true } &&
                    (recovering || self.HpRatio < .28))
                {
                    return [new(10, pos, self.Id)];
                }

                return [];

            case 10000093:
                if (context.Actor?.Kit is SasukeSourceKit { BotReady: true } or SasukeSourceKit { BotDash: true })
                    return [];

                if (!self.Buffs.Contains(368403) &&
                    !self.Buffs.Contains(368404) &&
                    !self.Buffs.Contains(368401) &&
                    SourcePvpBotSkillPolicy.Near(pos, seen, 480) > 0 &&
                    (self.HpRatio < .75 || SourcePvpBotSkillPolicy.Near(pos, seen, 280) > 0))
                {
                    return [new(10, pos, self.Id)];
                }

                return [];

            default:
                return [];
        }
    }

    public IReadOnlyList<SourcePvpBotSkillChoice> StructureChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        MapPoint destination,
        bool retreat)
    {
        if (context.Self.TankId == 10000044 &&
            context.Actor?.Kit is not NarutoSourceKit { BotShots: > 0 } &&
            context.Self.Mp >= 25)
        {
            return [new(1, destination, target.Id)];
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
            case 10000061:
                {
                    var angel = context.Actor?.Kit as AngelSourceKit;
                    if (angel is { BotReady: true } or { BotSanctuary: true } ||
                        (context.Actor?.Motion is { Kind: not 0 } motion && motion.End > now))
                    {
                        return result;
                    }

                    if (angel is { BotFallen: true })
                    {
                        if (distance <= 216)
                            result.Add(new(2, pos, self.Id));

                        if (distance <= 408)
                            result.Add(new(1, destination, target.Id));
                    }
                    else
                    {
                        if (distance <= 336)
                            result.Add(new(1, pos, self.Id));

                        if (!retreat && self.HpRatio > .65 && distance > 240 && distance < 550)
                        {
                            var point = SourcePvpBotSkillPolicy.Mobility(
                                context, target, seen, destination, false, 360, fixedLength: true);
                            if (point.HasValue)
                                result.Add(new(10, point.Value, target.Id));
                        }
                    }
                    break;
                }

            case 10000092:
                {
                    var hades = context.Actor?.Kit as HadesSourceKit;
                    if (hades is { BotReady: true } or { BotVanish: true })
                        return result;

                    if (hades is { BotMelee: true })
                    {
                        if (!retreat && distance <= 192)
                            result.Add(new(1, destination, target.Id));

                        if (retreat || distance > 360)
                            result.Add(new(10, pos, self.Id));
                    }
                    else
                    {
                        if (distance <= 480)
                            result.Add(new(1, destination, target.Id));

                        if (!retreat && distance <= 180 && self.HpRatio > .35)
                            result.Add(new(10, pos, self.Id));
                    }

                    if (!retreat && distance > 180 && distance <= 480 &&
                        (target.Marks > 0 ||
                         SourcePvpBotSkillPolicy.Near(target.Position, seen, 264) >= 2 ||
                         target.HpRatio < .5))
                    {
                        var end = context.BlinkDestination(pos, target.Position);
                        if (SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, end))
                            result.Add(new(2, destination, target.Id));
                    }
                    break;
                }

            case 10000044:
                {
                    var naruto = context.Actor?.Kit as NarutoSourceKit;
                    if (naruto is { BotReady: true } or { BotDash: true })
                        return result;

                    int shots = naruto?.BotShots ?? 0;

                    if (shots > 0 && self.Buffs.Contains(318201) && distance <= BasicRange(context))
                        result.Add(new(0, destination, target.Id));

                    if (distance <= BasicRange(context) && shots == 0)
                        result.Add(new(1, destination, target.Id));

                    if (distance <= 600 &&
                        (SourcePvpBotSkillPolicy.Near(target.Position, seen, 144) >= 2 ||
                         target.HpRatio < .65 ||
                         distance < 420))
                    {
                        result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));
                    }

                    if (retreat || (distance > 190 && distance <= 480))
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 480);
                        if (point.HasValue)
                        {
                            double length = Math.Max(1d, SourcePvpBotSkillPolicy.Distance(pos, point.Value));
                            double dx = (point.Value.X - pos.X) / length;
                            double dy = (point.Value.Y - pos.Y) / length;
                            var requestedBack = new MapPoint(
                                target.Position.X - 240d * dx,
                                target.Position.Y - 240d * dy);
                            var back = context.Actor is { } actor
                                ? actor.MoveDestination(target.Position, requestedBack)
                                : requestedBack;

                            if (retreat || SourcePvpBotSkillPolicy.MobilityGoalOk(context, back))
                                result.Add(new(10, point.Value, target.Id));
                        }
                    }
                    break;
                }

            case 10000093:
                {
                    if (context.Actor?.Kit is SasukeSourceKit { BotReady: true } or SasukeSourceKit { BotDash: true })
                        return result;

                    if (HoldStealth(context, target, retreat))
                        return result;

                    var counter = CounterChoice(context, seen, retreat);
                    if (counter.HasValue)
                        result.Add(counter.Value);

                    if (self.Buffs.Contains(368304) && distance <= 600)
                    {
                        result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));
                    }
                    else if (!self.Buffs.Contains(368301) &&
                             self.Mp >= 100 &&
                             (distance <= 192 ||
                              (SourcePvpBotSkillPolicy.Near(pos, seen, 360) >= 2 && self.HpRatio < .6)))
                    {
                        result.Add(new(2, pos, self.Id));
                    }

                    if (retreat || (distance > 200 && distance <= 560))
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 432, fixedLength: true);
                        if (point.HasValue)
                            result.Add(new(1, point.Value, target.Id));
                    }
                    break;
                }
        }

        return result;
    }

    private static SourcePvpBotSkillChoice? CounterChoice(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool retreat)
    {
        var self = context.Self;
        if (retreat ||
            !self.Buffs.Contains(368404) ||
            context.Actor?.Kit is not SasukeSourceKit { BotCounter: { } mark })
        {
            return null;
        }

        var pos = self.Position;
        var target = seen.FirstOrDefault(row =>
            row.Id == mark.TargetId &&
            row.Generation == mark.TargetGeneration &&
            row.Marks > 0 &&
            SourcePvpBotSkillPolicy.Distance(pos, row.Position) <= 720);

        if (target is null)
            return null;

        double length = Math.Max(
            1d,
            Math.Sqrt(mark.Vector.X * mark.Vector.X + mark.Vector.Y * mark.Vector.Y));
        var requested = new MapPoint(
            Math.Round(target.Position.X - 72d * mark.Vector.X / length, MidpointRounding.ToEven),
            Math.Round(target.Position.Y - 72d * mark.Vector.Y / length, MidpointRounding.ToEven));
        var end = context.BlinkDestination(pos, requested);

        return SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, end)
            ? new(10, target.Position, target.Id)
            : null;
    }
}