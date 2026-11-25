namespace BangBang.Domain;

/// <summary>
/// bot_ai14.py: Pea (10000033), Sniper (10000101), Pumpkin (10000052),
/// Minion (10000060), Kurumi (10000095).
/// </summary>
internal sealed class SourcePvpBotAi14 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000033, 10000101, 10000052, 10000060, 10000095];

    public bool PrefersSlot10LastStand(int tankId) =>
        tankId is 10000033 or 10000052 or 10000060 or 10000095;

    public int BasicRange(SourcePvpBotSkillContext context)
    {
        var self = context.Self;
        long now = context.Actor?.Arena.Now ?? 0;

        if (self.TankId == 10000033 && context.Actor?.Kit is PeaSourceKit { BotGatling: true })
            return 720;

        if (self.TankId == 10000101 &&
            (context.Actor?.Kit is SniperSourceKit { BotSpecial: true } ||
             self.Buffs.Contains(376142)))
        {
            return 960;
        }

        if (self.TankId == 10000095 &&
            context.Actor?.Kit is KurumiSourceKit kurumi &&
            kurumi.BotBasic(now) != 370100)
        {
            return 600;
        }

        return self.FireRange;
    }

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        Math.Min(BaseDesired(self.TankId), self.FireRange - 36);

    public int DesiredRange(SourcePvpBotSkillContext context) =>
        Math.Min(BaseDesired(context.Self.TankId), BasicRange(context) - 36);

    public MapPoint? AdjustGoal(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint? goal,
        bool recovering)
    {
        var self = context.Self;
        var pos = self.Position;
        long now = context.Actor?.Arena.Now ?? 0;

        if (self.TankId == 10000033)
        {
            if (seen.Count == 0 && self.HpRatio < .85 && !MustTravel(context, goal))
                return pos;

            return goal;
        }

        if (self.TankId == 10000101 &&
            !recovering &&
            self.HpRatio >= .4 &&
            !MustTravel(context, goal) &&
            seen.Count > 0 &&
            seen.All(s => SourcePvpBotSkillPolicy.Distance(pos, s.Position) >= 300) &&
            context.Actor is { } sniperActor)
        {
            var target = seen.MinBy(s => SourcePvpBotSkillPolicy.Distance(pos, s.Position));
            if (target is not null && SourcePvpBotSkillPolicy.Distance(pos, target.Position) <= 960)
            {
                IReadOnlySet<MapRectangle>? exclude = target.Rectangle.HasValue
                    ? new HashSet<MapRectangle> { target.Rectangle.Value }
                    : null;

                if (sniperActor.Arena.Map.WallContact(pos, target.Position, exclude: exclude) is null)
                    return pos;
            }

            return goal;
        }

        if (self.TankId == 10000060 &&
            !recovering &&
            !IsHeld(context.Objective) &&
            context.Actor is { Kit: MinionSourceKit minion } actor)
        {
            var water = actor.Arena.WaterRectangles(now);
            int currentNear = SourcePvpBotSkillPolicy.Near(pos, seen, 300);

            var items = minion.BotComponents
                .Where(c =>
                    c.Generation == actor.Generation &&
                    c.End > now &&
                    SourcePvpBotSkillPolicy.Distance(pos, c.Position) <= 240 &&
                    SourcePvpBotSkillPolicy.Near(c.Position, seen, 300) <= currentNear &&
                    actor.Arena.Map.WallContact(pos, c.Position, 36) is null &&
                    SourceGeometry.RectangleContact(pos, c.Position, water, 36) is null)
                .ToArray();

            if (items.Length > 0)
                return items.MinBy(c => SourcePvpBotSkillPolicy.Distance(pos, c.Position)).Position;
        }

        return goal;
    }

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets)
    {
        var self = context.Self;
        var pos = self.Position;
        long now = context.Actor?.Arena.Now ?? 0;

        if (self.TankId == 10000033 && context.Actor?.Kit is PeaSourceKit { BotGatling: true })
        {
            if (recovering ||
                self.HpRatio < .3 ||
                MustTravel(context, context.Goal) ||
                SourcePvpBotSkillPolicy.Near(pos, seen, 720) == 0 ||
                self.Mp < 10)
            {
                return [new(2, pos, self.Id)];
            }
        }

        if (IsBusy(context, now))
            return [];

        if (self.TankId == 10000033 &&
            seen.Count > 0 &&
            SourcePvpBotSkillPolicy.Near(pos, seen, 480) == 0)
        {
            var carriers = context.Allies
                .Where(a =>
                    a.Alive &&
                    a.Camp == self.Camp &&
                    SourcePvpBotSkillPolicy.Distance(pos, a.Position) <= 480 &&
                    SourcePvpBotSkillPolicy.Near(a.Position, seen, 144) > 0)
                .ToArray();

            if (carriers.Length > 0)
            {
                var ally = carriers.MaxBy(a => SourcePvpBotSkillPolicy.Near(a.Position, seen, 144))!;
                return [new(10, ally.Position, ally.Id)];
            }
        }

        if (self.TankId == 10000052 && context.Actor is { } pumpkinActor)
        {
            var injured = pumpkinActor.Arena.Actors
                .Where(a =>
                    a.Alive &&
                    a.Camp == self.Camp &&
                    a.Info.Summon is null &&
                    SourcePvpBotSkillPolicy.Ratio(a) < .6 &&
                    SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 480)
                .ToArray();

            if (injured.Length > 0)
            {
                var ally = injured.MinBy(SourcePvpBotSkillPolicy.Ratio)!;
                return [new(1, ally.PositionAt(now), ally.Id)];
            }
        }

        if (self.TankId == 10000095 && recovering && seen.Count > 0)
        {
            var nearest = seen.MinBy(s => SourcePvpBotSkillPolicy.Distance(pos, s.Position))!;
            var point = SourcePvpBotSkillPolicy.Mobility(
                context, nearest, seen, nearest.Position, true, 300);
            if (point.HasValue)
                return [new(1, point.Value, nearest.Id)];
        }

        return [];
    }

    public IReadOnlyList<SourcePvpBotSkillChoice> StructureChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint destination,
        bool retreat)
    {
        var self = context.Self;
        var pos = self.Position;
        long now = context.Actor?.Arena.Now ?? 0;
        var result = new List<SourcePvpBotSkillChoice>();

        if (self.TankId == 10000033 &&
            context.Actor?.Kit is not PeaSourceKit { BotGatling: true } &&
            self.Mp >= 60 &&
            self.HpRatio >= .4 &&
            !MustTravel(context, context.Goal))
        {
            result.Add(new(2, pos, self.Id));
        }

        if (self.TankId == 10000060 &&
            context.Actor?.Kit is MinionSourceKit { BotECount: > 0 } &&
            self.Mp >= 30 &&
            SourcePvpBotSkillPolicy.Distance(pos, target.Position) <= 600)
        {
            var point = Placement(context, destination, 480, seen, now);
            if (point.HasValue)
                result.Add(new(1, point.Value, target.Id));
        }

        if (self.TankId == 10000095)
        {
            if (context.Actor?.Kit is not KurumiSourceKit kurumi || kurumi.BotBasic(now) == 370100)
            {
                var dash = SourcePvpBotAi13.FalconReloadDash(context, seen, destination);
                if (dash.HasValue)
                    result.Add(new(1, dash.Value, target.Id));
            }

            if (SourcePvpBotSkillPolicy.Distance(pos, target.Position) <= 700)
            {
                var point = Placement(context, destination, 336, seen, now);
                if (point.HasValue)
                    result.Add(new(10, point.Value, target.Id));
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
        if (IsBusy(context, now))
            return [];

        var self = context.Self;
        var pos = self.Position;
        double distance = SourcePvpBotSkillPolicy.Distance(pos, target.Position);
        var result = new List<SourcePvpBotSkillChoice>();

        switch (self.TankId)
        {
            case 10000033:
                {
                    bool gatling = context.Actor?.Kit is PeaSourceKit { BotGatling: true };
                    if (gatling)
                    {
                        if (retreat)
                            return [new(2, pos, self.Id)];

                        if (distance <= 720)
                            result.Add(new(0, destination, target.Id));
                    }

                    if (distance <= 480)
                        result.Add(new(10, destination, target.Id));

                    if (distance <= 420)
                        result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 360), target.Id));

                    if (!retreat && !blocked && distance <= 720 &&
                        self.HpRatio >= .4 && self.Mp >= 60 &&
                        !gatling && !MustTravel(context, context.Goal))
                    {
                        result.Add(new(2, pos, self.Id));
                    }
                    break;
                }

            case 10000101:
                {
                    var sniper = context.Actor?.Kit as SniperSourceKit;
                    if (sniper is { BotSpecial: true })
                    {
                        return distance <= 960 && !blocked
                            ? [new(0, destination, target.Id)]
                            : result;
                    }

                    if (distance <= 720 && (retreat || distance < 360))
                        result.Add(new(1, destination, target.Id));

                    if (!retreat && !blocked && distance <= 960)
                        result.Add(new(2, destination, target.Id));

                    if (distance < 300 &&
                        (sniper is null ||
                         !sniper.BotTrapPositions.Any(p => SourcePvpBotSkillPolicy.Distance(pos, p) < 96)))
                    {
                        result.Add(new(10, pos, target.Id));
                    }
                    break;
                }

            case 10000052:
                if (distance <= 600 && context.Actor?.Kit is not PumpkinSourceKit { BotVolley: true })
                    result.Add(new(10, destination, target.Id));

                if (distance <= 960 && !blocked &&
                    (SourcePvpBotSkillPolicy.Near(target.Position, seen, 192) >= 2 ||
                     distance >= 360 ||
                     retreat))
                {
                    result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 960), target.Id));
                }

                if (distance <= 480)
                    result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 480), target.Id));
                break;

            case 10000060:
                if (!retreat)
                    result.AddRange(StructureChoices(context, target, seen, destination, retreat));

                if (distance <= 600)
                {
                    if (SourcePvpBotSkillPolicy.Near(target.Position, seen, 240) >= 2 || retreat)
                        result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));

                    if (!blocked)
                        result.Add(new(10, destination, target.Id));
                }
                break;

            case 10000095:
                if (context.Actor?.Kit is KurumiSourceKit k && k.BotBasic(now) != 370100 &&
                    distance <= 600 && !blocked)
                {
                    result.Add(new(0, destination, target.Id));
                }

                if (retreat)
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, true, 300);
                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }
                else
                {
                    result.AddRange(StructureChoices(context, target, seen, destination, retreat));
                }

                if (distance <= 600 &&
                    (SourcePvpBotSkillPolicy.Near(target.Position, seen, 192) >= 2 ||
                     retreat ||
                     target.HpRatio < .65))
                {
                    result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));
                }
                break;
        }

        return result;
    }

    private static int BaseDesired(int tankId) =>
        tankId switch
        {
            10000033 => 440,
            10000101 => 600,
            10000052 => 400,
            _ => 390
        };

    private static bool IsHeld(string? objective) =>
        objective is "flag_hold" or "survive" or "base_defend" or "bomb_escort" or "bomb_intercept";

    private static bool MustTravel(SourcePvpBotSkillContext context, MapPoint? goal) =>
        IsHeld(context.Objective) &&
        goal.HasValue &&
        SourcePvpBotSkillPolicy.Distance(context.Self.Position, goal.Value) > 36d;

    private static bool IsBusy(SourcePvpBotSkillContext context, long now)
    {
        if (context.Actor is { } actor && now < actor.ForcedUntil)
            return true;

        return context.Actor?.Kit switch
        {
            SniperSourceKit s => s.BotReady,
            PumpkinSourceKit p => p.BotReady,
            MinionSourceKit m => m.BotReady,
            KurumiSourceKit k => k.BotReady,
            _ => false
        };
    }

    private static MapPoint? Placement(
        SourcePvpBotSkillContext context,
        MapPoint destination,
        double reach,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        long now)
    {
        if (context.Actor is not { } actor)
            return null;

        var pos = context.Self.Position;
        var center = SourcePvpBotSkillPolicy.AimInRange(pos, destination, Math.Min(reach, 180));
        var allies = actor.Arena.Actors
            .Where(a => a.Alive && a.Camp == context.Self.Camp)
            .Select(a => a.PositionAt(now))
            .ToArray();
        var water = actor.Arena.WaterRectangles(now);

        foreach (var (dx, dy) in new[] { (0, 96), (0, -96), (96, 0), (-96, 0), (96, 96), (-96, -96) })
        {
            var point = new MapPoint(
                Math.Round(center.X + dx, MidpointRounding.ToEven),
                Math.Round(center.Y + dy, MidpointRounding.ToEven));

            if (SourcePvpBotSkillPolicy.Distance(pos, point) > reach ||
                actor.Arena.Map.Clamp(point) != point)
            {
                continue;
            }

            if (allies.Any(q => SourcePvpBotSkillPolicy.Distance(point, q) < 72) ||
                SourcePvpBotSkillPolicy.Near(point, seen, 96) > 0)
            {
                continue;
            }

            if (actor.Arena.Map.WallContact(point, point, 36) is not null)
                continue;

            if (SourceGeometry.RectangleContact(point, point, water, 36) is null)
                return point;
        }

        return null;
    }
}