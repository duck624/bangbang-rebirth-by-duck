namespace BangBang.Domain;

/// <summary>
/// bot_ai11.py (4 tank còn lại ngoài Ichigo 10000064):
/// Sơn Tinh (10000051), Songoku (10000042), Optimus (10000062), Nezha (10000082).
/// </summary>
internal sealed class SourcePvpBotAi11 : ISourcePvpBotTankPolicy
{
    public IReadOnlyCollection<int> TankIds { get; } =
        [10000051, 10000042, 10000062, 10000082];

    public bool PrefersSlot10LastStand(int tankId) =>
        tankId is 10000051 or 10000062 or 10000082;

    public bool CanRecover(SourcePvpBotSkillContext context) =>
        context.Actor?.Kit is not (
            SonTinhSourceKit { BotHasForm: true } or
            NezhaSourceKit { BotVanished: true });

    public int BasicRange(SourcePvpBotSkillContext context) =>
        context.Self.TankId == 10000062 &&
        context.Actor?.Kit is OptimusSourceKit { BotForm: true }
            ? 216
            : context.Self.FireRange;

    public int DesiredRange(SourcePvpBotSkillSelf self) =>
        self.TankId switch
        {
            10000062 => 330,
            10000051 => Math.Min(340, self.FireRange - 36),
            10000042 => Math.Min(280, self.FireRange - 36),
            _ => Math.Min(330, self.FireRange - 36)
        };

