namespace BangBang.Domain;

/// <summary>
/// bot_ai02.py: Groot (10000002), Hồ Lô (10000037),
/// Baymax (10000073), Athena (10000085).
/// </summary>
internal sealed class SourcePvpBotAi02 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000002, 10000037, 10000073, 10000085];

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        Math.Min(420, self.FireRange - 36);

    public int DesiredRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId switch
        {
            10000002 => context.Actor?.Kit is GrootSourceKit { BotDrain: true } ? 155 : 300,
            10000073 => context.Actor?.Kit is BaymaxSourceKit { BotForm: true } ? 100 : 350,
            _ => DesiredRange(context.Self)
        };

    public bool AllowBackpedal(SourcePvpBotSkillSelf self, int desiredRange) =>
        desiredRange >= 200;

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering)
    {
        if (context.Actor is not { Alive: true } actor)
            return [];

        long now = actor.Arena.Now;
        var pos = actor.PositionAt(now);

        if (actor.Kit is BaymaxSourceKit { BotLinkTarget: { } linkId })
        {
            var linked = actor.Arena.Actor(linkId);
            if (linked is not null &&
                ((context.Self.HpRatio > .97 && SourcePvpBotSkillPolicy.Ratio(linked) > .97) ||
                 actor.Mp < 10))
            {
                return [new(10, pos, linked.Id)];
            }
        }

        if (actor.Kit is BaymaxSourceKit { BotReady: true } or BaymaxSourceKit { BotDash: true } ||
            actor.Kit is AthenaSourceKit { BotReady: true })
        {
            return [];
        }

        var result = new List<SourcePvpBotSkillChoice>();
        var allies = Friends(actor, now, context.Self.TankId == 10000073 ? 1200 : 600);

        switch (context.Self.TankId)
        {
            case 10000002:
                {
                    var point = FieldPoint(actor, allies, seen, now, 360);
                    if (point.HasValue && actor.Kit is GrootSourceKit { BotHasFields: false })
                        result.Add(new(2, point.Value, 0));
                    break;
                }

            case 10000037:
                {
                    var point = FieldPoint(actor, allies, seen, now, 480);
                    if (point.HasValue)
                        result.Add(new(2, point.Value, 0));

                    var eligible = allies
                        .Where(a =>
                            SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 480 &&
                            !a.HasBuff(311201, now) &&
                            (SourcePvpBotSkillPolicy.Ratio(a) < .85 ||
                             Threats(a.PositionAt(now), seen, 360) > 0))
                        .ToArray();

                    if (eligible.Length > 0)
                    {
                        var target = eligible
                            .OrderBy(a =>
                                SourcePvpBotSkillPolicy.Ratio(a) -
                                .12 * Threats(a.PositionAt(now), seen, 240))
                            .ThenBy(a => a.Id)
                            .First();

                        result.Add(new(1, target.PositionAt(now), target.Id));
                    }
                    break;
                }

            case 10000073:
                {
                    var baymax = (BaymaxSourceKit)actor.Kit;
                    var others = allies.Where(a => a != actor).ToArray();

                    var rescue = others
                        .Where(a =>
                            Threats(a.PositionAt(now), seen, 360) > 0 &&
                            SourcePvpBotSkillPolicy.Ratio(a) < .65 &&
                            (context.Self.HpRatio >= .35 ||
                             Threats(a.PositionAt(now), seen, 240) < Threats(pos, seen, 240)))
                        .ToArray();

                    var escape = others
                        .Where(a =>
                            context.Self.HpRatio < .4 &&
                            Threats(pos, seen, 300) > 0 &&
                            SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) >= 180 &&
                            Threats(a.PositionAt(now), seen, 420) == 0)
                        .ToArray();

                    var dashList = rescue.Length > 0 ? rescue : escape;

                    if (!baymax.BotForm && dashList.Length > 0)
                    {
                        var target = dashList
                            .OrderBy(SourcePvpBotSkillPolicy.Ratio)
                            .ThenBy(a => SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)))
                            .ThenBy(a => a.Id)
                            .First();

                        result.Add(new(2, target.PositionAt(now), target.Id));
                    }

                    if (!baymax.BotLinkTarget.HasValue && actor.Mp >= 30)
                    {
                        var eligible = others
                            .Where(a =>
                                SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 336 &&
                                (SourcePvpBotSkillPolicy.Ratio(a) < .8 || context.Self.HpRatio < .8))
                            .ToArray();

                        if (eligible.Length > 0)
                        {
                            var target = eligible
                                .OrderBy(SourcePvpBotSkillPolicy.Ratio)
                                .ThenBy(a => SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)))
                                .ThenBy(a => a.Id)
                                .First();

                            result.Add(new(10, target.PositionAt(now), target.Id));
                        }
                    }
                    break;
                }

            case 10000085:
                {
                    var eligible = allies
                        .Where(a => SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 480)
                        .ToArray();

                    var urgent = eligible
                        .Where(a =>
                            SourcePvpBotSkillPolicy.Ratio(a) < .32 &&
                            !a.HasBuff(359301, now) &&
                            Threats(a.PositionAt(now), seen, 480) > 0)
                        .ToArray();

                    if (urgent.Length > 0)
                    {
                        var target = urgent
                            .OrderBy(SourcePvpBotSkillPolicy.Ratio)
                            .ThenBy(a => a.Id)
                            .First();

                        result.Add(new(2, target.PositionAt(now), target.Id));
                    }

                    var shield = eligible
                        .Where(a =>
                            !a.HasBuff(359201, now) &&
                            (Controlled(a, now) ||
                             SourcePvpBotSkillPolicy.Ratio(a) < .72 ||
                             (SourcePvpBotSkillPolicy.Ratio(a) < .9 &&
                              Threats(a.PositionAt(now), seen, 360) > 0)))
                        .ToArray();

                    if (shield.Length > 0)
                    {
                        var target = shield
                            .OrderBy(a =>
                                SourcePvpBotSkillPolicy.Ratio(a) -
                                (Controlled(a, now) ? .25 : 0d))
                            .ThenBy(a => a.Id)
                            .First();

                        result.Add(new(1, target.PositionAt(now), target.Id));
                    }
                    break;
                }
        }

        return result;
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
            case 10000002:
                if (distance <= 192 && context.Actor?.Kit is GrootSourceKit { BotDrain: false })
                    result.Add(new(10, pos, self.Id));
                if (distance <= 480)
                    result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 480), target.Id));
                if (distance <= 550 &&
                    (target.HpRatio < .55 || Threats(target.Position, seen, 240) >= 2))
                {
                    result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 360), 0));
                }
                break;

            case 10000037:
                if (!blocked && !retreat && distance <= 650 && context.Actor is { } hulu)
                {
                    var point = TurretPoint(hulu, target.Position, now);
                    if (point.HasValue)
                        result.Add(new(10, point.Value, 0));
                }
                break;

            case 10000073:
                if (distance <= 600)
                    result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));

                if (!retreat &&
                    context.Actor is { } baymaxActor &&
                    baymaxActor.Kit is BaymaxSourceKit { BotForm: false } &&
                    self.HpRatio > .55)
                {
                    var front = Friends(baymaxActor, now, 1200)
                        .Where(a =>
                            a != baymaxActor &&
                            SourcePvpBotSkillPolicy.Distance(a.PositionAt(now), target.Position) <= 216)
                        .ToArray();

                    if (front.Length > 0)
                    {
                        var ally = front
                            .OrderBy(a => SourcePvpBotSkillPolicy.Distance(a.PositionAt(now), target.Position))
                            .ThenBy(a => a.Id)
                            .First();

                        result.Add(new(2, ally.PositionAt(now), ally.Id));
                    }
                }
                break;

            case 10000085:
                if (distance <= 600 &&
                    self.Mp >= 50 &&
                    context.Actor?.Kit is AthenaSourceKit { BotRCount: > 0 } &&
                    (self.Mp >= 100 || target.HpRatio < .65 || retreat))
                {
                    result.Add(new(10, pos, target.Id));
                }
                break;
        }

        return result;
    }

    public MapPoint? AdjustGoal(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint? goal,
        bool recovering)
    {
        if (recovering ||
            context.Actor is not { Alive: true } actor ||
            context.Objective is "flag_hold" or "survive" or "base_defend" or
                "bomb_escort" or "bomb_intercept")
        {
            return goal;
        }

        long now = actor.Arena.Now;
        var pos = actor.PositionAt(now);

        if (actor.Kit is BaymaxSourceKit { BotLinkTarget: { } linkId })
        {
            var linked = actor.Arena.Actor(linkId);
            if (linked?.Alive == true &&
                (SourcePvpBotSkillPolicy.Ratio(linked) < .95 || context.Self.HpRatio < .95))
            {
                var point = linked.PositionAt(now);
                double dist = SourcePvpBotSkillPolicy.Distance(pos, point);

                if (dist > 240 && Threats(point, seen, 240) <= Threats(pos, seen, 240))
                    return SourceGeometry.PointAt(point, pos, 192d / Math.Max(1d, dist));
            }
        }

        if (seen.Count > 0)
            return goal;

        var wounded = Friends(actor, now, 600)
            .Where(a => a != actor && SourcePvpBotSkillPolicy.Ratio(a) < .6)
            .ToArray();

        if (wounded.Length > 0)
        {
            var target = wounded
                .OrderBy(SourcePvpBotSkillPolicy.Ratio)
                .ThenBy(a => a.Id)
                .First();

            var point = target.PositionAt(now);
            double dist = SourcePvpBotSkillPolicy.Distance(pos, point);

            if (dist > 300)
                return SourceGeometry.PointAt(point, pos, 240d / dist);
        }

        return goal;
    }

    private static SourceActorState[] Friends(
        SourceActorState actor,
        long now,
        double radius)
    {
        var pos = actor.PositionAt(now);

        return actor.Arena.Actors
            .Where(a =>
                a.Alive &&
                a.Camp == actor.Camp &&
                a.Info.Summon is null &&
                !a.Untargetable &&
                SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= radius)
            .ToArray();
    }

    private static int Threats(
        MapPoint pos,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        double radius = 360) =>
        seen.Count(row =>
            !row.Barrier && SourcePvpBotSkillPolicy.Distance(pos, row.Position) <= radius);

    private static bool Controlled(SourceActorState actor, long now) =>
        actor.Arena.Controls.Types(actor.ControlState(), now)
            .Any(t => t is 30 or 35 or 36 or 62 or 66);

    private static MapPoint? FieldPoint(
        SourceActorState actor,
        SourceActorState[] allies,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        long now,
        double reach)
    {
        var pos = actor.PositionAt(now);
        var points = allies
            .Select(a => SourcePvpBotSkillPolicy.AimInRange(pos, a.PositionAt(now), reach))
            .Prepend(pos);

        MapPoint? best = null;
        double bestScore = double.NegativeInfinity;
        double bestNegDist = double.NegativeInfinity;

        foreach (var point in points)
        {
            if (!actor.Arena.Map.Inside(point))
                continue;

            var covered = allies
                .Where(a => SourcePvpBotSkillPolicy.Distance(point, a.PositionAt(now)) <= 240)
                .ToArray();
            var wounded = covered
                .Where(a => SourcePvpBotSkillPolicy.Ratio(a) < .8)
                .ToArray();
            int pressure = Threats(point, seen, 264);

            if (!(wounded.Length >= 2 ||
                  wounded.Any(a => SourcePvpBotSkillPolicy.Ratio(a) < .55) ||
                  (pressure >= 2 && covered.Length >= 2)))
            {
                continue;
            }

            double score = covered.Sum(a =>
                (1d - SourcePvpBotSkillPolicy.Ratio(a)) * 4d +
                (Controlled(a, now) ? 1d : 0d)) + pressure * .35;
            double negDist = -SourcePvpBotSkillPolicy.Distance(pos, point);

            if (best is null ||
                score > bestScore ||
                (score == bestScore && negDist > bestNegDist))
            {
                best = point;
                bestScore = score;
                bestNegDist = negDist;
            }
        }

        return best;
    }

    private static MapPoint? TurretPoint(
        SourceActorState actor,
        MapPoint dest,
        long now)
    {
        var pos = actor.PositionAt(now);
        double distance = SourcePvpBotSkillPolicy.Distance(pos, dest);
        var center = SourceGeometry.PointAt(
            pos, dest, Math.Min(240d, Math.Max(0d, distance - 220d)) / Math.Max(1d, distance));

        var occupied = Friends(actor, now, 600)
            .Select(a => a.PositionAt(now))
            .Concat(actor.Arena.Actors
                .Where(a =>
                    a.Alive &&
                    a.Info.Summon is { Owner: var owner, Template: 20017 } &&
                    owner == actor.Id)
                .Select(a => a.PositionAt(now)))
            .ToArray();

        (int Dx, int Dy)[] offsets =
        [
            (0, 0), (96, 0), (-96, 0), (0, 96), (0, -96),
            (72, 72), (-72, 72), (72, -72), (-72, -72)
        ];

        var map = actor.Arena.Map;
        MapPoint? best = null;
        double bestDelta = double.PositiveInfinity;
        double bestDist = double.PositiveInfinity;

        foreach (var (dx, dy) in offsets)
        {
            var point = new MapPoint(
                Math.Round(center.X + dx, MidpointRounding.ToEven),
                Math.Round(center.Y + dy, MidpointRounding.ToEven));

            double fromPos = SourcePvpBotSkillPolicy.Distance(pos, point);
            double toDest = SourcePvpBotSkillPolicy.Distance(point, dest);

            if (fromPos > 336 ||
                toDest > 350 ||
                occupied.Any(p => SourcePvpBotSkillPolicy.Distance(point, p) < 72) ||
                map.Clamp(point) != point ||
                map.WallContact(point, point, 36) is not null ||
                map.WallContact(point, dest) is not null)
            {
                continue;
            }

            double delta = Math.Abs(toDest - 220d);

            if (best is null ||
                delta < bestDelta ||
                (delta == bestDelta && fromPos < bestDist))
            {
                best = point;
                bestDelta = delta;
                bestDist = fromPos;
            }
        }

        return best;
    }
}