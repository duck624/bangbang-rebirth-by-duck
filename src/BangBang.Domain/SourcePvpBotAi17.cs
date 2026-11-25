using System.Globalization;

namespace BangBang.Domain;

/// <summary>
/// bot_ai17.py: Noel (10000054), Dracula (10000057),
/// Tào Tháo (10000091), Daredevil (10000115).
/// </summary>
internal sealed class SourcePvpBotAi17 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000054, 10000057, 10000091, 10000115];

    public bool PrefersSlot10LastStand(int tankId) =>
        tankId is 10000054 or 10000091 or 10000115;

    public bool CanRecover(SourcePvpBotSkillContext context) =>
        !IsBusy(context);

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000054 => 400,
            10000057 => 230,
            10000091 => 180,
            _ => self.Buffs.Contains(391307) ? 170 : 320
        };

    public int DesiredRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId == 10000057 &&
        context.Actor?.Kit is DraculaSourceKit { BotBatBegin: not null } &&
        context.Self.HpRatio > .45
            ? 100
            : DesiredRange(context.Self);

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets)
    {
        if (IsBusy(context))
            return [];

        var self = context.Self;
        var pos = self.Position;
        long now = context.Actor?.Arena.Now ?? 0;
        var threats = seen.Where(s => s.IsTank).ToArray();

        switch (self.TankId)
        {
            case 10000054:
                if (context.Actor is { } noelActor)
                {
                    var injured = noelActor.Arena.Actors
                        .Where(a =>
                            a.Alive &&
                            a.Camp == self.Camp &&
                            a.Info.Summon is null &&
                            !a.Kit.EffectsBlocked &&
                            SourcePvpBotSkillPolicy.Ratio(a) < .65 &&
                            SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 600)
                        .ToArray();

                    if (injured.Length > 0)
                    {
                        var ally = injured.MinBy(SourcePvpBotSkillPolicy.Ratio)!;
                        var point = Direction(noelActor, ally.PositionAt(now), now);
                        return [new(1, point, ally.Id), new(10, point, ally.Id)];
                    }
                }

                return [];

            case 10000057:
                {
                    var dracula = context.Actor?.Kit as DraculaSourceKit;
                    if (dracula is not { BotBatBegin: not null } &&
                        (SourcePvpBotSkillPolicy.Incoming(self, bullets, now) ||
                         (self.HpRatio < .4 && SourcePvpBotSkillPolicy.Near(pos, threats, 360) > 0)))
                    {
                        return [new(1, pos, self.Id)];
                    }

                    if (self.HpRatio >= .75 &&
                        dracula is not { BotHasLink: true } &&
                        !recovering &&
                        !SourcePvpBotAi16.MustTravel(context) &&
                        SourcePvpBotSkillPolicy.Near(pos, threats, 300) == 0 &&
                        context.Actor is { } actor)
                    {
                        var candidates = actor.Arena.Actors
                            .Where(a =>
                                a.Id != self.Id &&
                                a.Alive &&
                                a.Camp == self.Camp &&
                                a.Info.Summon is null &&
                                !a.Untargetable &&
                                SourcePvpBotSkillPolicy.Ratio(a) < .25 &&
                                SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 264 &&
                                SourcePvpBotSkillPolicy.Near(a.PositionAt(now), threats, 360) > 0)
                            .ToArray();

                        if (candidates.Length > 0)
                        {
                            var ally = candidates.MinBy(SourcePvpBotSkillPolicy.Ratio)!;
                            return [new(2, ally.PositionAt(now), ally.Id)];
                        }
                    }

                    return [];
                }

            case 10000091:
                if (context.Actor?.Kit is not CaoCaoSourceKit { BotAura: true } &&
                    recovering &&
                    SourcePvpBotSkillPolicy.Near(pos, threats, 240) > 0)
                {
                    return [new(10, pos, self.Id)];
                }

                return [];

            case 10000115:
                if ((self.AttackBlocked || recovering) &&
                    (SourcePvpBotSkillPolicy.Near(pos, threats, 192) > 0 ||
                     SourcePvpBotSkillPolicy.Incoming(self, bullets, now)) &&
                    ProjectedHp(context) > .18 &&
                    !self.Buffs.Contains(391307))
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
        if (IsBusy(context))
            return [];

        var self = context.Self;
        var pos = self.Position;
        double distance = SourcePvpBotSkillPolicy.Distance(pos, target.Position);
        var result = new List<SourcePvpBotSkillChoice>();

        switch (self.TankId)
        {
            case 10000054:
                if (target.IsTank &&
                    distance <= 600 &&
                    target.HpRatio > .25 &&
                    (target.Marks & 3) == 0 &&
                    (retreat || self.HpRatio < .55 || SourcePvpBotSkillPolicy.Near(pos, seen, 600) >= 2))
                {
                    result.Add(new(2, destination, target.Id));
                }

                if (distance <= 720)
                {
                    result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 720), target.Id));
                    int eCount = context.Actor?.Kit is NoelSourceKit noel ? noel.BotECount : 2;
                    if (eCount > 1 || self.HpRatio < .65 || target.HpRatio < .25)
                        result.Add(new(1, destination, target.Id));
                }
                break;

            case 10000057:
                {
                    var dracula = context.Actor?.Kit as DraculaSourceKit;
                    if (target.IsTank &&
                        distance <= 264 &&
                        dracula is not { BotHasLink: true } &&
                        self.HpRatio + .2 < target.HpRatio &&
                        !SourcePvpBotAi16.MustTravel(context))
                    {
                        result.Add(new(2, target.Position, target.Id));
                    }

                    if (dracula is not { BotBatBegin: not null } && distance <= 360)
                    {
                        result.Add(new(1, pos, self.Id));
                    }
                    else if (dracula is { BotBatBegin: { } begin } &&
                             now >= begin + 500 &&
                             !retreat &&
                             distance <= 120 &&
                             target.HpRatio < .2)
                    {
                        result.Add(new(1, pos, self.Id));
                    }

                    if (target.IsTank && distance <= 360 && dracula is not { BotHasLink: true } && !retreat)
                        result.Add(new(10, target.Position, target.Id));
                    break;
                }

            case 10000091:
                {
                    var caocao = context.Actor?.Kit as CaoCaoSourceKit;
                    var landing = context.Actor is { } actor
                        ? actor.MoveDestination(pos, target.Position)
                        : target.Position;

                    if (target.IsTank &&
                        target.Marks == 0 &&
                        distance <= 264 &&
                        !retreat &&
                        !SourcePvpBotAi16.MustTravel(context) &&
                        SourcePvpBotSkillPolicy.Distance(landing, target.Position) <= 72 &&
                        SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, landing))
                    {
                        result.Add(new(2, target.Position, target.Id));
                    }

                    if (caocao is not { BotAura: true } && distance <= 240)
                        result.Add(new(10, pos, self.Id));

                    if (distance <= 480)
                        result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 480), target.Id));
                    break;
                }

            case 10000115:
                {
                    if (self.Buffs.Contains(391111) && distance <= 480 && !blocked)
                    {
                        result.Add(new(0, destination, target.Id));
                        return result;
                    }

                    if (context.Actor?.Kit is DaredevilSourceKit { BotHasLedger: true })
                        return result;

                    double predicted = ProjectedHp(context);
                    if (predicted <= .18)
                        return result;

                    if (distance <= 192 && !self.Buffs.Contains(391307))
                        result.Add(new(2, pos, self.Id));

                    if (distance <= 480)
                    {
                        if (target.Marks == 0 || SourcePvpBotSkillPolicy.Incoming(self, bullets, now))
                            result.Add(new(10, destination, target.Id));

                        if (!retreat && predicted >= .45 && distance > 192)
                        {
                            var point = HookPoint(context, seen, target, destination);
                            if (point.HasValue)
                                result.Add(new(1, point.Value, target.Id));
                        }
                    }
                    break;
                }
        }

        return result;
    }

    private static bool IsBusy(SourcePvpBotSkillContext context) =>
        context.Actor?.Kit switch
        {
            NoelSourceKit n => n.BotReady,
            DraculaSourceKit d => d.BotReady,
            CaoCaoSourceKit c => c.BotReady || c.BotDash || c.BotHostage,
            DaredevilSourceKit dd => dd.BotReady || dd.BotDash,
            _ => false
        };

    private static double ProjectedHp(SourcePvpBotSkillContext context)
    {
        if (context.Actor is not { } actor)
            return context.Self.HpRatio;

        double hp = double.Parse(actor.Hp.ToString(), CultureInfo.InvariantCulture);
        double maxHp = Math.Max(1d, double.Parse(actor.MaxHp.ToString(), CultureInfo.InvariantCulture));

        if (actor.Kit is DaredevilSourceKit { BotLedger: { } ledger })
        {
            hp += double.Parse((ledger.Healing - ledger.Damage).ToString(), CultureInfo.InvariantCulture);
        }

        return Math.Clamp(hp / maxHp, 0d, 1d);
    }

    private static MapPoint Direction(SourceActorState actor, MapPoint point, long now)
    {
        var pos = actor.PositionAt(now);
        return point != pos
            ? point
            : actor.Arena.Map.Clamp(new(pos.X + 72, pos.Y));
    }

    private static MapPoint? HookPoint(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        SourcePvpBotTargetObservation target,
        MapPoint destination)
    {
        var pos = context.Self.Position;
        var end = SourceMeleeRules.Aimed(pos, destination, 480, fixedLength: true);

        var first = seen
            .Select(s => (Hit: SourceGeometry.CircleContact(pos, end, s.Position, s.Position, 48), s.Id, s.Position))
            .Where(c => c.Hit.HasValue)
            .OrderBy(c => c.Hit!.Value)
            .ThenBy(c => c.Id)
            .FirstOrDefault();

        if (!first.Hit.HasValue || first.Id != target.Id)
            return null;

        var landing = context.Actor is { } actor
            ? actor.MoveDestination(pos, first.Position)
            : first.Position;

        if (SourcePvpBotSkillPolicy.Distance(pos, landing) < 72d ||
            !SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, landing))
        {
            return null;
        }

        return destination;
    }
}