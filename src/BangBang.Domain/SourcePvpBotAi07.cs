namespace BangBang.Domain;

/// <summary>
/// bot_ai07.py: Fire God (10000105), Chu Du (10000112), Medusa (10000058),
/// Gilgamesh (10000088), Tư Mã Ý (10000098).
/// </summary>
internal sealed class SourcePvpBotAi07 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000105, 10000112, 10000058, 10000088, 10000098];

    public int BasicRange(SourcePvpBotSkillContext context)
    {
        if (context.Self.TankId == 10000105 &&
            context.Actor is { } actor &&
            actor.Kit is FireGodSourceKit fireGod &&
            fireGod.BotMeleeStage(actor.Arena.Now) is { } stage)
        {
            return stage == 2 ? 216 : 192;
        }

        return context.Self.FireRange;
    }

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000105 => self.Buffs.Contains(380301) ? 160 : 330,
            10000112 => 420,
            10000058 => 380,
            10000088 => 500,
            _ => 340
        };

    public int DesiredRange(SourcePvpBotSkillContext context)
    {
        if (context.Self.TankId == 10000105 &&
            context.Actor is { } actor &&
            actor.Kit is FireGodSourceKit fireGod &&
            (fireGod.BotMeleeStage(actor.Arena.Now).HasValue ||
             context.Self.Buffs.Contains(380301)))
        {
            return 160;
        }

        return DesiredRange(context.Self);
    }

    public bool AllowBackpedal(SourcePvpBotSkillSelf self, int desiredRange) =>
        desiredRange > 200;

    public bool PrefersSlot10LastStand(int tankId) =>
        tankId is 10000058 or 10000088 or 10000098;

    public bool NeedsAimSteer(int tankId) =>
        tankId is 10000112 or 10000058;

    public bool NeedsFullSeenForSupport(int tankId) =>
        tankId == 10000112;

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets)
    {
        var self = context.Self;
        var pos = self.Position;
        long now = context.Actor?.Arena.Now ?? 0;

        if (self.TankId == 10000112)
        {
            if (context.Actor is { } chuActor &&
                chuActor.Kit is ChuDuSourceKit { BotChanneling: true } &&
                !chuActor.Sealed(10, now) &&
                (recovering ||
                 SourcePvpBotSkillPolicy.Near(pos, seen, 480) == 0 ||
                 self.Mp < 20))
            {
                return [new(10, pos, self.Id)];
            }

            var combat = seen
                .Where(row => !row.Structure && !row.Barrier)
                .ToArray();

            if (combat.Length >= 2 || combat.Any(row => row.HpRatio < .4))
                return [new(2, pos, self.Id)];
        }

        if (self.TankId == 10000088 && !self.Buffs.Contains(362401))
        {
            if ((SourcePvpBotSkillPolicy.Near(pos, seen, 650) > 0 && !recovering) ||
                SourcePvpBotSkillPolicy.Incoming(self, bullets, now))
            {
                return [new(10, pos, self.Id)];
            }
        }

        if (self.TankId == 10000105 &&
            !self.Buffs.Contains(380401) &&
            SourcePvpBotSkillPolicy.Incoming(self, bullets, now))
        {
            return [new(10, pos, self.Id)];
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
            context.Self.TankId != 10000088 ||
            context.Actor is not { Alive: true } actor ||
            actor.Kit is not GilgameshSourceKit { BotSweepDirection: { } dir } ||
            seen.Count == 0)
        {
            return goal;
        }

        long now = actor.Arena.Now;
        var pos = actor.PositionAt(now);
        var nearest = seen.MinBy(row => SourcePvpBotSkillPolicy.Distance(pos, row.Position))!;
        double lateral = (nearest.Position.X - pos.X) * -dir.Y + (nearest.Position.Y - pos.Y) * dir.X;
        double step = Math.Clamp(lateral, -96d, 96d);
        var point = new MapPoint(
            Math.Round(pos.X - dir.Y * step, MidpointRounding.ToEven),
            Math.Round(pos.Y + dir.X * step, MidpointRounding.ToEven));

        if (SourcePvpBotSkillPolicy.MobilityGoalOk(context, point) &&
            actor.Arena.Map.WalkEnd(pos, point, actor.Arena.WaterRectangles(now)) == point)
        {
            return point;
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
        var result = new List<SourcePvpBotSkillChoice>();

        switch (self.TankId)
        {
            case 10000105:
                if (context.Actor?.Kit is FireGodSourceKit fg &&
                    fg.BotMeleeStage(now).HasValue &&
                    distance <= BasicRange(context))
                {
                    result.Add(new(0, destination, target.Id));
                }

                if ((retreat && distance < 360) ||
                    (!retreat && distance > 220 && distance < 600))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 480);

                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }

                if (distance <= 250 && !self.Buffs.Contains(380401))
                    result.Add(new(10, destination, target.Id));

                if (distance <= 240 && (!retreat || distance < 160))
                    result.Add(new(2, destination, target.Id));
                break;

            case 10000112:
                if (distance <= 600)
                {
                    var point = SourcePvpBotSkillPolicy.AimInRange(pos, destination, 480);
                    if (SafeChuE(context, seen, point, now))
                        result.Add(new(1, point, target.Id));
                }

                if (context.Actor?.Kit is not ChuDuSourceKit { BotChanneling: true } &&
                    !retreat && distance <= 450 && self.Mp >= 30)
                {
                    result.Add(new(10, destination, target.Id));
                }
                break;

            case 10000058:
                if (distance <= 600)
                    result.Add(new(1, destination, target.Id));
                if (distance <= 460)
                    result.Add(new(10, destination, target.Id));
                if (context.Actor?.Kit is not MedusaSourceKit { BotChanneling: true } &&
                    distance <= 570 && self.Mp >= 50 &&
                    (cluster >= 2 || distance <= 420))
                {
                    result.Add(new(2, destination, target.Id));
                }
                break;

            case 10000088:
                if (distance <= 600)
                    result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));

                if (!retreat &&
                    context.Actor?.Kit is not GilgameshSourceKit { BotSweepDirection: not null } &&
                    distance <= 800 && (cluster >= 2 || distance <= 600))
                {
                    result.Add(new(2, destination, target.Id));
                }
                break;

            case 10000098:
                {
                    var orbs = context.Actor is { } simaActor
                        ? GroundOrbs(simaActor)
                        : [];

                    var push = PushAim(pos, orbs, destination, now);

                    if (push.HasValue)
                        result.Add(new(10, push.Value, target.Id));
                    else if (distance <= 360)
                        result.Add(new(10, destination, target.Id));

                    int held = context.Actor?.Kit is SimayiSourceKit sima ? sima.BotOrbCount : 0;
                    int needed = target.HpRatio < .3 ? 1 : 2;

                    if (distance <= 720 && held + orbs.Length >= needed)
                        result.Add(new(2, destination, target.Id));

                    if (distance <= 600)
                        result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));
                    break;
                }
        }

        return result;
    }

    private static bool SafeChuE(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint point,
        long now)
    {
        if (context.Actor is not { } actor)
            return true;

        var pos = context.Self.Position;
        double distance = SourcePvpBotSkillPolicy.Distance(pos, point);

        if (distance <= 0 || distance > 168 ||
            actor.Kit.CcImmune(false) ||
            actor.Arena.Controls.CcImmune(actor.ControlState(), now))
        {
            return true;
        }

        var endpoint = actor.MoveDestination(
            pos, SourceGeometry.PointAt(point, pos, 1d + 240d / distance));

        return SourcePvpBotSkillPolicy.MobilityGoalOk(context, endpoint) &&
               SourcePvpBotSkillPolicy.Near(endpoint, seen, 216) <=
                   SourcePvpBotSkillPolicy.Near(pos, seen, 216);
    }

    private static SourceActorState[] GroundOrbs(SourceActorState actor) =>
        actor.Arena.Actors
            .Where(a =>
                a.Alive &&
                a.Kit is SimaOrbSourceKit orb &&
                orb.Owner == actor.Id)
            .ToArray();

    private static MapPoint? PushAim(
        MapPoint pos,
        SourceActorState[] orbs,
        MapPoint dest,
        long now)
    {
        foreach (var orb in orbs)
        {
            if (orb.Kit is SimaOrbSourceKit { BotPushed: true })
                continue;

            var start = orb.PositionAt(now);
            double distance = SourcePvpBotSkillPolicy.Distance(pos, start);

            if (distance <= 0 || distance > 384)
                continue;

            var end = SourceGeometry.PointAt(pos, start, 1d + 480d / distance);

            if (SourceGeometry.CircleContact(start, end, dest, dest, 60) is not null)
                return start;
        }

        return null;
    }
}