    public int DesiredRange(SourcePvpBotSkillContext context)
    {
        if (context.Self.TankId == 10000062)
        {
            return context.Actor?.Kit is OptimusSourceKit { BotForm: true }
                ? 150
                : 330;
        }

        int target = context.Self.TankId switch
        {
            10000051 => 340,
            10000042 => 280,
            _ => 330
        };

        return Math.Min(target, BasicRange(context) - 36);
    }

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets)
    {
        var self = context.Self;
        if (self.TankId != 10000042)
            return [];

        var pos = self.Position;
        long now = context.Actor?.Arena.Now ?? 0;

        if ((recovering || self.HpRatio < .3) &&
            SourcePvpBotSkillPolicy.Near(pos, seen, 600) > 0)
        {
            var escape = SourcePvpBotSkillPolicy.AllyEscape(context, seen);
            if (escape.HasValue)
                return [escape.Value];
        }

        if (context.Actor?.Kit is not SongokuSourceKit sg || !sg.BotHasForm(now))
        {
            var close = seen
                .Where(row => row.IsTank && SourcePvpBotSkillPolicy.Distance(pos, row.Position) <= 432)
                .ToArray();

            if (close.Length >= 2 ||
                (close.Length > 0 &&
                 (self.HpRatio < .55 || SourcePvpBotSkillPolicy.Near(pos, close, 170) > 0)))
            {
                return [new(2, pos, self.Id)];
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
        var self = context.Self;
        var pos = self.Position;
        long now = context.Actor?.Arena.Now ?? 0;

        return self.TankId switch
        {
            10000051 when context.Actor?.Kit is not SonTinhSourceKit ||
                          context.Actor.Kit is SonTinhSourceKit { BotRageUntil: 0 } =>
                [new(1, destination, target.Id)],

            10000042 when context.Actor?.Kit is not SongokuSourceKit sg ||
                          !sg.BotHasForm(now) =>
                [new(2, pos, self.Id)],

            10000062 when context.Actor?.Kit is not OptimusSourceKit { BotForm: true } &&
                          self.Mp >= 100 &&
                          SourcePvpBotSkillPolicy.Distance(pos, target.Position) <= 216 =>
                [new(2, pos, self.Id)],

            _ => []
        };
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
            case 10000051:
                {
                    var st = context.Actor?.Kit as SonTinhSourceKit;
                    if (st is { BotReady: true })
                        return result;

                    if (st is { BotHasForm: true, BotFormActive: false })
                        return result;

                    if (st is not { BotHasForm: true } &&
                        (self.HpRatio < .6 ||
                         SourcePvpBotSkillPolicy.Near(target.Position, seen, 168) >= 2 ||
                         distance < 220))
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 480, blink: true);
                        if (point.HasValue)
                            result.Add(new(2, point.Value, target.Id));
                    }

                    if (st is not { BotRageUntil: > 0 } &&
                        distance <= BasicRange(context) &&
                        !blocked)
                    {
                        result.Add(new(1, destination, target.Id));
                    }

                    if (distance <= 540)
                        result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 480), target.Id));
                    break;
                }

            case 10000042:
                {
                    var sg = context.Actor?.Kit as SongokuSourceKit;
                    if (!retreat &&
                        sg is not { BotTeleport: true } &&
                        distance > 144 && distance <= 432)
                    {
                        var end = context.BlinkDestination(pos, target.Position);
                        if (SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, end))
                            result.Add(new(1, destination, target.Id));
                    }

                    if ((sg is null || !sg.BotHasForm(now)) && distance <= 432)
                        result.Add(new(2, pos, self.Id));
                    break;
                }

            case 10000062:
                {
                    var opt = context.Actor?.Kit as OptimusSourceKit;
                    if (opt is { BotDash: true })
                        return result;

                    if (self.Mp >= 100 && opt is not { BotForm: true } && distance <= 216)
                        result.Add(new(2, pos, self.Id));

                    if (distance <= 480)
                    {
                        if (opt is not { BotHasSwords: true })
                            result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 480), target.Id));

                        var end = SwordEndpoint(context, destination, now);
                        if (!end.HasValue ||
                            (SourcePvpBotSkillPolicy.SafeEndpoint(context, seen, end.Value) &&
                             (!retreat || SourcePvpBotSkillPolicy.Distance(end.Value, target.Position) > distance)))
                        {
                            result.Add(new(1, destination, target.Id));
                        }
                    }

                    if (distance <= 540)
                        result.Add(new(10, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 480), target.Id));
                    break;
                }

            case 10000082:
                {
                    var nz = context.Actor?.Kit as NezhaSourceKit;
                    if (nz is { BotReady: true } or { BotVanished: true } ||
                        (context.Actor?.Motion is { Kind: 3 } motion && motion.End > now))
                    {
                        return result;
                    }

                    if (nz is not { BotForm: true } &&
                        (self.HpRatio < .65 ||
                         distance < 380 ||
                         SourcePvpBotSkillPolicy.Near(target.Position, seen, 216) >= 2))
                    {
                        var point = SourcePvpBotSkillPolicy.Mobility(
                            context, target, seen, destination, retreat, 720, blink: true);
                        if (point.HasValue)
                            result.Add(new(2, point.Value, target.Id));
                    }

                    if (nz is { BotHasFollow: true })
                    {
                        if (retreat || distance > 260)
                        {
                            var point = SourcePvpBotSkillPolicy.Mobility(
                                context, target, seen, destination, retreat, 240, fixedLength: true);
                            if (point.HasValue)
                                result.Add(new(1, point.Value, target.Id));
                        }
                    }
                    else if (distance <= 480)
                    {
                        result.Add(new(1, destination, target.Id));
                    }

                    if (distance <= 480)
                        result.Add(new(10, destination, target.Id));
                    break;
                }
        }

        return result;
    }

    private static MapPoint? SwordEndpoint(
        SourcePvpBotSkillContext context,
        MapPoint destination,
        long now)
    {
        if (context.Actor is not { Kit: OptimusSourceKit opt } actor)
            return null;

        var pos = context.Self.Position;
        var swords = opt.BotSwords
            .Where(s =>
                s.End > now &&
                s.Generation == actor.Generation &&
                SourceMeleeRules.InStrip(s.Position, pos, destination, 480, 72))
            .ToArray();

        if (swords.Length == 0)
            return null;

        var chosen = swords.MinBy(s => SourcePvpBotSkillPolicy.Distance(pos, s.Position));
        return actor.MoveDestination(pos, chosen.Position);
    }
}