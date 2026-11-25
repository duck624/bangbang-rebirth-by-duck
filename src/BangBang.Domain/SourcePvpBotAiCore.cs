namespace BangBang.Domain;

/// <summary>
/// Các nhánh tank cốt lõi trong bot_ai.py:
/// Gundam (10000019), Iron Man (10000001), Quan Vũ (10000056),
/// Captain (10000031), Mermaid (10000065).
/// </summary>
internal sealed class SourcePvpBotAiCore : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000019, 10000001, 10000056, 10000031, 10000065];

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000056 => 125,
            10000031 => 340,
            _ => 420
        };

    public bool AllowBackpedal(SourcePvpBotSkillSelf self, int desiredRange) =>
        self.TankId != 10000056 && desiredRange > 200;

    public bool NeedsAimSteer(int tankId) => tankId == 10000001;

    public bool IsChanneling(SourcePvpBotSkillContext context) =>
        context.Actor?.Kit is IronManSourceKit { BotChanneling: true };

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
        double distance = SourcePvpBotSkillPolicy.Distance(self.Position, target.Position);
        var result = new List<SourcePvpBotSkillChoice>();

        switch (self.TankId)
        {
            case 10000019:
                if (distance < 270 || retreat)
                    result.Add(new(10, destination, target.Id));
                if (distance < 560)
                    result.Add(new(1, destination, target.Id));
                if (distance < 650 && (seen.Count > 1 || target.HpRatio < .65))
                    result.Add(new(2, destination, target.Id));
                break;

            case 10000001:
                if (distance < 600)
                    result.Add(new(1, destination, target.Id));
                if (distance < 650)
                    result.Add(new(10, destination, target.Id));
                if (distance < 550 && !retreat && AllyCount(context) >= 2)
                    result.Add(new(2, destination, target.Id));
                break;

            case 10000056:
                if (distance <= 288 && target.HpRatio < .30)
                    result.Add(new(2, destination, target.Id));
                if (distance <= 216)
                    result.Add(new(10, destination, target.Id));
                bool secondOpen = context.Actor?.Kit is QuanVuSourceKit qv &&
                                  qv.BotSecondUntil > now;
                if ((secondOpen && distance < 480) ||
                    (distance > 200 && !retreat))
                {
                    result.Add(new(1, destination, target.Id));
                }
                break;

            case 10000031:
                if (context.Actor is { } actor)
                {
                    var allies = actor.Arena.Actors
                        .Where(a =>
                            a.Alive &&
                            a.Camp == self.Camp &&
                            a.Info.MapNpc is null &&
                            SourcePvpBotSkillPolicy.Distance(self.Position, a.PositionAt(now)) < 600)
                        .ToArray();

                    if (allies.Length > 0)
                    {
                        var weak = allies.MinBy(SourcePvpBotSkillPolicy.Ratio)!;
                        if (SourcePvpBotSkillPolicy.Ratio(weak) < .6)
                            result.Add(new(10, destination, weak.Id));
                        if (allies.Length > 1 && (self.HpRatio < .65 || seen.Count >= 2))
                            result.Add(new(2, destination, self.Id));
                    }
                }
                if (distance < 560)
                    result.Add(new(1, destination, target.Id));
                break;

            case 10000065:
                if (distance < 600)
                    result.Add(new(1, destination, target.Id));
                if (distance < 620)
                    result.Add(new(10, destination, target.Id));
                if (distance < 750 && (seen.Count >= 2 || retreat))
                    result.Add(new(2, destination, target.Id));
                break;
        }

        return result;
    }

    private static int AllyCount(SourcePvpBotSkillContext context) =>
        context.Allies.Count(a =>
            a.Alive &&
            a.Camp == context.Self.Camp &&
            a.IsTank &&
            SourcePvpBotSkillPolicy.Distance(context.Self.Position, a.Position) < 600);
}