namespace BangBang.Domain;

/// <summary>
/// bot_ai15.py: Pegasus (10000035), Wolf (10000040),
/// Apocalypse (10000072), Erlang (10000087).
/// </summary>
internal sealed class SourcePvpBotAi15 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000035, 10000040, 10000072, 10000087];

    public bool PrefersSlot10LastStand(int tankId) =>
        tankId is 10000040 or 10000072 or 10000087;

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000035 => 180,
            10000040 => 135,
            10000072 => 400,
            _ => 145
        };

    public int DesiredRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId == 10000035 &&
        context.Actor?.Kit is PegasusSourceKit { BotVanishBegin: not null }
            ? 110
            : DesiredRange(context.Self);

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

        if (self.TankId == 10000035 && context.Actor?.Kit is PegasusSourceKit pegasus)
        {
            if (pegasus.BotVanishBegin is { } begin)
            {
                if (now < begin + 1000)
                    return [];

                bool safe =
                    SourcePvpBotSkillPolicy.Near(pos, seen, 360) == 0 &&
                    !SourcePvpBotSkillPolicy.Incoming(self, bullets, now);

                if (safe || (!recovering && self.HpRatio >= .4 && SourcePvpBotSkillPolicy.Near(pos, seen, 144) > 0))
                    return [new(1, pos, self.Id)];
            }
            else if ((recovering || self.HpRatio < .4 || pegasus.BotWardCount == 0) &&
                     (SourcePvpBotSkillPolicy.Near(pos, seen, 300) > 0 ||
                      SourcePvpBotSkillPolicy.Incoming(self, bullets, now)))
            {
                return [new(1, pos, self.Id)];
            }
        }

        if (self.TankId == 10000087 && recovering)
        {
            var end = DogLanding(context, seen, now, target: null, retreat: true);
            if (end.HasValue)
                return [new(1, end.Value, self.Id)];

            var goal = context.Goal ?? pos;
            if (context.Actor?.Kit is not ErlangSourceKit { BotDog: not null } &&
                seen.Count > 0 &&
                SourcePvpBotSkillPolicy.Distance(pos, goal) >= 144)
            {
                return [new(1, goal, self.Id)];
            }
        }

        return [];
    }

    public IReadOnlyList<SourcePvpBotSkillChoice> StructureChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        MapPoint destination,
        bool retreat)
    {
        if (context.Self.TankId != 10000072 ||
            context.Actor?.Kit is ApocalypseSourceKit { BotReady: true })
        {
            return [];
        }

        if (BurstActive(context))
            return [new(0, destination, target.Id)];

        double distance = SourcePvpBotSkillPolicy.Distance(context.Self.Position, target.Position);
        var result = new List<SourcePvpBotSkillChoice>();

        if (distance <= 600)
            result.Add(new(10, destination, target.Id));

        if (distance <= 480)
            result.Add(new(1, destination, target.Id));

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
            case 10000035:
                {
                    var pegasus = context.Actor?.Kit as PegasusSourceKit;
                    if (pegasus is { BotVanishBegin: not null })
                        return result;

                    if (distance <= 480)
                        result.Add(new(2, destination, target.Id));

                    if (distance <= 600)
                        result.Add(new(10, destination, target.Id));

                    if (distance <= 144 && (pegasus is null || pegasus.BotWardCount == 0))
                        result.Add(new(1, pos, self.Id));
                    break;
                }

            case 10000040:
                if (distance <= 192)
                    result.Add(new(2, destination, target.Id));

                if (distance <= 168)
                    result.Add(new(10, destination, target.Id));

                if (retreat || distance > 200)
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 360, fixedLength: true);
                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }
                break;

            case 10000072:
                if (distance <= 168 && retreat)
                    result.Add(new(10, destination, target.Id));

                if (distance <= self.FireRange && !blocked && BurstActive(context))
                {
                    result.Add(new(0, destination, target.Id));
                    return result;
                }

                if (distance <= 840 &&
                    (distance >= 360 || SourcePvpBotSkillPolicy.Near(target.Position, seen, 120) >= 2))
                {
                    result.Add(new(2, destination, target.Id));
                }

                if (distance <= 600)
                    result.Add(new(10, destination, target.Id));

                if (distance <= 480)
                    result.Add(new(1, destination, target.Id));
                break;

            case 10000087:
                {
                    var erlang = context.Actor?.Kit as ErlangSourceKit;
                    var end = DogLanding(context, seen, now, target, retreat);
                    if (end.HasValue)
                        result.Add(new(1, end.Value, target.Id));

                    if (distance <= 192 && target.Marks == 0)
                        result.Add(new(10, destination, target.Id));

                    double spaceRange = erlang is { BotPhase: 3 } && now < erlang.BotPhaseEnd ? 600 : 192;
                    if (distance <= spaceRange)
                        result.Add(new(2, destination, target.Id));

                    if (distance <= 192)
                        result.Add(new(10, destination, target.Id));

                    if (erlang is not { BotDog: not null } && distance <= 720)
                    {
                        var point = retreat ? (context.Goal ?? pos) : destination;
                        if (point != pos)
                            result.Add(new(1, point, target.Id));
                    }
                    break;
                }
        }

        return result;
    }

    private static bool BurstActive(SourcePvpBotSkillContext context) =>
        (context.Actor?.Kit is ApocalypseSourceKit { BotBurstCount: > 0 } &&
         context.Self.Buffs.Contains(346131)) ||
        context.Self.Buffs.Contains(346121);

    private static bool IsBusy(SourcePvpBotSkillContext context, long now)
    {
        if (context.Actor is { } actor && now < actor.ForcedUntil)
            return true;

        return context.Actor?.Kit switch
        {
            PegasusSourceKit p => p.BotReady,
            ApocalypseSourceKit a => a.BotReady,
            ErlangSourceKit e => e.BotReady,
            _ => false
        };
    }

    private static MapPoint? DogLanding(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        long now,
        SourcePvpBotTargetObservation? target,
        bool retreat)
    {
        var self = context.Self;
        if (context.Actor?.Kit is not ErlangSourceKit { BotDog: { } dog } ||
            !self.Buffs.Contains(361201) ||
            now + 50 >= dog.Finish)
        {
            return null;
        }

        double ratio = (now + 50d - dog.Begin) / Math.Max(1d, dog.Finish - dog.Begin);
        var point = SourceGeometry.PointAt(dog.Start, dog.End, ratio);
        var pos = self.Position;
        var end = context.BlinkDestination(pos, point);

        if (SourcePvpBotSkillPolicy.Distance(pos, end) < 72d ||
            !SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, end))
        {
            return null;
        }

        if (retreat)
        {
            var goal = context.Goal ?? pos;
            if (SourcePvpBotSkillPolicy.Distance(end, goal) > SourcePvpBotSkillPolicy.Distance(pos, goal) - 72d)
                return null;

            if (seen.Count > 0 &&
                seen.Min(s => SourcePvpBotSkillPolicy.Distance(end, s.Position)) <
                seen.Min(s => SourcePvpBotSkillPolicy.Distance(pos, s.Position)) + 72d)
            {
                return null;
            }
        }
        else if (target is null ||
                 self.HpRatio < .4 ||
                 SourcePvpBotSkillPolicy.Distance(end, target.Position) > 192d ||
                 SourcePvpBotSkillPolicy.Distance(end, target.Position) >
                 SourcePvpBotSkillPolicy.Distance(pos, target.Position) - 60d)
        {
            return null;
        }

        return end;
    }
}