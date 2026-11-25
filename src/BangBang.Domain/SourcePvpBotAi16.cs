namespace BangBang.Domain;

/// <summary>
/// bot_ai16.py: Time Hunter (10000050), Stone God (10000109),
/// Strange (10000083), Doraemon (10000080).
/// </summary>
internal sealed class SourcePvpBotAi16 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000050, 10000109, 10000083, 10000080];

    public bool PrefersSlot10LastStand(int tankId) => true;

    public bool CanRecover(SourcePvpBotSkillContext context) =>
        context.Self.TankId switch
        {
            10000109 => context.Actor?.Kit is not (StoneGodSourceKit { BotBurrow: not null } or StoneGodSourceKit { BotAttach: true }),
            10000080 => !context.Self.Buffs.Contains(354121),
            _ => true
        };

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000050 => 200,
            10000109 => 155,
            10000083 => 320,
            _ => 370
        };

    public int DesiredRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId == 10000083 &&
        context.Actor?.Kit is StrangeSourceKit { BotShadow: not null }
            ? 125
            : DesiredRange(context.Self);

    public bool HoldStealth(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        bool retreat) =>
        context.Self.TankId == 10000080 &&
        retreat &&
        context.Self.Buffs.Contains(354121);

    internal static bool MustTravel(SourcePvpBotSkillContext context) =>
        context.Objective is "flag_hold" or "bomb_escort" or "bomb_intercept" or "survive" or "base_defend" &&
        context.Goal.HasValue &&
        SourcePvpBotSkillPolicy.Distance(context.Self.Position, context.Goal.Value) > 144d;

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets)
    {
        var self = context.Self;
        var pos = self.Position;
        long now = context.Actor?.Arena.Now ?? 0;

        if (IsBusy(context, now))
            return [];

        switch (self.TankId)
        {
            case 10000050:
                {
                    var th = context.Actor?.Kit as TimeHunterSourceKit;
                    if (th is { BotChannel: true })
                        return [];

                    if (recovering || self.HpRatio < .4)
                    {
                        var point = WarpPoint(context, seen, now, target: null, retreat: true);
                        if (point.HasValue)
                            return [new(10, point.Value, self.Id)];
                    }

                    if (th is not { BotRewind: true } &&
                        self.HpRatio >= .55 &&
                        !MustTravel(context) &&
                        (SourcePvpBotSkillPolicy.Near(pos, seen, 264) > 0 ||
                         SourcePvpBotSkillPolicy.Incoming(self, bullets, now)))
                    {
                        return [new(1, pos, self.Id)];
                    }

                    return [];
                }

            case 10000109:
                {
                    var stone = context.Actor?.Kit as StoneGodSourceKit;
                    if (stone is { BotAttach: true } or { BotDash: true })
                        return [];

                    if (stone is { BotBurrow: { } burrow })
                    {
                        if (now < burrow.Begin + 1000 || now >= burrow.PhaseEnd)
                            return [];

                        if (recovering || self.HpRatio < .4 || MustTravel(context))
                        {
                            var aim = SourcePvpBotSkillPolicy.AimInRange(pos, context.Goal ?? pos, 480);
                            var end = RetreatPoint(context, seen, aim);
                            if (end.HasValue)
                                return [new(1, end.Value, self.Id)];
                        }
                        else if (seen.Count > 0 && self.HpRatio >= .5)
                        {
                            var nearest = seen.MinBy(s => SourcePvpBotSkillPolicy.Distance(pos, s.Position))!;
                            var point = SourcePvpBotSkillPolicy.Mobility(
                                context, nearest, seen, nearest.Position, false, 480, blink: true);
                            if (point.HasValue &&
                                SourcePvpBotSkillPolicy.Distance(
                                    context.BlinkDestination(pos, point.Value),
                                    nearest.Position) <= 168)
                            {
                                return [new(1, point.Value, nearest.Id)];
                            }
                        }

                        return [];
                    }

                    if (self.HpRatio < .4 ||
                        (self.HpRatio < .7 && seen.Count == 0 && !MustTravel(context)))
                    {
                        return [new(1, pos, self.Id)];
                    }

                    if (stone is not { BotStormCount: not null } && context.Actor is { } actor)
                    {
                        var liveAllies = actor.Arena.Actors
                            .Where(a => a.Alive && a.Camp == self.Camp && a.Info.Summon is null)
                            .OrderBy(SourcePvpBotSkillPolicy.Ratio)
                            .ToArray();

                        foreach (var ally in liveAllies)
                        {
                            if (ally.Id == self.Id ||
                                SourcePvpBotSkillPolicy.Ratio(ally) >= .65 ||
                                SourcePvpBotSkillPolicy.Near(ally.PositionAt(now), seen, 300) == 0)
                            {
                                continue;
                            }

                            var point = AttachDirection(context, liveAllies, seen, ally.PositionAt(now), ally.Id, now);
                            if (point.HasValue)
                                return [new(2, point.Value, ally.Id)];
                        }
                    }

                    return [];
                }

            case 10000083:
                if (context.Actor?.Kit is StrangeSourceKit { BotShadow: not null } &&
                    (recovering || self.HpRatio < .4 || MustTravel(context)))
                {
                    var point = ShadowReturn(context, seen, now);
                    if (point.HasValue)
                        return [new(1, point.Value, self.Id)];
                }

                return [];

            case 10000080:
                if (self.Buffs.Contains(354121))
                    return [];

                var portal = RescuePortal(context, seen, now);
                if (portal.HasValue)
                    return [portal.Value];

                if (context.Actor is { } doraActor)
                {
                    var injured = doraActor.Arena.Actors
                        .Where(a =>
                            a.Alive &&
                            a.Camp == self.Camp &&
                            a.Info.Summon is null &&
                            !a.Kit.EffectsBlocked &&
                            !a.HasBuff(354209, now) &&
                            SourcePvpBotSkillPolicy.Ratio(a) < .65 &&
                            SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 480)
                        .ToArray();

                    if (injured.Length > 0)
                    {
                        var ally = injured.MinBy(SourcePvpBotSkillPolicy.Ratio)!;
                        return [new(1, ally.PositionAt(now), ally.Id)];
                    }
                }

                return [];

            default:
                return [];
        }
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
        if (IsBusy(context, now))
            return [];

        var self = context.Self;
        var pos = self.Position;
        double distance = SourcePvpBotSkillPolicy.Distance(pos, target.Position);
        var result = new List<SourcePvpBotSkillChoice>();

        switch (self.TankId)
        {
            case 10000050:
                {
                    var th = context.Actor?.Kit as TimeHunterSourceKit;
                    if (th is { BotChannel: true })
                        return result;

                    var warp = WarpPoint(context, seen, now, target, retreat);
                    if (warp.HasValue)
                        result.Add(new(10, warp.Value, target.Id));

                    if (th is not { BotWorm: not null } && distance <= 480)
                    {
                        var aim = SourcePvpBotSkillPolicy.AimInRange(
                            pos, retreat ? (context.Goal ?? destination) : destination, 480);
                        result.Add(new(10, aim, target.Id));
                    }

                    if (distance <= 264 && !retreat && !MustTravel(context))
                        result.Add(new(2, pos, self.Id));
                    break;
                }

            case 10000109:
                {
                    var stone = context.Actor?.Kit as StoneGodSourceKit;
                    if (stone is { BotBurrow: not null } or { BotAttach: true } or { BotDash: true })
                        return result;

                    if (stone is { BotStormCount: 5 })
                    {
                        if (distance <= 480)
                            result.Add(new(10, destination, target.Id));
                    }
                    else if (stone is not { BotStormCount: not null } && distance <= 192)
                    {
                        result.Add(new(10, pos, self.Id));
                    }

                    if (stone is not { BotStormCount: not null } &&
                        !retreat &&
                        !target.Objective &&
                        context.Actor is { } actor)
                    {
                        var liveAllies = actor.Arena.Actors
                            .Where(a => a.Alive && a.Camp == self.Camp && a.Info.Summon is null)
                            .ToArray();
                        var point = AttachDirection(context, liveAllies, seen, destination, target.Id, now);
                        if (point.HasValue)
                            result.Add(new(2, point.Value, target.Id));
                    }
                    break;
                }

            case 10000083:
                {
                    var strange = context.Actor?.Kit as StrangeSourceKit;
                    if (target.Marks > 0 && self.Buffs.Contains(357406) && distance <= 600 && !blocked)
                        result.Add(new(0, destination, target.Id));

                    if (strange is not { BotShadow: not null })
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 600, blink: true);
                        if (point.HasValue)
                            result.Add(new(1, point.Value, target.Id));
                    }
                    else if (retreat)
                    {
                        var point = ShadowReturn(context, seen, now);
                        if (point.HasValue)
                            result.Add(new(1, point.Value, target.Id));
                    }

                    if (distance <= 600)
                    {
                        if (!retreat)
                            result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));

                        result.Add(new(10, destination, target.Id));
                    }
                    break;
                }

            case 10000080:
                if (HoldStealth(context, target, retreat))
                    return result;

                if (distance <= 480)
                {
                    var aim = SourcePvpBotSkillPolicy.AimInRange(pos, destination, 480);
                    if ((target.Marks & 1) != 0)
                        result.Add(new(2, aim, target.Id));

                    result.Add(new(1, aim, target.Id));
                    result.Add(new(2, aim, target.Id));
                }
                break;
        }

        return result;
    }

    private static bool IsBusy(SourcePvpBotSkillContext context, long now)
    {
        if (context.Actor is { } actor && now < actor.ForcedUntil)
            return true;

        return context.Actor?.Kit switch
        {
            TimeHunterSourceKit t => t.BotReady,
            StoneGodSourceKit s => s.BotReady,
            StrangeSourceKit st => st.BotReady,
            DoraemonSourceKit d => d.BotReady,
            _ => false
        };
    }

    private static MapPoint? RetreatPoint(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint point)
    {
        var pos = context.Self.Position;
        var end = context.BlinkDestination(pos, point);

        if (SourcePvpBotSkillPolicy.Distance(pos, end) < 72d ||
            !SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, end))
        {
            return null;
        }

        var goal = context.Goal ?? pos;
        bool closer = SourcePvpBotSkillPolicy.Distance(end, goal) <=
                      SourcePvpBotSkillPolicy.Distance(pos, goal) - 72d;
        bool safer = seen.Count > 0 &&
                     seen.Min(s => SourcePvpBotSkillPolicy.Distance(end, s.Position)) >=
                     seen.Min(s => SourcePvpBotSkillPolicy.Distance(pos, s.Position)) + 96d;

        if (!closer && !safer)
            return null;

        if (SourcePvpBotSkillPolicy.Near(end, seen, 300) > SourcePvpBotSkillPolicy.Near(pos, seen, 300))
            return null;

        return end;
    }

    private static MapPoint? WarpPoint(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        long now,
        SourcePvpBotTargetObservation? target,
        bool retreat)
    {
        if (context.Actor?.Kit is not TimeHunterSourceKit { BotWorm: { } worm } ||
            worm.Used ||
            now < worm.Begin + 300 ||
            now >= worm.Begin + 3500 ||
            !context.Self.Buffs.Contains(325502))
        {
            return null;
        }

        var pos = context.Self.Position;
        if (SourcePvpBotSkillPolicy.Distance(pos, worm.Position) > 600d)
            return null;

        if (retreat)
            return RetreatPoint(context, seen, worm.Position);

        var end = context.BlinkDestination(pos, worm.Position);
        if (target is not null &&
            context.Self.HpRatio >= .5 &&
            SourcePvpBotSkillPolicy.Distance(end, target.Position) <= 200d &&
            SourcePvpBotSkillPolicy.Distance(end, target.Position) <=
            SourcePvpBotSkillPolicy.Distance(pos, target.Position) - 72d &&
            SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, end))
        {
            return end;
        }

        return null;
    }

    private static MapPoint? ShadowReturn(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        long now)
    {
        if (context.Actor is not { Kit: StrangeSourceKit { BotShadow: { } shadow } } actor ||
            now < shadow.Begin + 1000)
        {
            return null;
        }

        var clone = actor.Arena.Actor(shadow.Id);
        if (clone?.Alive != true)
            return null;

        return RetreatPoint(context, seen, clone.PositionAt(now));
    }

    private static MapPoint? AttachDirection(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourceActorState> allies,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint point,
        int targetId,
        long now)
    {
        if (context.Actor is not { } actor)
            return null;

        var pos = context.Self.Position;
        var end = actor.MoveDestination(pos, SourceMeleeRules.Aimed(pos, point, 480, fixedLength: true));

        var candidates = new List<(int Id, MapPoint Position)>();
        foreach (var ally in allies)
        {
            if (ally.Id == context.Self.Id ||
                !ally.Alive ||
                ally.Untargetable ||
                ally.Kit is StoneGodSourceKit { BotAttach: true })
            {
                continue;
            }

            candidates.Add((ally.Id, ally.PositionAt(now)));
        }

        foreach (var enemy in seen)
        {
            if (!enemy.Objective && !enemy.Structure && !enemy.Barrier)
                candidates.Add((enemy.Id, enemy.Position));
        }

        var first = candidates
            .Select(c => (Hit: SourceGeometry.CircleContact(pos, end, c.Position, c.Position), c.Id, c.Position))
            .Where(c => c.Hit.HasValue)
            .OrderBy(c => c.Hit!.Value)
            .ThenBy(c => c.Id)
            .FirstOrDefault();

        if (!first.Hit.HasValue ||
            first.Id != targetId ||
            !SourcePvpBotSkillPolicy.MobilityGoalOk(context, first.Position) ||
            !SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, first.Position))
        {
            return null;
        }

        return point;
    }

    private static SourcePvpBotSkillChoice? RescuePortal(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        long now)
    {
        if (context.Actor is not { Kit: DoraemonSourceKit { BotHasPortals: false } } actor)
            return null;

        var self = context.Self;
        var pos = self.Position;
        var threats = seen.Where(s => !s.Objective).ToArray();

        if (threats.Length == 0 || SourcePvpBotSkillPolicy.Near(pos, threats, 300) > 0)
            return null;

        double selfMinThreat = threats.Min(s => SourcePvpBotSkillPolicy.Distance(pos, s.Position));
        var candidates = new List<(double Ratio, int Id, MapPoint Point)>();

        foreach (var ally in actor.Arena.Actors)
        {
            if (ally.Id == self.Id ||
                !ally.Alive ||
                ally.Camp != self.Camp ||
                ally.Info.Summon is not null ||
                ally.Untargetable)
            {
                continue;
            }

            double allyRatio = SourcePvpBotSkillPolicy.Ratio(ally);
            if (allyRatio >= .4)
                continue;

            var p = ally.PositionAt(now);
            double dist = SourcePvpBotSkillPolicy.Distance(pos, p);
            if (dist < 144 || dist > 600 || SourcePvpBotSkillPolicy.Near(p, threats, 300) == 0)
                continue;

            double allyMinThreat = threats.Min(s => SourcePvpBotSkillPolicy.Distance(p, s.Position));
            if (selfMinThreat < allyMinThreat + 144d)
                continue;

            if (context.Objective is "flag_hold" or "bomb_escort" or "bomb_intercept" or "survive" or "base_defend")
            {
                var goal = context.Goal ?? pos;
                if (SourcePvpBotSkillPolicy.Distance(p, goal) <= 144d &&
                    SourcePvpBotSkillPolicy.Distance(pos, goal) > 144d)
                {
                    continue;
                }
            }

            var free = actor.Arena.FreePosition(p, now);
            if (!free.HasValue || SourcePvpBotSkillPolicy.Distance(free.Value, p) > 60d)
                continue;

            candidates.Add((allyRatio, ally.Id, free.Value));
        }

        if (candidates.Count == 0)
            return null;

        var best = candidates.OrderBy(c => c.Ratio).ThenBy(c => c.Id).First();
        return new(10, best.Point, best.Id);
    }
}