namespace BangBang.Domain;

/// <summary>
/// bot_ai10.py: Ghost Rider (10000038), Phoenix (10000059),
/// Deadpool (10000070), Kaneki (10000076).
/// </summary>
internal sealed class SourcePvpBotAi10 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000038, 10000059, 10000070, 10000076];

    public bool PrefersSlot10LastStand(int tankId) => true;

    public bool SoulRetreatExempt(SourcePvpBotSkillContext context) =>
        IsSoul(context);

    public bool CanRecover(SourcePvpBotSkillContext context) =>
        context.Actor?.Kit is not (
            GhostSourceKit { BotSoul: true } or
            PhoenixSourceKit { BotEgg: true } or
            DeadpoolSourceKit { BotRebirth: true });

    public int BasicRange(SourcePvpBotSkillContext context) =>
        IsSoul(context) ? 168 : context.Self.FireRange;

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000038 => 180,
            10000059 => 170,
            10000070 => 145,
            _ => 300
        };

    public int DesiredRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId == 10000038 && IsSoul(context)
            ? 140
            : DesiredRange(context.Self);

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets)
    {
        if (!CanRecover(context))
            return [];

        var self = context.Self;
        var pos = self.Position;
        long now = context.Actor?.Arena.Now ?? 0;

        var threats = seen.Where(row => !row.Barrier).ToArray();
        int close = SourcePvpBotSkillPolicy.Near(pos, threats, 400);
        bool shot = SourcePvpBotSkillPolicy.Incoming(self, bullets, now);

        switch (self.TankId)
        {
            case 10000059:
                {
                    int friends = context.Allies.Count(ally =>
                        ally.Alive &&
                        ally.Camp == self.Camp &&
                        SourcePvpBotSkillPolicy.Distance(pos, ally.Position) <= 400);

                    if (self.HpRatio < .55 &&
                        (close == 0 || close <= friends || self.HpRatio < .22))
                    {
                        return [new(2, pos, self.Id)];
                    }

                    return [];
                }

            case 10000070:
                if (!self.Buffs.Contains(344101) &&
                    self.HpRatio < .45 &&
                    (shot || close > 0))
                {
                    return [new(10, pos, self.Id)];
                }

                return [];

            case 10000076:
                if (!self.Buffs.Contains(350301) &&
                    (self.HpRatio < .65 ||
                     (self.AttackBlocked && (close > 0 || shot))))
                {
                    return [new(2, pos, self.Id)];
                }

                return [];

            default:
                return [];
        }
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
            case 10000038:
                if (context.Actor?.Kit is GhostSourceKit { BotSoul: true } or GhostSourceKit { BotChanneling: true })
                    return result;

                if (distance <= 192)
                    result.Add(new(10, pos, self.Id));

                if (!retreat && distance <= 264)
                    result.Add(new(2, destination, target.Id));

                if (distance > 192 && distance <= 600)
                    result.Add(new(1, destination, target.Id));
                break;

            case 10000059:
                if (context.Actor?.Kit is PhoenixSourceKit { BotEgg: true } or PhoenixSourceKit { BotDash: true })
                    return result;

                if (distance <= 192)
                    result.Add(new(10, pos, self.Id));

                if ((retreat && distance < 500) ||
                    (!retreat && distance > 260 && distance < 600))
                {
                    var point = SourcePvpBotSkillPolicy.Mobility(
                        context, target, seen, destination, retreat, 432, fixedLength: true);
                    if (point.HasValue)
                        result.Add(new(1, point.Value, target.Id));
                }
                break;

            case 10000070:
                if (context.Actor?.Kit is DeadpoolSourceKit { BotRebirth: true } or DeadpoolSourceKit { BotReady: true })
                    return result;

                bool recast = context.Actor?.Kit is DeadpoolSourceKit { BotHasMark: true } &&
                              self.Buffs.Contains(344212);

                if (!retreat && recast)
                {
                    var follow = MarkedChoice(context, seen);
                    if (follow.HasValue)
                        result.Add(follow.Value);
                }

                if (distance <= 168)
                    result.Add(new(2, destination, target.Id));

                if (!recast && distance <= 600)
                    result.Add(new(1, destination, target.Id));
                break;

            case 10000076:
                if (self.HpRatio < .2 && !self.Buffs.Contains(350301))
                    return result;

                if (SourceMeleeRules.InCone(target.Position, pos, destination, 408, 60))
                    result.Add(new(10, destination, target.Id));

                if (distance > 0 && distance <= 480 &&
                    SourceMeleeRules.InCone(target.Position, pos, destination, 480, 12))
                {
                    result.Add(new(1, destination, target.Id));
                }
                break;
        }

        return result;
    }

    private static bool IsSoul(SourcePvpBotSkillContext context) =>
        context.Self.TankId == 10000038 &&
        context.Actor?.Kit is GhostSourceKit { BotSoul: true };

    private static SourcePvpBotSkillChoice? MarkedChoice(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen)
    {
        var self = context.Self;
        var pos = self.Position;
        var target = seen.FirstOrDefault(row =>
            row.Marks > 0 &&
            SourcePvpBotSkillPolicy.Distance(pos, row.Position) <= 600);

        if (target is null)
            return null;

        var end = context.BlinkDestination(pos, target.Position);

        if (!SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, end))
            return null;

        if (self.HpRatio < .35 && !self.Buffs.Contains(344101))
            return null;

        return new(1, target.Position, target.Id);
    }
}