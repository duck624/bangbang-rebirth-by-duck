namespace BangBang.Domain;

/// <summary>
/// bot_ai08.py: Spider-Man (10000008), Panther (10000100), Mikasa (10000078),
/// Aquaman (10000110), Tsubasa (10000111).
/// </summary>
internal sealed class SourcePvpBotAi08 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000008, 10000100, 10000078, 10000110, 10000111];

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000008 => 210,
            10000100 => 190,
            10000078 => 120,
            10000110 => 140,
            _ => 340
        };

    public bool AllowBackpedal(SourcePvpBotSkillSelf self, int desiredRange) =>
        desiredRange > 210;

    public bool NeedsAimSteer(int tankId) =>
        tankId is 10000100 or 10000111;

    public bool BasicAllowed(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target)
    {
        if (context.Self.TankId != 10000008 ||
            !context.Self.Buffs.Contains(303113) ||
            target.Structure ||
            target.Barrier ||
            context.Actor?.Kit is not SpiderSourceKit spider)
        {
            return true;
        }

        var pos = context.Self.Position;
        double distance = SourcePvpBotSkillPolicy.Distance(pos, target.Position);
        var end = spider.BotClipped(
            pos,
            SourceGeometry.PointAt(pos, target.Position, Math.Max(0d, distance - 72d) / Math.Max(1d, 2d * distance)));

        return SourcePvpBotSkillPolicy.MobilityGoalOk(context, end);
    }

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering)
    {
        var self = context.Self;
        var pos = self.Position;
        long now = context.Actor?.Arena.Now ?? 0;

        if (self.TankId == 10000110 &&
            context.Actor?.Kit is AquamanSourceKit { BotReadyBegin: { } begin })
        {
            long elapsed = now - begin;
            double radius = 120d + 240d * Math.Min(1d, elapsed / 3000d);
            var combat = seen
                .Where(row => !row.Barrier && !row.Structure)
                .ToArray();

            if (elapsed >= 750 &&
                (recovering ||
                 combat.Length == 0 ||
                 (SourcePvpBotSkillPolicy.Near(pos, combat, radius) > 0 &&
                  (elapsed >= 1500 || self.HpRatio < .35))))
            {
                return [new(2, pos, self.Id)];
            }
        }

        if (self.TankId == 10000078 &&
            context.Actor is { } mikasaActor &&
            mikasaActor.Kit is MikasaSourceKit
            {
                BotReady: false,
                BotReload: false,
                BotDash: false,
                BotHook: false
            })
        {
            if (self.Mp <= 50 ||
                (self.HpRatio < .5 && SourcePvpBotSkillPolicy.Near(pos, seen, 480) > 0) ||
                self.AttackBlocked)
            {
                var point = context.Goal ?? pos;
                if (point == pos)
                    point = new(pos.X + 1, pos.Y);

                var end = mikasaActor.MoveDestination(
                    pos, SourceMeleeRules.Aimed(pos, point, 336, fixedLength: true));

                if (SafeEndpoint(context, seen, end, retreat: true))
                    return [new(10, point, self.Id)];
            }
        }

        return [];
    }

    public MapPoint? AdjustGoal(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint? goal,
        bool recovering)
    {
        if (recovering ||
            context.Self.TankId != 10000008 ||
            context.Objective is not null ||
            context.Actor is not { Alive: true } actor ||
            actor.Kit is not SpiderSourceKit spider)
        {
            return goal;
        }

        long now = actor.Arena.Now;
        var pos = actor.PositionAt(now);
        var fields = spider.BotFields
            .Where(f => f.End > now && SourcePvpBotSkillPolicy.Distance(pos, f.Position) < 280)
            .ToArray();

        if (fields.Length == 0)
            return goal;

        var field = fields.MinBy(f => SourcePvpBotSkillPolicy.Distance(pos, f.Position));
        var currentGoal = goal ?? pos;
        double dist = SourcePvpBotSkillPolicy.Distance(currentGoal, field.Position);

        if (dist > 240 && SourcePvpBotSkillPolicy.Near(field.Position, seen, 300) > 0)
            return SourceGeometry.PointAt(field.Position, currentGoal, 240d / dist);

        return goal;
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
            case 10000008:
                {
                    var spider = context.Actor?.Kit as SpiderSourceKit;
                    if (spider?.BotDash == true)
                        return result;

                    if (self.Buffs.Contains(303113) &&
                        !blocked &&
                        distance <= self.FireRange &&
                        BasicAllowed(context, target))
                    {
                        result.Add(new(0, destination, target.Id));
                    }

                    if (distance <= 270 && (!retreat || distance < 180))
                        result.Add(new(2, pos, self.Id));

                    if ((retreat && distance < 300) ||
                        (!retreat && distance > 230 && distance < 520))
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 360, fixedLength: true);

                        if (point.HasValue && spider is not null)
                        {
                            var end = spider.BotClipped(
                                pos, SourceMeleeRules.Aimed(pos, point.Value, 360, fixedLength: true));

                            if (SourcePvpBotSkillPolicy.Distance(pos, end) >= 72 &&
                                (retreat || SourcePvpBotSkillPolicy.Distance(end, target.Position) <= 180))
                            {
                                result.Add(new(1, point.Value, target.Id));
                            }
                        }
                    }

                    if (distance <= 600 && !self.Buffs.Contains(303113))
                        result.Add(new(10, destination, target.Id));
                    break;
                }

            case 10000100:
                if (context.Actor?.Kit is PantherSourceKit { BotCombo: true })
                    return result;

                if (distance <= 240 &&
                    SafeEndpoint(context, seen, target.Position, retreat: false) &&
                    (cluster >= 2 || target.HpRatio < .6))
                {
                    result.Add(new(2, destination, target.Id));
                }

                if (distance <= 408 &&
                    context.Actor is { } pantherActor &&
                    SafeEndpoint(context, seen, target.Position, retreat))
                {
                    var back = pantherActor.MoveDestination(
                        target.Position,
                        SourceMeleeRules.Aimed(target.Position, pos, 336, fixedLength: true));

                    if (SafeEndpoint(context, seen, back, retreat))
                        result.Add(new(10, destination, target.Id));
                }

                if ((retreat && distance < 320) ||
                    (!retreat && distance > 240 && distance < 550))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 408, fixedLength: true);

                    if (point.HasValue && context.Actor is { } pActor)
                    {
                        var end = pActor.MoveDestination(
                            pos, SourceMeleeRules.Aimed(pos, point.Value, 408, fixedLength: true));
                        var carry = pActor.MoveDestination(
                            pos, SourceMeleeRules.Aimed(pos, point.Value, distance + 168d, fixedLength: true));

                        if (SafeEndpoint(context, seen, end, retreat) &&
                            SafeEndpoint(context, seen, carry, retreat))
                        {
                            result.Add(new(1, point.Value, target.Id));
                        }
                    }
                }
                break;

            case 10000078:
                {
                    var mikasa = context.Actor?.Kit as MikasaSourceKit;
                    if (mikasa is null || mikasa.BotReady || mikasa.BotHook)
                        return result;

                    if (distance <= 144)
                        result.Add(new(2, pos, self.Id));

                    if (!mikasa.BotDash &&
                        mikasa.BotECount > 0 &&
                        self.Mp >= 50 &&
                        context.Actor!.Cooldowns.TryGetValue(1, out long cd1) &&
                        cd1 <= now &&
                        (retreat || distance > 190))
                    {
                        var point = HookAim(context, target, seen, now, retreat);
                        if (point.HasValue)
                            result.Add(new(1, point.Value, target.Id));
                    }
                    break;
                }

            case 10000110:
                {
                    var aqua = context.Actor?.Kit as AquamanSourceKit;
                    if (aqua is null || aqua.BotReadyBegin.HasValue || aqua.BotDash)
                        return result;

                    int rReach = aqua.BotRWindowPhase == 2 ? 192 : 168;
                    if (distance <= rReach)
                        result.Add(new(10, destination, target.Id));

                    // Không tốn cửa sổ nối R để gồng Space.
                    if (aqua.BotRWindowPhase.HasValue)
                        return result;

                    if (distance <= 300 &&
                        (cluster >= 2 || distance < 210 || SourcePvpBotSkillPolicy.Incoming(self, bullets, now)))
                    {
                        result.Add(new(2, pos, self.Id));
                    }

                    if ((retreat && distance < 350) ||
                        (!retreat && distance > 300 && distance < 630))
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 480, fixedLength: true);

                        if (point.HasValue)
                            result.Add(new(1, point.Value, target.Id));
                    }
                    break;
                }

            case 10000111:
                {
                    var tsubasa = context.Actor?.Kit as TsubasaSourceKit;
                    if (tsubasa is null || tsubasa.BotReady || tsubasa.BotDash)
                        return result;

                    if (distance <= 570)
                        result.Add(new(10, destination, target.Id));

                    if (distance <= 660 && (cluster >= 2 || target.HpRatio < .6 || distance < 420))
                        result.Add(new(2, destination, target.Id));

                    if ((retreat && distance < 380) ||
                        (!retreat && distance > 280 && distance < 500 &&
                         SourcePvpBotSkillPolicy.Incoming(self, bullets, now)))
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 300, fixedLength: true);

                        if (point.HasValue && context.Actor is { } tActor)
                        {
                            var end = tActor.MoveDestination(
                                pos, SourceMeleeRules.Aimed(pos, point.Value, 300, fixedLength: true));

                            var bodies = tActor.Arena.Actors
                                .Where(a =>
                                    a.Id != tActor.Id &&
                                    a.Alive &&
                                    a.Camp == tActor.Camp &&
                                    a.Info.Summon is null)
                                .Select(a => a.PositionAt(now))
                                .Concat(seen.Where(row => !row.Objective).Select(row => row.Position))
                                .ToArray();

                            double? firstHit = bodies
                                .Select(body => SourceGeometry.CircleContact(pos, end, body, body, 72))
                                .Where(h => h.HasValue)
                                .Select(h => h!.Value)
                                .Cast<double?>()
                                .Min();

                            if (firstHit.HasValue)
                            {
                                var bounce = SourceGeometry.PointAt(pos, end, firstHit.Value);
                                var second = tActor.MoveDestination(
                                    bounce, SourceMeleeRules.Aimed(bounce, point.Value, 300, fixedLength: true));

                                if (!SafeEndpoint(context, seen, second, retreat))
                                    return result;
                            }

                            result.Add(new(1, point.Value, target.Id));
                        }
                    }
                    break;
                }
        }

        return result;
    }

    private static bool SafeEndpoint(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint end,
        bool retreat)
    {
        if (!SourcePvpBotSkillPolicy.MobilityGoalOk(context, end))
            return false;

        if (retreat)
        {
            return SourcePvpBotSkillPolicy.Near(end, seen, 300) <=
                   SourcePvpBotSkillPolicy.Near(context.Self.Position, seen, 300);
        }

        return context.Self.HpRatio >= .45 &&
               SourcePvpBotSkillPolicy.Near(end, seen, 360) <=
                   SourcePvpBotSkillPolicy.Friends(context, end) + 1;
    }

    private static MapPoint? HookAim(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        long now,
        bool retreat)
    {
        if (context.Actor is not { } actor)
            return null;

        var pos = context.Self.Position;
        var goal = retreat ? (context.Goal ?? pos) : target.Position;
        double baseAngle = Math.Atan2(goal.Y - pos.Y, goal.X - pos.X);
        var water = actor.Arena.WaterRectangles(now);

        MapPoint? bestRay = null;
        double bestScore = double.PositiveInfinity;

        foreach (int offset in new[] { 0, -25, 25, -50, 50, -80, 80 })
        {
            double rad = baseAngle + offset * Math.PI / 180d;
            var ray = new MapPoint(
                Math.Round(pos.X + 720d * Math.Cos(rad), MidpointRounding.ToEven),
                Math.Round(pos.Y + 720d * Math.Sin(rad), MidpointRounding.ToEven));

            double? wallHit = actor.Arena.Map.WallContact(pos, ray);
            double? waterHit = SourceGeometry.RectangleContact(pos, ray, water);
            double? hit = wallHit.HasValue && waterHit.HasValue
                ? Math.Min(wallHit.Value, waterHit.Value)
                : wallHit ?? waterHit;

            if (!hit.HasValue)
                continue;

            var latch = SourceGeometry.PointAt(pos, ray, hit.Value);
            double? bodyHit = actor.Arena.Map.WallContact(pos, latch, 36);
            var request = bodyHit.HasValue
                ? SourceGeometry.PointAt(pos, latch, Math.Max(0d, bodyHit.Value - .0001))
                : latch;

            var end = actor.MoveDestination(pos, request);

            if (SourcePvpBotSkillPolicy.Distance(pos, end) < 72 ||
                !SafeEndpoint(context, seen, end, retreat))
            {
                continue;
            }

            if (retreat)
            {
                if (SourcePvpBotSkillPolicy.Distance(end, goal) >
                    SourcePvpBotSkillPolicy.Distance(pos, goal) - 60)
                {
                    continue;
                }
            }
            else if (SourcePvpBotSkillPolicy.Distance(end, target.Position) > 180 ||
                     SourcePvpBotSkillPolicy.Distance(end, target.Position) >
                     SourcePvpBotSkillPolicy.Distance(pos, target.Position) - 60)
            {
                continue;
            }

            double score = SourcePvpBotSkillPolicy.Distance(end, goal);
            if (score < bestScore)
            {
                bestScore = score;
                bestRay = ray;
            }
        }

        return bestRay;
    }
}