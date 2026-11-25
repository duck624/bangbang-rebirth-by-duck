namespace BangBang.Domain;

/// <summary>
/// bot_ai20.py: Lạc Long Quân (10000094), Magneto (10000097),
/// Nữ Thần Thời Gian (10000113).
/// </summary>
internal sealed class SourcePvpBotAi20 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000094, 10000097, 10000113];

    public bool PrefersSlot10LastStand(int tankId) => true;

    public int BasicRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId switch
        {
            10000094 => context.Actor?.Kit is LacLongQuanSourceKit { BotForm: not null } ? 480 : 336,
            10000113 => 720,
            _ => 480
        };

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000094 => 180,
            10000113 => 500,
            _ => 400
        };

    public int DesiredRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId == 10000094 &&
        context.Actor?.Kit is LacLongQuanSourceKit { BotForm: not null }
            ? 340
            : DesiredRange(context.Self);

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets)
    {
        var self = context.Self;
        if (self.TankId != 10000113 || context.Actor is not { } actor)
            return [];

        var pos = self.Position;
        long now = actor.Arena.Now;

        var friends = actor.Arena.Actors
            .Where(a =>
                a.Alive &&
                a.Camp == self.Camp &&
                a.Info.Summon is null &&
                !a.Stasis &&
                SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 480 &&
                TimeGoddessSourceKit.Clear(actor, pos, a.PositionAt(now), now))
            .ToArray();

        var threatened = friends
            .Where(a =>
                (SourcePvpBotSkillPolicy.Near(a.PositionAt(now), seen, 480) > 0 ||
                 (a.Id == self.Id && SourcePvpBotSkillPolicy.Incoming(self, bullets, now))) &&
                !a.HasBuff(389301, now))
            .ToArray();

        var result = new List<SourcePvpBotSkillChoice>();

        if (threatened.Length > 0 &&
            (recovering ||
             threatened.Any(a => SourcePvpBotSkillPolicy.Ratio(a) < .65) ||
             seen.Count >= 2))
        {
            var best = threatened.MinBy(SourcePvpBotSkillPolicy.Ratio)!;
            result.Add(new(2, best.PositionAt(now), best.Id));
        }

        var wounded = friends
            .Where(a => SourcePvpBotSkillPolicy.Ratio(a) < .8)
            .ToArray();

        if (wounded.Length > 0)
        {
            var best = wounded.MinBy(SourcePvpBotSkillPolicy.Ratio)!;
            var point = best.PositionAt(now);
            bool covered = actor.Arena.Actors.Any(a =>
                a.Alive &&
                a.Camp == self.Camp &&
                a.Info.Summon?.Template == 389401 &&
                SourcePvpBotSkillPolicy.Distance(a.PositionAt(now), point) <= 240);

            if (!covered || SourcePvpBotSkillPolicy.Ratio(best) < .4 || wounded.Length >= 3)
                result.Add(new(10, point, best.Id));
        }

        if (self.Mp >= 20)
        {
            var healable = actor.Arena.Actors
                .Where(a =>
                    a.Id != self.Id &&
                    a.Alive &&
                    a.Camp == self.Camp &&
                    a.Info.Summon is null &&
                    !a.Stasis &&
                    SourcePvpBotSkillPolicy.Ratio(a) < .8 &&
                    SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) is > 24 and <= 720)
                .ToArray();

            if (healable.Length > 0)
            {
                var best = healable.MinBy(SourcePvpBotSkillPolicy.Ratio)!;
                result.Add(new(0, best.PositionAt(now), best.Id));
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
            case 10000094:
                {
                    var lac = context.Actor?.Kit as LacLongQuanSourceKit;
                    if (lac is { BotForm: { } form })
                    {
                        int stacks = context.Actor is { } actor && actor.HasBuff(387313, now)
                            ? actor.Buffs.Get(387313, now)!.Stacks
                            : 0;

                        if (!form.Used &&
                            distance <= 600 &&
                            (stacks >= 4 || form.End - now < 1800 || target.HpRatio < .2))
                        {
                            result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));
                        }
                    }
                    else if (distance <= 480 && (!retreat || distance <= 240))
                    {
                        result.Add(new(2, pos, self.Id));
                    }

                    if (distance <= 192)
                        result.Add(new(10, target.Position, target.Id));

                    bool second = lac is not null && now < lac.BotSecondUntil;
                    if (distance > 180 || retreat || second)
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, second ? 240 : 192);
                        if (point.HasValue)
                            result.Add(new(1, point.Value, target.Id));
                    }
                    break;
                }

            case 10000097:
                {
                    var tanks = seen.Where(s => s.IsTank).ToArray();
                    if (tanks.Length > 0 &&
                        !self.Buffs.Contains(372301) &&
                        (tanks.Length >= 2 || target.HpRatio < .5 || distance <= 360))
                    {
                        result.Add(new(2, pos, self.Id));
                    }

                    if (distance <= 600)
                    {
                        var point = SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600);
                        if ((target.Marks & 2) == 0)
                            result.Add(new(1, point, target.Id));

                        result.Add(new(10, point, target.Id));
                    }
                    break;
                }

            case 10000113:
                if (distance <= 720 && (target.Marks & 1) == 0)
                    result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 720), target.Id));

                if (blocked && distance <= 720 && self.Mp >= 20)
                    result.Add(new(0, destination, target.Id));
                break;
        }

        return result;
    }
}
