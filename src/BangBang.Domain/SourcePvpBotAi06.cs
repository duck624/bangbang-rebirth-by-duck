namespace BangBang.Domain;

/// <summary>
/// bot_ai06.py: Sponge (10000045), Điêu Thuyền (10000074), Hikari (10000107),
/// Fox (10000086), Elsa (10000106), Thủy Tinh (10000079).
/// </summary>
internal sealed class SourcePvpBotAi06 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000045, 10000074, 10000107, 10000086, 10000106, 10000079];

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000045 => 250,
            10000074 => 300,
            10000107 => 350,
            10000086 => 350,
            _ => 420
        };

    public bool PrefersSlot10LastStand(int tankId) =>
        tankId is 10000074 or 10000086 or 10000106 or 10000079;

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets)
    {
        if (context.Actor is not { Alive: true } actor)
            return [];

        var self = context.Self;
        long now = actor.Arena.Now;
        var pos = actor.PositionAt(now);

        if (self.TankId == 10000106 &&
            actor.Kit is ElsaSourceKit { BotChannel: { } field })
        {
            if (now >= field.Begin + 1000 &&
                (SourcePvpBotSkillPolicy.Near(field.Position, seen, 264) == 0 ||
                 recovering ||
                 (self.HpRatio < .35 && SourcePvpBotSkillPolicy.Incoming(self, bullets, now)) ||
                 (context.Objective == "survive" &&
                  SourcePvpBotSkillPolicy.Distance(pos, context.Goal ?? pos) > 250)))
            {
                return [new(2, pos, self.Id)];
            }
        }

        if (self.TankId == 10000079 && actor.Kit is ThuyTinhSourceKit thuyTinh)
        {
            // Không cast trong lúc đóng băng cứu mạng để không cắt nhịp hồi máu.
            if (thuyTinh.BotIce)
                return [];

            if (thuyTinh.BotHasWall &&
                BlocksFriends(actor, thuyTinh.BotWallRects, context.Goal, now))
            {
                return [new(1, pos, self.Id)];
            }
        }

        if (self.TankId == 10000107 &&
            actor.Kit is HikariSourceKit { BotTemple: false })
        {
            var covered = Friends(actor, now, 432);

            if (covered.Any(a => Controlled(a, now)) ||
                covered.Any(a => SourcePvpBotSkillPolicy.Ratio(a) < .55) ||
                covered.Count(a => SourcePvpBotSkillPolicy.Ratio(a) < .8) >= 2)
            {
                return [new(2, pos, self.Id)];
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
            context.Actor is not { Alive: true } actor ||
            context.Objective is "flag_hold" or "survive" or "base_defend" or
                "bomb_escort" or "bomb_intercept")
        {
            return goal;
        }

        long now = actor.Arena.Now;
        var pos = actor.PositionAt(now);

        if (context.Self.TankId == 10000045 &&
            context.Self.HpRatio < .8 &&
            actor.Kit is SpongeSourceKit sponge)
        {
            var soaps = sponge.BotSoaps
                .Where(s =>
                    s.End > now &&
                    SourcePvpBotSkillPolicy.Distance(pos, s.Position) <= 240 &&
                    SourcePvpBotSkillPolicy.Near(s.Position, seen, 216) <=
                        SourcePvpBotSkillPolicy.Near(pos, seen, 216) &&
                    actor.Arena.Map.WallContact(pos, s.Position, 36) is null)
                .Select(s => s.Position)
                .ToArray();

            if (soaps.Length > 0)
                return soaps.MinBy(p => SourcePvpBotSkillPolicy.Distance(pos, p));
        }

        if (context.Self.TankId == 10000107 && seen.Count == 0)
        {
            var wounded = Friends(actor, now, 600)
                .Where(a => a != actor && SourcePvpBotSkillPolicy.Ratio(a) < .6)
                .OrderBy(SourcePvpBotSkillPolicy.Ratio)
                .ThenBy(a => a.Id)
                .FirstOrDefault();

            if (wounded is not null)
            {
                var point = wounded.PositionAt(now);
                double dist = SourcePvpBotSkillPolicy.Distance(pos, point);

                if (dist > 350)
                    return SourceGeometry.PointAt(point, pos, 300d / dist);
            }
        }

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
        bool targetCc = target.Controlled || target.Silenced;
        var result = new List<SourcePvpBotSkillChoice>();

        switch (self.TankId)
        {
            case 10000045:
                if (distance <= 288)
                    result.Add(new(2, pos, target.Id));
                if (distance <= 420)
                    result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 360), target.Id));
                break;

            case 10000074:
                if ((retreat && distance < 360) ||
                    (!retreat && distance > 240 && distance < 600))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 360, fixedLength: true);

                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }

                if (distance <= 480)
                    result.Add(new(10, destination, target.Id));
                if (distance <= 480)
                    result.Add(new(2, destination, target.Id));
                break;

            case 10000107:
                if (context.Actor?.Kit is HikariSourceKit { BotTemple: false } &&
                    distance <= 400 &&
                    (cluster >= 2 || target.HpRatio < .5))
                {
                    result.Add(new(2, pos, target.Id));
                }

                if (distance <= 600)
                    result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));
                if (distance <= 600)
                    result.Add(new(1, destination, target.Id));
                break;

            case 10000086:
                if ((retreat && distance < 360) ||
                    (!retreat && distance > 240 && distance < 550))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 336, blink: true);

                    if (point.HasValue)
                        result.Add(new(2, point.Value, target.Id));
                }

                if (distance <= 480)
                    result.Add(new(10, destination, target.Id));
                if (distance <= 600)
                    result.Add(new(1, destination, target.Id));
                break;

            case 10000106:
                if (context.Actor?.Kit is ElsaSourceKit { BotChannel: not null })
                    return result;

                if (distance < 300 && (retreat || distance < 200))
                    result.Add(new(1, destination, target.Id));

                if (distance <= 600)
                {
                    // Đặt mục tiêu vào vành băng đóng băng bên ngoài thay vì vùng rỗng ở tâm.
                    double destDist = SourcePvpBotSkillPolicy.Distance(pos, destination);
                    var ring = SourceGeometry.PointAt(
                        pos, destination, (destDist + 100d) / Math.Max(1d, destDist));

                    result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, ring, 600), target.Id));
                }

                if (!retreat && distance <= 600 && (cluster >= 2 || targetCc))
                    result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));

                if (distance <= 350)
                    result.Add(new(1, destination, target.Id));
                break;

            case 10000079:
                if (context.Actor?.Kit is ThuyTinhSourceKit { BotIce: true })
                    return result;

                if (distance <= 600 && target.Marks > 0)
                    result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));

                if (context.Actor is { } ttActor &&
                    ttActor.Kit is ThuyTinhSourceKit { BotHasWall: false } &&
                    distance <= 580)
                {
                    var point = WallPoint(ttActor, context.Goal, seen, destination, retreat, now);
                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }

                if (distance <= 600)
                    result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));

                if (distance <= 600 && (cluster >= 2 || targetCc || self.HpRatio < .65))
                    result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));
                break;
        }

        return result;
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

    private static bool Controlled(SourceActorState actor, long now) =>
        actor.Arena.Controls.Types(actor.ControlState(), now)
            .Any(t => t is 30 or 35 or 36 or 62 or 66);

    private static MapRectangle[] WallRects(
        SourceActorState actor,
        MapPoint center,
        long now)
    {
        var pos = actor.PositionAt(now);
        double distance = SourcePvpBotSkillPolicy.Distance(pos, center);
        if (distance < 1)
            return [];

        double ax = -(center.Y - pos.Y) / distance;
        double ay = (center.X - pos.X) / distance;
        var rects = new List<MapRectangle>();

        for (int i = -4; i <= 4; i++)
        {
            var point = new MapPoint(
                Math.Round(center.X + ax * i * 72, MidpointRounding.ToEven),
                Math.Round(center.Y + ay * i * 72, MidpointRounding.ToEven));

            if (actor.Arena.Map.Clamp(point) == point)
            {
                rects.Add(new(
                    point.X - 36, point.Y - 36,
                    point.X + 36, point.Y + 36));
            }
        }

        return rects.ToArray();
    }

    private static bool BlocksFriends(
        SourceActorState actor,
        IReadOnlyList<MapRectangle> rects,
        MapPoint? selfGoal,
        long now)
    {
        if (rects.Count == 0)
            return false;

        foreach (var ally in Friends(actor, now, 1000))
        {
            var pos = ally.PositionAt(now);

            if (SourceGeometry.RectangleContact(pos, pos, rects, 36) is not null)
                return true;

            if (ally == actor &&
                selfGoal.HasValue &&
                SourceGeometry.RectangleContact(pos, selfGoal.Value, rects, 36) is not null)
            {
                return true;
            }

            if (ally.Motion is { } motion &&
                motion.End > now &&
                SourceGeometry.RectangleContact(pos, motion.Destination, rects, 36) is not null)
            {
                return true;
            }
        }

        return false;
    }

    private static MapPoint? WallPoint(
        SourceActorState actor,
        MapPoint? selfGoal,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint dest,
        bool retreat,
        long now)
    {
        var pos = actor.PositionAt(now);
        double distance = SourcePvpBotSkillPolicy.Distance(pos, dest);
        int[] offsets = retreat ? [-108, 0] : [0, 108];

        foreach (int offset in offsets)
        {
            var raw = SourceGeometry.PointAt(
                pos, dest, (distance + offset) / Math.Max(1d, distance));
            var center = SourcePvpBotSkillPolicy.AimInRange(pos, raw, 600);

            if (SourcePvpBotSkillPolicy.Distance(pos, center) < 144 ||
                SourcePvpBotSkillPolicy.Near(center, seen, 216) == 0)
            {
                continue;
            }

            var rects = WallRects(actor, center, now);

            if (rects.Length > 0 && !BlocksFriends(actor, rects, selfGoal, now))
                return center;
        }

        return null;
    }
}