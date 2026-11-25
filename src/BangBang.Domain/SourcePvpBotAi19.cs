namespace BangBang.Domain;

/// <summary>
/// bot_ai19.py: Kakashi (10000055).
/// Chọn mục tiêu sao chép E trong tầm quan sát, tái sử dụng chính sách E của donor và chỉ thi triển trên host.
/// </summary>
internal sealed class SourcePvpBotAi19 : ISourcePvpBotTankPolicy
{
    private static readonly HashSet<int> Healers =
        [10000029, 10000032, 10000037, 10000085, 10000052, 10000054, 10000061];

    public IReadOnlyCollection<int> TankIds { get; } = [10000055];

    public bool PrefersSlot10LastStand(int tankId) => true;

    public bool CanRecover(SourcePvpBotSkillContext context)
    {
        if (context.Actor?.Kit is not KakashiSourceKit k)
            return true;

        return !k.BotReady &&
               !k.BotDash &&
               !k.BotVanish &&
               !k.BotKamui.HasValue &&
               !k.BotBorrowedBusy;
    }

    public int BasicRange(SourcePvpBotSkillContext context)
    {
        var self = context.Self;
        long now = context.Actor?.Arena.Now ?? 0;

        if (context.Actor?.Kit is KakashiSourceKit k &&
            k.BotBorrowedBasic(now) is { } basicSession)
        {
            if (basicSession.TankId != 10000055 &&
                SourcePvpBotTankRegistry.Supports(basicSession.TankId))
            {
                var donor = context with { Self = self with { TankId = basicSession.TankId } };
                return SourcePvpBotTankRegistry.Require(basicSession.TankId).BasicRange(donor);
            }

            return 600;
        }

        return self.Buffs.Contains(330111) ? 420 : self.FireRange;
    }

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.Buffs.Contains(330111) ? 260 : 380;

    public int DesiredRange(SourcePvpBotSkillContext context)
    {
        var self = context.Self;
        long now = context.Actor?.Arena.Now ?? 0;

        if (context.Actor?.Kit is KakashiSourceKit { BotBorrowed: { } borrowed } &&
            borrowed.TankId != 10000055 &&
            SourcePvpBotTankRegistry.Supports(borrowed.TankId))
        {
            var donor = context with { Self = self with { TankId = borrowed.TankId } };
            int reach = SourcePvpBotTankRegistry.Require(borrowed.TankId).DesiredRange(donor);
            return Math.Min(420, reach);
        }

        bool hasBorrowedBasic = context.Actor?.Kit is KakashiSourceKit k &&
                                k.BotBorrowedBasic(now) is not null;
        return self.Buffs.Contains(330111) && !hasBorrowedBasic ? 260 : 380;
    }

    public bool HoldStealth(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        bool retreat) =>
        HoldStealthCore(context, retreat);

    public bool BasicAllowed(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target)
    {
        var self = context.Self;
        long now = context.Actor?.Arena.Now ?? 0;
        bool hasBorrowedBasic = context.Actor?.Kit is KakashiSourceKit k &&
                                k.BotBorrowedBasic(now) is not null;

        if (!hasBorrowedBasic && self.Buffs.Contains(330111))
        {
            var pos = self.Position;
            var aim = SourcePvpBotSkillPolicy.AimInRange(pos, target.Position, 300);
            var end = context.BlinkDestination(pos, aim);

            if (!SourcePvpBotSkillPolicy.MobilityGoalOk(context, end))
                return false;
        }

        return true;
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

        if (context.Actor?.Kit is KakashiSourceKit { BotKamui: { } kamui })
        {
            if (now >= kamui.Begin + 1000 &&
                (SourcePvpBotAi16.MustTravel(context) ||
                 (self.HpRatio > .85 && SourcePvpBotSkillPolicy.Near(kamui.Position, seen, 240) == 0)))
            {
                return [new(2, pos, self.Id)];
            }

            return [];
        }

        if (HoldStealthCore(context, recovering) ||
            context.Actor?.Kit is KakashiSourceKit { BotReady: true } or KakashiSourceKit { BotDash: true } or KakashiSourceKit { BotVanish: true })
        {
            return [];
        }

        var borrowedSupport = BorrowedSupport(context, seen, recovering, bullets);
        if (borrowedSupport.Count > 0)
            return borrowedSupport;

        if (self.Mp >= 75 &&
            self.HpRatio < .55 &&
            (SourcePvpBotSkillPolicy.Near(pos, seen, 240) > 0 ||
             SourcePvpBotSkillPolicy.Incoming(self, bullets, now)) &&
            KamuiSafe(context, now))
        {
            return [new(2, pos, self.Id)];
        }

        var copy = CopyChoice(context, seen, now);
        return copy.HasValue ? [copy.Value] : [];
    }

