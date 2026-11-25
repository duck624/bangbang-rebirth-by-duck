namespace BangBang.Domain;

/// <summary>
/// bot_ai13.py: Transformer (10000049), Superman (10000053),
/// Natsu (10000090), Falcon (10000104), Saitama (10000102).
/// </summary>
internal sealed class SourcePvpBotAi13 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000049, 10000053, 10000090, 10000104, 10000102];

    public bool PrefersSlot10LastStand(int tankId) =>
        tankId is 10000049 or 10000090 or 10000104 or 10000102;

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000090 => 300,
            10000049 => Math.Min(410, self.FireRange - 36),
            10000053 => Math.Min(170, self.FireRange - 36),
            10000104 => Math.Min(370, self.FireRange - 36),
            _ => Math.Min(240, self.FireRange - 36)
        };

    public int DesiredRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId == 10000090
            ? (context.Actor?.Kit is NatsuSourceKit { BotAura: true } ? 160 : 300)
            : DesiredRange(context.Self);

    internal static MapPoint? FalconReloadDash(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint destination)
    {
        var self = context.Self;
        var pos = self.Position;
        double dx = destination.X - pos.X;
        double dy = destination.Y - pos.Y;
        double length = Math.Max(1d, Math.Sqrt(dx * dx + dy * dy));
        int side = self.Id % 2 != 0 ? 1 : -1;

        foreach (int sign in new[] { side, -side })
        {
            var raw = new MapPoint(
                pos.X - sign * dy / length * 96d,
                pos.Y + sign * dx / length * 96d);
            var point = context.Actor is { } actor
                ? actor.Arena.Map.Clamp(raw)
                : raw;
            var end = context.Actor is { } mover
                ? mover.MoveDestination(pos, point)
                : context.BlinkDestination(pos, point);

            if (SourcePvpBotSkillPolicy.Distance(pos, end) >= 72d &&
                SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, end))
            {
                return point;
            }
        }

        return null;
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

        if (self.TankId == 10000102 &&
            context.Actor?.Kit is SaitamaSourceKit { BotCharge: { } cast })
        {
            long elapsed = now - cast.Begin;
            double reach = 240d + 360d * Math.Min(1d, elapsed / 3000d);
            bool contact = seen.Any(s =>
                SourceMeleeRules.InCone(s.Position, pos, cast.Destination, reach, 60));

            if (elapsed >= 750 && (contact || recovering || seen.Count == 0))
                return [new(2, cast.Destination, self.Id)];

            return [];
        }

        if (IsBusy(context))
            return [];

        if (self.TankId == 10000090 &&
            context.Actor?.Kit is not NatsuSourceKit { BotAura: true } &&
            self.HpRatio < .5)
        {
            return [new(2, pos, self.Id)];
        }

        if (recovering && seen.Count > 0 &&
            self.TankId is 10000053 or 10000090 or 10000104 or 10000102)
        {
            var nearest = seen.MinBy(s => SourcePvpBotSkillPolicy.Distance(pos, s.Position))!;
            var (slot, length, fixedLength) = self.TankId switch
            {
                10000053 => (1, 480d, false),
                10000090 => (10, 336d, false),
                10000104 => (1, 336d, false),
                _ => (1, 480d, true)
            };

            var point = SourcePvpBotSkillPolicy.Mobility(
                context, nearest, seen, nearest.Position, true, length, fixedLength);
            if (point.HasValue)
                return [new(slot, point.Value, nearest.Id)];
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
        if (context.Self.TankId == 10000104 &&
            context.Actor?.Kit is not FalconSourceKit { BotEnhanced: > 0 })
        {
            var point = FalconReloadDash(context, seen, destination);
            if (point.HasValue)
                return [new(1, point.Value, target.Id)];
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
        if (IsBusy(context))
            return [];

        var self = context.Self;
        var pos = self.Position;
        double distance = SourcePvpBotSkillPolicy.Distance(pos, target.Position);
        var result = new List<SourcePvpBotSkillChoice>();

        switch (self.TankId)
        {
            case 10000049:
                if ((target.Marks & 4) != 0 && distance <= 960)
                    result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 960), target.Id));

                if ((target.Marks & 1) != 0 && distance <= 720)
                    result.Add(new(10, destination, target.Id));

                if ((target.Marks & 2) != 0 && distance <= 720)
                    result.Add(new(1, destination, target.Id));

                if (distance <= 720)
                {
                    result.Add(new(1, destination, target.Id));
                    result.Add(new(10, destination, target.Id));
                }

                if (distance <= 960 &&
                    (SourcePvpBotSkillPolicy.Near(target.Position, seen, 192) >= 2 ||
                     target.HpRatio < .5))
                {
                    result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 960), target.Id));
                }
                break;

            case 10000053:
                if (distance <= 240 && seen.Count > 0)
                {
                    var closest = seen
                        .OrderBy(s => SourcePvpBotSkillPolicy.Distance(pos, s.Position))
                        .ThenBy(s => s.Id)
                        .First();
                    var point = SourcePvpBotSkillPolicy.Near(closest.Position, seen, 120) >= 2
                        ? closest.Position
                        : pos;
                    result.Add(new(2, point, closest.Id));
                }

                if (retreat || (distance > 200 && distance <= 560))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 480);
                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }
                break;

            case 10000090:
                if (context.Actor?.Kit is not NatsuSourceKit { BotAura: true } && distance <= 300)
                    result.Add(new(2, pos, self.Id));

                if (distance <= (self.Buffs.Contains(365405) ? 528 : 480))
                    result.Add(new(1, destination, target.Id));

                if (retreat || (distance > 170 && distance <= 480))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 336);
                    if (point.HasValue)
                        result.Add(new(10, point.Value, target.Id));
                }
                break;

            case 10000104:
                if (retreat)
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, true, 336);
                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }

                if (distance <= self.FireRange)
                {
                    if (context.Actor?.Kit is not FalconSourceKit { BotEnhanced: > 0 } &&
                        (self.Mp <= 30 || !retreat))
                    {
                        var point = FalconReloadDash(context, seen, destination);
                        if (point.HasValue)
                            result.Add(new(1, point.Value, target.Id));
                    }

                    if (distance <= 600)
                        result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));

                    if (target.Marks == 0 && self.Mp >= 30)
                        result.Add(new(2, destination, target.Id));

                    if (!blocked)
                        result.Add(new(0, destination, target.Id));
                }
                break;

            case 10000102:
                if (distance <= 360)
                    result.Add(new(10, destination, target.Id));

                if (!retreat && distance <= 540 && self.Mp >= 60)
                    result.Add(new(2, destination, target.Id));

                if (retreat || (distance > 280 && distance <= 540))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 480, fixedLength: true);
                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }
                break;
        }

        return result;
    }

    private static bool IsBusy(SourcePvpBotSkillContext context) =>
        context.Actor?.Kit switch
        {
            TransformerSourceKit t => t.BotReady,
            SupermanSourceKit s => s.BotDash,
            NatsuSourceKit n => n.BotReady || n.BotDash,
            FalconSourceKit f => f.BotDash,
            SaitamaSourceKit sa => sa.BotReady || sa.BotDash,
            _ => false
        };
}