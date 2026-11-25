using System.Runtime.CompilerServices;

namespace BangBang.Domain;

/// <summary>
/// bot_ai18.py: Gia Cát Lượng (10000084).
/// </summary>
internal sealed class SourcePvpBotAi18 : ISourcePvpBotTankPolicy
{
    private sealed class WeatherMemory
    {
        public int Seen = -1;
        public long HoldUntil;
    }

    private readonly ConditionalWeakTable<SourceActorState, WeatherMemory> _memory = new();

    public IReadOnlyCollection<int> TankIds { get; } = [10000084];

    public int DesiredRange(SourcePvpBotSkillSelf self) => 340;

    public int DesiredRange(SourcePvpBotSkillContext context) =>
        Weather(context) switch
        {
            0 => 340,
            2 => 430,
            _ => 400
        };

    public bool HoldStealth(
        SourcePvpBotSkillContext context,
        SourcePvpBotTargetObservation target,
        bool retreat) =>
        HoldFog(context, retreat);

    public IReadOnlyList<SourcePvpBotSkillChoice> SupportChoices(
        SourcePvpBotSkillContext context,
        IReadOnlyList<SourcePvpBotTargetObservation> seen,
        bool recovering,
        IReadOnlyList<SourcePvpBotBulletObservation> bullets)
    {
        if (HoldFog(context, recovering))
            return [];

        var self = context.Self;
        var pos = self.Position;
        long now = context.Actor?.Arena.Now ?? 0;
        int weather = Weather(context);

        var threats = seen
            .Where(s => s.IsTank && SourcePvpBotSkillPolicy.Distance(pos, s.Position) <= 600)
            .ToArray();
        bool danger = SourcePvpBotSkillPolicy.Incoming(self, bullets, now);

        bool wounded = context.Actor is { } actor &&
            actor.Arena.Actors.Any(a =>
                a.Alive &&
                a.Camp == self.Camp &&
                a.Info.Summon is null &&
                !a.Kit.EffectsBlocked &&
                SourcePvpBotSkillPolicy.Ratio(a) < .35 &&
                SourcePvpBotSkillPolicy.Distance(pos, a.PositionAt(now)) <= 240 &&
                SourcePvpBotSkillPolicy.Near(a.PositionAt(now), threats, 480) > 0);

        bool defensive = (recovering || self.HpRatio < .45 || wounded) && (threats.Length > 0 || danger);
        var close = seen
            .Where(s => !s.Barrier && SourcePvpBotSkillPolicy.Distance(pos, s.Position) <= 600)
            .ToArray();
        bool grouped = close.Any(s => SourcePvpBotSkillPolicy.Near(s.Position, close, 196) >= 2);
        int wanted = (defensive || danger) ? 2 : (close.Length == 0 || grouped ? 0 : 1);

        long holdUntil = 0;
        if (context.Actor is { } stateActor)
        {
            var mem = _memory.GetOrCreateValue(stateActor);
            if (mem.Seen != weather)
            {
                mem.Seen = weather;
                if (weather == wanted)
                    mem.HoldUntil = now + 2200;
            }

            holdUntil = mem.HoldUntil;
        }

        bool SlotReady(int slot) =>
            context.Actor is not { } a ||
            (a.Cooldowns.GetValueOrDefault(slot) <= now && !a.Sealed(slot, now));

        if (weather == 2)
        {
            if (self.Mp >= 20 &&
                SlotReady(1) &&
                (danger || SourcePvpBotSkillPolicy.Near(pos, threats, 480) > 0) &&
                !self.Buffs.Contains(358921))
            {
                return [new(1, pos, self.Id)];
            }

            if (defensive &&
                self.Mp >= 50 &&
                SlotReady(2) &&
                !FogPending(context) &&
                !self.Buffs.Contains(358902) &&
                FogSafe(context, now))
            {
                return [new(2, pos, self.Id)];
            }
        }

        if (weather == wanted)
            return [];

        if (!defensive && !danger && now < holdUntil)
            return [];

        if (weather == 0 && wanted == 1 && self.Mp >= 20 && SlotReady(1) && threats.Length > 0)
            return [];

        if (close.Length > 0 && self.Mp < 20 && !defensive && !danger)
            return [];

        return [new(10, pos, self.Id)];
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
        if (HoldFog(context, retreat))
            return [];

        int weather = Weather(context);
        if (weather == 2)
            return [];

        var self = context.Self;
        var pos = self.Position;
        double distance = SourcePvpBotSkillPolicy.Distance(pos, target.Position);
        double reach = weather == 0 ? 480 : 600;
        int cluster = SourcePvpBotSkillPolicy.Near(target.Position, seen, weather == 0 ? 196 : 96);
        double speed = Math.Sqrt(
            target.Velocity.X * target.Velocity.X +
            target.Velocity.Y * target.Velocity.Y);
        bool slow = speed < 90d;
        bool caught = (target.Marks & 3) != 0;
        var result = new List<SourcePvpBotSkillChoice>();

        if (distance <= reach && self.Mp >= (retreat ? 70 : 50))
        {
            bool worthwhile =
                cluster >= 2 ||
                caught ||
                (slow && (target.HpRatio < .6 || target.Objective));
            if (worthwhile)
                result.Add(new(2, SourcePvpBotSkillPolicy.AimInRange(pos, destination, reach), target.Id));
        }

        if (distance <= 600 && self.Mp >= 20 && (weather == 1 || (target.Marks & 1) == 0))
            result.Add(new(1, SourcePvpBotSkillPolicy.AimInRange(pos, destination, 600), target.Id));

        return result;
    }

    private static int Weather(SourcePvpBotSkillContext context) =>
        context.Actor?.Kit is ZhugeSourceKit zhuge ? zhuge.BotWeather : 0;

    private static bool FogPending(SourcePvpBotSkillContext context) =>
        context.Actor?.Kit is ZhugeSourceKit { BotFogPending: true };

    private static bool HoldFog(SourcePvpBotSkillContext context, bool retreat) =>
        (retreat || context.Self.HpRatio < .4) &&
        (context.Self.Buffs.Contains(358902) || FogPending(context));

    private static bool FogSafe(SourcePvpBotSkillContext context, long now)
    {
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
            if (!ally.Alive ||
                ally.Camp != self.Camp ||
                ally.Info.Summon is not null ||
                ally.Untargetable)
            {
                continue;
            }

            var p = ally.PositionAt(now);
            if (SourcePvpBotSkillPolicy.Distance(pos, p) > 300d)
                continue;

            if (ally.Id == self.Id &&
                context.Objective is "flag_hold" or "bomb_escort" or "bomb_intercept" or "escort" &&
                SourcePvpBotSkillPolicy.Distance(p, context.Goal ?? p) <= 240d)
            {
                return false;
            }

            if (flags.Any(f => SourcePvpBotSkillPolicy.Distance(p, f.Position) <= 132d))
                return false;

            foreach (var obj in arena.Actors)
            {
                if (!obj.Alive)
                    continue;

                if (obj.Info.Objective?.Kind == SourceObjectiveKind.BombCart &&
                    SourcePvpBotSkillPolicy.Distance(p, obj.PositionAt(now)) <= 272d)
                {
                    return false;
                }

                if (obj.Kit is SourceCowKit &&
                    obj.Camp != self.Camp &&
                    SourcePvpBotSkillPolicy.Distance(p, obj.PositionAt(now)) <= 312d)
                {
                    return false;
                }
            }
        }

        return true;
    }
}