    public IReadOnlyList<SourcePvpBotSkillChoice> CcBreakChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets,
        MapPoint destination,
        bool retreat,
        bool blocked,
        long now) =>
        BorrowedChoices(context, target, seen, bullets, destination, retreat, blocked, now);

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

        if (context.Actor?.Kit is KakashiSourceKit { BotKamui: not null } ||
            HoldStealthCore(context, retreat))
        {
            return [];
        }

        var result = new List<SourcePvpBotSkillChoice>();
        result.AddRange(BorrowedChoices(context, target, seen, bullets, destination, retreat, blocked, now));

        double distance = SourcePvpBotSkillPolicy.Distance(pos, target.Position);

        if (self.Buffs.Contains(310211) && distance > 192)
            return result;

        var basic = BasicChoice(context, target, seen, destination, retreat, blocked, now);
        bool hasBorrowedBasic = context.Actor?.Kit is KakashiSourceKit k &&
                                k.BotBorrowedBasic(now) is not null;

        if (basic.HasValue && (hasBorrowedBasic || self.Buffs.Contains(330111)))
            result.Add(basic.Value);

        if (self.Mp >= 25 && (retreat || (self.HpRatio > .5 && distance > 250)))
        {
            var point = SourcePvpBotSkillPolicy.Mobility(
                context, target, seen, destination, retreat, 480);
            if (point.HasValue)
                result.Add(new(10, point.Value, target.Id));
        }

        if (self.Mp >= 75 &&
            SourcePvpBotSkillPolicy.Near(pos, seen, 192) >= 2 &&
            KamuiSafe(context, now))
        {
            result.Add(new(2, pos, self.Id));
        }

        return result;
    }

    private static bool HoldStealthCore(SourcePvpBotSkillContext context, bool retreat) =>
        (retreat || context.Self.HpRatio < .28) &&
        (context.Self.Buffs.Contains(330131) ||
         context.Self.Buffs.Contains(322201) ||
         context.Self.Buffs.Contains(305202) ||
         context.Self.Buffs.Contains(390201));

    private static SourcePvpBotSkillChoice? CopyChoice(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        long now)
    {
        if (context.Actor is not { Kit: KakashiSourceKit { BotBorrowed: null } } actor ||
            actor.Cooldowns.GetValueOrDefault(1) > now ||
            context.Self.Mp < 10)
        {
            return null;
        }

        var self = context.Self;
        var pos = self.Position;
        var candidates = new List<(int Id, int TankId, MapPoint Position)>();
        bool wounded = false;

        foreach (var ally in actor.Arena.Actors)
        {
            if (!ally.Alive || ally.Camp != self.Camp || ally.Info.Summon is not null)
                continue;

            if (SourcePvpBotSkillPolicy.Ratio(ally) < .65)
                wounded = true;

            if (ally.Id != self.Id && !ally.Untargetable)
                candidates.Add((ally.Id, ally.Info.TankId, ally.PositionAt(now)));
        }

        foreach (var enemy in seen)
        {
            if (enemy.TankId > 0)
                candidates.Add((enemy.Id, enemy.TankId, enemy.Position));
        }

        var eligible = candidates
            .Where(c =>
                c.TankId != 10000055 &&
                SourcePvpBotTankRegistry.Supports(c.TankId) &&
                SourcePvpBotSkillPolicy.Distance(pos, c.Position) <= 960)
            .ToArray();

        if (eligible.Length == 0)
            return null;

        var best = eligible
            .OrderByDescending(c =>
            {
                bool heal = Healers.Contains(c.TankId);
                return (heal && wounded ? 4d : 0d) +
                       (!heal && seen.Count > 0 ? 2d : 0d) -
                       SourcePvpBotSkillPolicy.Distance(pos, c.Position) / 960d;
            })
            .ThenBy(c => c.Id)
            .First();

        return new(1, best.Position, best.Id);
    }

    private static IReadOnlyList<SourcePvpBotSkillChoice> BorrowedSupport(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets)
    {
        if (context.Actor?.Kit is not KakashiSourceKit { BotBorrowed: { } borrowed } ||
            borrowed.TankId == 10000055 ||
            !SourcePvpBotTankRegistry.Supports(borrowed.TankId))
        {
            return [];
        }

        var donor = context with { Self = context.Self with { TankId = borrowed.TankId } };
        var options = SourcePvpBotTankRegistry.Require(borrowed.TankId)
            .SupportChoices(donor, seen, recovering, bullets);

        return options.Where(c => c.Slot == 1).ToArray();
    }

    private static IReadOnlyList<SourcePvpBotSkillChoice> BorrowedChoices(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets,
        MapPoint destination,
        bool retreat,
        bool blocked,
        long now)
    {
        if (context.Actor?.Kit is not KakashiSourceKit { BotBorrowed: { } borrowed } ||
            borrowed.TankId == 10000055 ||
            !SourcePvpBotTankRegistry.Supports(borrowed.TankId))
        {
            return [];
        }

        var donor = context with { Self = context.Self with { TankId = borrowed.TankId } };
        var choices = SourcePvpBotTankRegistry.Require(borrowed.TankId)
            .Choices(donor, target, seen, bullets, destination, retreat, blocked, now)
            .Where(c => c.Slot == 1)
            .ToList();

        if (borrowed.TankId == 10000041 &&
            SourcePvpBotSkillPolicy.Distance(context.Self.Position, target.Position) <= 600)
        {
            choices.Add(new(1, destination, target.Id));
        }

        return choices;
    }

    private SourcePvpBotSkillChoice? BasicChoice(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        MapPoint destination,
        bool retreat,
        bool blocked,
        long now)
    {
        var self = context.Self;
        var pos = self.Position;
        double distance = SourcePvpBotSkillPolicy.Distance(pos, target.Position);

        if (blocked || distance > BasicRange(context))
            return null;

        bool hasBorrowedBasic = context.Actor?.Kit is KakashiSourceKit k &&
                                k.BotBorrowedBasic(now) is not null;

        if (!hasBorrowedBasic && self.Buffs.Contains(330111))
        {
            var aim = SourcePvpBotSkillPolicy.AimInRange(pos, destination, 300);
            var end = context.BlinkDestination(pos, aim);

            if (!SourcePvpBotSkillPolicy.MobilityGoalOk(context, end) ||
                !SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, end))
            {
                return null;
            }

            if (retreat && SourcePvpBotSkillPolicy.Distance(end, target.Position) < distance)
                return null;
        }

        return new(0, destination, target.Id);
    }

    private static bool KamuiSafe(SourcePvpBotSkillContext context, long now)
    {
        if (SourcePvpBotAi16.MustTravel(context) ||
            context.Objective is "bomb_escort" or "bomb_intercept" or "escort")
        {
            return false;
        }

        if (context.Actor is not { } actor)
            return true;

        var self = context.Self;
        var pos = self.Position;
        var arena = actor.Arena;
        var flags = arena.Match is SourcePkController pk
            ? pk.FlagStates
            : Array.Empty<SourceFlagStatus>();

        foreach (var ally in arena.Actors)
        {
            if (ally.Id == self.Id ||
                !ally.Alive ||
                ally.Camp != self.Camp ||
                ally.Info.Summon is not null)
            {
                continue;
            }

            var p = ally.PositionAt(now);
            if (SourcePvpBotSkillPolicy.Distance(pos, p) > 192d)
                continue;

            if (flags.Any(f => SourcePvpBotSkillPolicy.Distance(p, f.Position) <= 60d))
                return false;

            if (arena.Actors.Any(obj =>
                obj.Alive &&
                (obj.Info.Objective?.Kind == SourceObjectiveKind.BombCart ||
                 obj.Kit is SourceCowKit) &&
                SourcePvpBotSkillPolicy.Distance(p, obj.PositionAt(now)) <= 240d))
            {
                return false;
            }
        }

        return true;
    }
}
