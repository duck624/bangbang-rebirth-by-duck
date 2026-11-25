namespace BangBang.Domain;

/// <summary>
/// Các nhánh Zoro trong bot_ai05 và Ichigo trong bot_ai11.
/// Không thực thi chiêu hoặc thay luật chiến đấu.
/// </summary>
public static class SourcePvpBotSkillPolicy
{
    public static int BasicRange(SourcePvpBotSkillSelf self) =>
        SourcePvpBotTankRegistry.Require(self.TankId).BasicRange(self);

    public static int DesiredRange(SourcePvpBotSkillSelf self) =>
        SourcePvpBotTankRegistry.Require(self.TankId).DesiredRange(self);

    public static bool AllowBackpedal(
        SourcePvpBotSkillSelf self,
        int desiredRange) =>
        SourcePvpBotTankRegistry.Require(self.TankId)
            .AllowBackpedal(self, desiredRange);

    public static bool RecastSlot2(SourcePvpBotSkillSelf self) =>
        SourcePvpBotTankRegistry.Require(self.TankId).CanRecastSlot2(self);

    public static bool CleanseSlot2(SourcePvpBotSkillSelf self) =>
        SourcePvpBotTankRegistry.Require(self.TankId).CanCleanseSlot2(self);

    public static bool CanRecover(SourcePvpBotSkillSelf self) =>
        SourcePvpBotTankRegistry.Require(self.TankId).CanRecover(self);

    public static bool CanRecover(SourcePvpBotSkillContext context) =>
        SourcePvpBotTankRegistry.Require(context.Self.TankId).CanRecover(context);

    public static bool SoulRetreatExempt(SourcePvpBotSkillSelf self) =>
        SourcePvpBotTankRegistry.Require(self.TankId).SoulRetreatExempt(self);

    public static bool SoulRetreatExempt(SourcePvpBotSkillContext context) =>
        SourcePvpBotTankRegistry.Require(context.Self.TankId).SoulRetreatExempt(context);

    public static bool PrefersSlot10LastStand(int tankId) =>
        SourcePvpBotTankRegistry.Require(tankId).PrefersSlot10LastStand(tankId);
    public static int BasicRange(SourcePvpBotSkillContext context) =>
    SourcePvpBotTankRegistry.Require(context.Self.TankId).BasicRange(context);

    public static int DesiredRange(SourcePvpBotSkillContext context) =>
        SourcePvpBotTankRegistry.Require(context.Self.TankId).DesiredRange(context);

    public static bool IsChanneling(SourcePvpBotSkillContext context) =>
        SourcePvpBotTankRegistry.Require(context.Self.TankId).IsChanneling(context);

    public static bool NeedsAimSteer(int tankId) =>
        SourcePvpBotTankRegistry.Require(tankId).NeedsAimSteer(tankId);

    public static bool HoldStealth(
    SourcePvpBotSkillContext context,
    SourcePvpBotTargetObservation target,
    bool retreat) =>
    SourcePvpBotTankRegistry.Require(context.Self.TankId)
        .HoldStealth(context, target, retreat);

    public static bool BasicAllowed(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target) =>
        SourcePvpBotTankRegistry.Require(context.Self.TankId)
            .BasicAllowed(context, target);

    public static bool NeedsFullSeenForSupport(int tankId) =>
        SourcePvpBotTankRegistry.Require(tankId).NeedsFullSeenForSupport(tankId);

    public static IReadOnlyList<SourcePvpBotSkillChoice> StructureChoices(
        SourcePvpBotSkillContext context,
        MapPoint destination,
        bool retreat) =>
        SourcePvpBotTankRegistry.Require(context.Self.TankId)
            .StructureChoices(context, destination, retreat);

