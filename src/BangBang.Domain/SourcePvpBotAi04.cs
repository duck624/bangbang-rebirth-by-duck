namespace BangBang.Domain;

/// <summary>
/// bot_ai04.py: Hulk (10000034), Wukong (10000036), Luffy (10000046),
/// Edwina (10000066), Ox (10000103).
/// </summary>
internal sealed class SourcePvpBotAi04 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000034, 10000036, 10000046, 10000066, 10000103];

    public int BasicRange(SourcePvpBotSkillSelf self) =>
        self.TankId == 10000036 && self.Buffs.Contains(310111)
            ? 192
            : self.FireRange;

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000034 => 140,
            10000036 => 135,
            10000046 => 250,
            10000103 => 180,
            _ => 340
        };

    public int DesiredRange(SourcePvpBotSkillContext context)
    {
        if (context.Self.TankId != 10000066)
            return DesiredRange(context.Self);

        if (context.Actor is { } actor)
        {
            bool channeling = actor.Kit is EdwinaSourceKit { BotChanneling: true };
            bool readyE = actor.Mp >= 30 &&
                          context.Self.HpRatio > .4 &&
                          actor.Cooldowns.TryGetValue(1, out long cd) &&
                          cd <= actor.Arena.Now;

            if (channeling || readyE)
                return 90;
        }

        return 340;
    }

    public bool AllowBackpedal(SourcePvpBotSkillSelf self, int desiredRange) =>
        desiredRange >= 200;

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering)
    {
        var self = context.Self;
        var pos = self.Position;

        if (self.TankId == 10000034 && !self.Buffs.Contains(308601))
        {
            if (self.HpRatio < .45 ||
                (self.HpRatio < .8 && SourcePvpBotSkillPolicy.Near(pos, seen, 300) > 0))
            {
                return [new(2, pos, self.Id)];
            }
        }

        if (self.TankId == 10000066)
        {
            var combat = seen
                .Where(row => !row.Barrier && !row.Structure)
                .ToArray();

            bool channeling = context.Actor?.Kit is EdwinaSourceKit { BotChanneling: true };

            if (channeling)
            {
                if (self.Mp < 20 || SourcePvpBotSkillPolicy.Near(pos, combat, 200) == 0)
                    return [new(1, pos, self.Id)];
            }
            else if (self.Mp >= 30 && SourcePvpBotSkillPolicy.Near(pos, combat, 140) > 0)
            {
                return [new(1, pos, self.Id)];
            }
        }

        return [];
    }

    public IReadOnlyList<SourcePvpBotSkillChoice> CcBreakChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets,
        MapPoint destination,
        bool retreat,
        bool blocked,
        long now)
    {
        if (context.Self.TankId != 10000066)
            return [];

        return Choices(context, target, seen, bullets, destination, retreat, blocked, now)
            .Where(c => c.Slot == 10)
            .ToArray();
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
            case 10000034:
                if (distance <= 190)
                    result.Add(new(10, pos, self.Id));

                if ((retreat && distance < 320) ||
                    (!retreat && distance > 220 && distance < 550))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 408);

                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }
                break;

            case 10000036:
                // Chờ E đưa bot vào tầm đánh trước khi tung chiêu mới cắt ngang.
                if (self.Buffs.Contains(310211) && distance > 192)
                    return result;

                if (!retreat && !blocked && distance <= 185 && self.Buffs.Contains(310111))
                    result.Add(new(0, destination, target.Id));

                if (distance <= 210)
                    result.Add(new(10, pos, self.Id));

                if ((retreat && distance < 320) ||
                    (!retreat && distance > 220 && distance < 560))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 384, fixedLength: true);

                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }

                if (retreat && distance < 260)
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, true, 264, blink: true);

                    if (point.HasValue)
                        result.Add(new(2, point.Value, target.Id));
                }
                else if (!retreat && distance <= 430 &&
                         (cluster >= 2 || target.HpRatio < .55 || distance < 200))
                {
                    var point = SourcePvpBotSkillPolicy.AimInRange(pos, destination, 264);
                    var endpoint = context.BlinkDestination(pos, point);

                    if (SourcePvpBotSkillPolicy.Distance(endpoint, target.Position) <= 185 &&
                        SourcePvpBotSkillPolicy.MobilityGoalOk(context, endpoint))
                    {
                        result.Add(new(2, point, target.Id));
                    }
                }
                break;

            case 10000046:
                if (distance <= 335 && (!retreat || self.Buffs.Contains(320101)))
                    result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 360), target.Id));
                if (distance <= 350)
                    result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 360), target.Id));
                break;

            case 10000066:
                if (context.Actor is { } edwina && edwina.ForcedUntil > now)
                    return result;

                bool escape = retreat ||
                              (distance < 300 && (self.HpRatio < .45 || self.AttackBlocked));

                if ((escape && distance < 360) ||
                    (!escape && distance > 200 && distance < 520))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, escape, 336, fixedLength: true);

                    if (point.HasValue)
                        result.Add(new(10, point.Value, target.Id));
                }
                else if (distance < 240 && (self.HpRatio < .65 || self.Mp < 40))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, true, 336, fixedLength: true);

                    if (point.HasValue)
                        result.Add(new(10, point.Value, target.Id));
                }

                if (distance <= 590 &&
                    (cluster >= 2 || target.HpRatio < .65 || self.HpRatio < .65 || self.Mp < 40))
                {
                    result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));
                }
                break;

            case 10000103:
                if (distance <= 235)
                    result.Add(new(10, pos, self.Id));

                if ((retreat && distance < 320) ||
                    (!retreat && distance > 210 && distance < 520))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 408);

                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }

                if (distance <= 680 &&
                    (cluster >= 2 || target.HpRatio < .6 || retreat || distance < 300))
                {
                    result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 720), target.Id));
                }
                break;
        }

        return result;
    }
}