    public static IReadOnlyList<SourcePvpBotSkillChoice> StructureChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        MapPoint destination,
        bool retreat) =>
        SourcePvpBotTankRegistry.Require(context.Self.TankId)
            .StructureChoices(context, target, destination, retreat);

    public static IReadOnlyList<SourcePvpBotSkillChoice> StructureChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint destination,
        bool retreat) =>
        SourcePvpBotTankRegistry.Require(context.Self.TankId)
            .StructureChoices(context, target, seen, destination, retreat);

    public static IReadOnlyList<SourcePvpBotSkillChoice> CcBreakChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets,
        MapPoint destination,
        bool retreat,
        bool blocked,
        long now) =>
        SourcePvpBotTankRegistry.Require(context.Self.TankId)
            .CcBreakChoices(context, target, seen, bullets, destination, retreat, blocked, now);

    public static MapPoint? AdjustGoal(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint? goal,
        bool recovering) =>
        SourcePvpBotTankRegistry.Require(context.Self.TankId)
            .AdjustGoal(context, seen, goal, recovering);

    // Ý định cập nhật hướng ngắm của Zoro.
    // Adapter sẽ lưu/apply hướng này sau; không sửa trạng thái vanish.
    public static MapPoint SteerZoro(
        SourcePvpBotSkillSelf self,
        MapPoint destination)
    {
        if (self.TankId != 10000077)
            throw new NotSupportedException("Steer này chỉ dành cho Zoro.");

        return destination;
    }

    public static bool Incoming(
        SourcePvpBotSkillSelf self,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets,
        long now)
    {
        foreach (var shot in bullets)
        {
            double vx = shot.Velocity.X;
            double vy = shot.Velocity.Y;
            double speed2 = vx * vx + vy * vy;

            if (speed2 == 0)
                continue;

            // Dự đoán từ đạn đã quan sát, không lấy đạn mới từ arena.
            double age = Math.Max(0, (now - shot.ObservedAt) / 1000d);
            var point = new MapPoint(
                shot.Position.X + vx * age,
                shot.Position.Y + vy * age);

            double eta =
                ((self.Position.X - point.X) * vx +
                 (self.Position.Y - point.Y) * vy) / speed2;

            if (eta >= 0 && eta <= .8 &&
                Distance(self.Position, new(
                    point.X + vx * eta,
                    point.Y + vy * eta)) < 90)
            {
                return true;
            }
        }

        return false;
    }

    public static IReadOnlyList<SourcePvpBotSkillChoice> Choices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets,
        MapPoint destination,
        bool retreat,
        bool blocked,
        long now) =>
        SourcePvpBotTankRegistry.Require(context.Self.TankId).Choices(
            context, target, seen, bullets, destination, retreat, blocked, now);

    public static IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering = false,
        IReadOnlyList<SourcePvpBotBulletObservation>? bullets = null) =>
        SourcePvpBotTankRegistry.Require(context.Self.TankId).SupportChoices(
            context,
            seen,
            recovering,
            bullets ?? Array.Empty<SourcePvpBotBulletObservation>());

    internal static IReadOnlyList<SourcePvpBotSkillChoice> ZoroChoices(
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
        double distance = Distance(self.Position, target.Position);
        var result = new List<SourcePvpBotSkillChoice>();

        if (!self.Buffs.Contains(351401) &&
            Incoming(self, bullets, now))
        {
            result.Add(new(10, destination, target.Id));
        }

        if (!blocked && distance <= 330 &&
            (target.ZoroMark || self.ScatterCount != 0))
        {
            result.Add(new(0, destination, target.Id));
        }

        if ((retreat && distance < 360) ||
            (!retreat && distance > 280 && distance < 600))
        {
            var point = ZoroMobility(
                context, target, seen, destination, retreat);

            if (point.HasValue)
                result.Add(new(1, point.Value, target.Id));
        }

        if (distance <= 480)
            result.Add(new(2, destination, target.Id));

        return result;
    }

    internal static IReadOnlyList<SourcePvpBotSkillChoice> IchigoChoices(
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
        double distance = Distance(self.Position, target.Position);
        var result = new List<SourcePvpBotSkillChoice>();

        if (self.Ready || self.Vanish)
            return result;

        if (!retreat && RecastSlot2(self))
        {
            var airborne = seen
                .Where(row => row.Airborne &&
                    Distance(self.Position, row.Position) <= 600)
                .OrderBy(row => Distance(self.Position, row.Position))
                .ThenBy(row => row.Id)
                .FirstOrDefault();

            if (airborne is not null)
            {
                var end = context.BlinkDestination(
                    self.Position, airborne.Position);

                if (SafeEndpoint(context, seen, end))
                    result.Add(new(2, airborne.Position, airborne.Id));
            }
        }

        if (self.Buffs.Contains(339111) &&
            SourceMeleeRules.InStrip(
                target.Position, self.Position, destination, 408, 72))
        {
            result.Add(new(0, destination, target.Id));
        }

        if (!retreat && distance > 180 && distance <= 432 &&
            !target.IchigoMark)
        {
            var end = context.BlinkDestination(
                self.Position, target.Position);

            if (SafeEndpoint(context, seen, end))
                result.Add(new(1, destination, target.Id));
        }

        if (distance <= 600)
            result.Add(new(10, destination, target.Id));

        if (!self.Buffs.Contains(339308) && distance <= 600)
            result.Add(new(2, self.Position, self.Id));

        return result;
    }

    internal static IReadOnlyList<SourcePvpBotSkillChoice> IchigoSupport(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering)
    {
        var self = context.Self;

        if (self.Ready || self.Vanish)
            return [];

        if (!self.Buffs.Contains(339308) &&
            (self.AttackBlocked ||
             self.Mp < 70 && Near(self.Position, seen, 600) > 0))
        {
            return [new(2, self.Position, self.Id)];
        }

        if ((recovering || self.HpRatio < .3) &&
            Near(self.Position, seen, 600) > 0)
        {
            var escape = AllyEscape(context, seen);

            if (escape.HasValue)
                return [escape.Value];
        }

        return [];
    }

    private static MapPoint? ZoroMobility(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint destination,
        bool retreat)
    {
        var self = context.Self;
        double distance = Distance(self.Position, target.Position);

        var direction = retreat
            ? SourceGeometry.PointAt(self.Position, target.Position, -1)
            : destination;

        direction = SourceGeometry.Clamp(direction, context.Bounds);

        if (Distance(self.Position, direction) < 1)
            return null;

        var requested = SourceMeleeRules.Aimed(
            self.Position, direction, 456, fixedLength: true);

        var endpoint = context.BlinkDestination(self.Position, requested);

        if (Distance(self.Position, endpoint) < 72 ||
            !MobilityGoalOk(context, endpoint))
        {
            return null;
        }

        double after = Distance(endpoint, target.Position);

        if (retreat)
        {
            if (after < distance + 72)
                return null;
        }
        else
        {
            if (after > 200 || after > distance - 60 ||
                self.HpRatio < .45 ||
                Near(endpoint, seen, 360) > Friends(context, endpoint) + 1)
            {
                return null;
            }
        }

        // Giữ hướng đầu vào. Trả endpoint có thể khiến executor
        // kéo dài chiêu fixed-length thêm một lần nữa.
        return direction;
    }

    internal static SourcePvpBotSkillChoice? AllyEscape(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen)
    {
        var self = context.Self;
        var goal = context.Goal ?? self.Position;
        SourcePvpBotSkillChoice? best = null;
        double bestDistance = double.PositiveInfinity;
        int bestId = int.MaxValue;

        foreach (var ally in context.Allies)
        {
            if (ally.Id == self.Id || ally.Camp != self.Camp ||
                !ally.IsTank || !ally.Alive || ally.Untargetable ||
                Distance(self.Position, ally.Position) > 432)
            {
                continue;
            }

            var end = context.BlinkDestination(self.Position, ally.Position);

            if (Distance(end, goal) > Distance(self.Position, goal) - 72)
                continue;

            if (seen.Count > 0 &&
                seen.Min(row => Distance(end, row.Position)) <
                seen.Min(row => Distance(self.Position, row.Position)) + 72)
            {
                continue;
            }

            if (!SafeEndpoint(context, seen, end))
                continue;

            double score = Distance(end, goal);

            if (score < bestDistance ||
                score == bestDistance && ally.Id < bestId)
            {
                bestDistance = score;
                bestId = ally.Id;
                best = new(1, ally.Position, ally.Id);
            }
        }

        return best;
    }

    internal static bool SafeEndpoint(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint endpoint) =>
        MobilityGoalOk(context, endpoint) &&
        Near(endpoint, seen, 360) <= Friends(context, endpoint) + 1;

    internal static bool MobilityGoalOk(
        SourcePvpBotSkillContext context,
        MapPoint endpoint)
    {
        if (context.Objective is not
            ("flag_hold" or "bomb_escort" or "bomb_intercept" or
             "survive" or "base_defend"))
        {
            return true;
        }

        var goal = context.Goal ?? context.Self.Position;

        return Distance(endpoint, goal) <=
               Math.Max(144, Distance(context.Self.Position, goal));
    }

    internal static int Friends(
        SourcePvpBotSkillContext context,
        MapPoint endpoint) =>
        context.Allies.Count(ally =>
            ally.Alive &&
            ally.Camp == context.Self.Camp &&
            ally.IsTank &&
            Distance(endpoint, ally.Position) <= 480);

    internal static int Near(
        MapPoint position,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        double radius) =>
        seen.Count(row =>
            !row.Barrier && Distance(position, row.Position) <= radius);

    internal static double Distance(MapPoint a, MapPoint b) => SourceBattleMap.Distance(a, b);
    internal static MapPoint AimInRange(
    MapPoint start,
    MapPoint dest,
    double radius)
    {
        double distance = Distance(start, dest);
        var point = SourceGeometry.PointAt(
            start, dest, Math.Min(1d, (radius - 8d) / Math.Max(1d, distance)));

        return new(
            Math.Round(point.X, MidpointRounding.ToEven),
            Math.Round(point.Y, MidpointRounding.ToEven));
    }

    internal static double Ratio(SourceActorState actor) =>
        double.Parse(
            (actor.Hp / actor.MaxHp).ToString(),
            System.Globalization.CultureInfo.InvariantCulture);
    internal static MapPoint? Mobility(
    SourcePvpBotSkillContext context,
    SourcePvpBotTargetObservation target,
    IReadOnlyList<SourcePvpBotTargetObservation> seen,
    MapPoint dest,
    bool retreat,
    double length,
    bool fixedLength = false,
    bool blink = false)
    {
        var self = context.Self;
        var pos = self.Position;
        double distance = Distance(pos, target.Position);

        var direction = retreat
            ? SourceGeometry.PointAt(pos, target.Position, -1)
            : dest;

        direction = SourceGeometry.Clamp(direction, context.Bounds);

        if (Distance(pos, direction) < 1)
            return null;

        var requested = SourceMeleeRules.Aimed(
            pos, direction, length, fixedLength: fixedLength);

        var endpoint = blink
            ? context.BlinkDestination(pos, requested)
            : context.Actor is { } actor
                ? actor.MoveDestination(pos, requested)
                : context.BlinkDestination(pos, requested);

        if (Distance(pos, endpoint) < 72 || !MobilityGoalOk(context, endpoint))
            return null;

        double after = Distance(endpoint, target.Position);

        if (retreat)
        {
            if (after < distance + 72)
                return null;
        }
        else
        {
            if (after > 200 || after > distance - 60 ||
                self.HpRatio < .45 ||
                Near(endpoint, seen, 360) > Friends(context, endpoint) + 1)
            {
                return null;
            }
        }

        // Chiêu lướt chiều dài cố định phải giữ hướng đầu vào để không bị kéo dài 2 lần.
        return fixedLength
            ? direction
            : new MapPoint(
                Math.Round(requested.X, MidpointRounding.ToEven),
                Math.Round(requested.Y, MidpointRounding.ToEven));
    }
}