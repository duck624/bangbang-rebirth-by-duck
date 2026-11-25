using System.Globalization;

namespace BangBang.Domain;

/// <summary>
/// Nối chính sách bot với trạng thái và executor kit hiện có.
/// Không gọi Advance, không truy cập DB và không tự tính sát thương.
/// Mỗi bot dùng một bridge cho mỗi trận.
/// </summary>
public sealed class SourcePvpBotKitBridge
{
    private readonly SourceBattleArena _arena;
    private readonly int _botId;
    private readonly SourceActorState _boundActor;
    private readonly int _fireRange;

    public SourcePvpBotKitBridge(SourceBattleArena arena, int botId)
    {
        SourcePvpBotMapScope.Require(arena.Map);

        _arena = arena;
        _botId = botId;
        _boundActor = arena.Actor(botId)
            ?? throw new ArgumentException("Không tìm thấy bot.");

        if (!Supported(_boundActor))
        {
            throw new NotSupportedException(
                "Cầu nối chỉ hỗ trợ bot Zoro/Ichigo cấp 6 với kit gốc.");
        }

        // SourceActorState không giữ nFireRange trong bộ stat chiến đấu.
        // Đọc một lần từ template đã chốt, không đọc DB mỗi tick.
        var info = _boundActor.Info;
        var stats = arena.Data.TankStats(
            info.TankId, info.TankLevel, info.Strengthen);

        _fireRange = int.Parse(
            stats["nFireRange"], CultureInfo.InvariantCulture);
    }

    public SourcePvpBotSkillContext Capture(
        ActorLife life,
        string? objective = null,
        MapPoint? goal = null)
    {
        var actor = Current(life)
            ?? throw new InvalidOperationException(
                "Bot không còn thuộc đời hoặc nhân vật đang điều khiển.");

        long now = _arena.Now;

        var (ready, vanish, scatter) = actor.Kit switch
        {
            ZoroSourceKit zoro =>
                (zoro.BotReady, false, zoro.BotScatterCount),

            IchigoSourceKit ichigo =>
                (ichigo.BotReady, ichigo.BotVanish, 0),

            _ => (false, false, 0)
        };

        int slot2Skill = actor.Kit.Slots.ContainsKey(2)
            ? actor.Kit.Status(2, now).Skill
            : 0;

        var self = new SourcePvpBotSkillSelf(
            actor.Id,
            actor.Camp,
            actor.Info.TankId,
            actor.PositionAt(now),
            Number(actor.Hp / actor.MaxHp),
            actor.Mp,
            _fireRange,
            actor.Buffs.Active(now)
                .Select(buff => buff.Template).ToHashSet(),
            actor.Blocked("attack", now),
            ready,
            vanish,
            scatter,
            slot2Skill);

        var allies = _arena.Actors
            .Where(ally =>
                ally.Camp == actor.Camp &&
                ally.Info.Summon is null)
            .Select(ally => new SourcePvpBotSkillAlly(
                ally.Id,
                ally.Camp,
                ally.PositionAt(now),
                ally.Alive,
                true,
                ally.Untargetable))
            .ToArray();

        MapPoint Blink(MapPoint start, MapPoint requested)
        {
            // Context này dùng ngay trong lượt quyết định hiện tại.
            // Không giữ delegate rồi dùng ở tick hoặc nhân vật khác.
            if (_arena.Now != now ||
                !ReferenceEquals(Current(life), actor))
            {
                throw new InvalidOperationException(
                    "Context điểm đáp của bot đã hết hiệu lực.");
            }

            return actor.BlinkDestination(start, requested);
        }

        return new(
            self,
            _arena.Map.Bounds,
            allies,
            Blink,
            objective,
            goal,
            actor);
    }

    public SourcePvpBotLastStandReadiness CaptureLastStandReadiness(
    ActorLife life)
    {
        var actor = Current(life)
            ?? throw new InvalidOperationException(
                "Không thể đọc cooldown của bot ngoài đời actor hiện tại.");

        long now = _arena.Now;

        bool Ready(int slot) =>
            actor.Cooldowns.TryGetValue(slot, out long deadline) &&
            deadline <= now &&
            !actor.Sealed(slot, now);

        return new(
            Slot2Ready: Ready(2),
            Slot10Ready: Ready(10));
    }

    public bool TrySteerZoro(ActorLife life, MapPoint destination)
    {
        var actor = Current(life);

        if (actor?.Kit is not ZoroSourceKit zoro ||
            !_arena.InputAllowed ||
            !_arena.Map.Inside(destination))
        {
            return false;
        }

        zoro.SetBotAim(life, destination);
        return true;
    }

    public bool TrySteerAim(ActorLife life, MapPoint destination)
    {
        var actor = Current(life);

        if (actor is null ||
            !_arena.InputAllowed ||
            !_arena.Map.Inside(destination))
        {
            return false;
        }

        if (actor.Kit is ZoroSourceKit zoro)
        {
            zoro.SetBotAim(life, destination);
            return true;
        }

        if (actor.Kit is IronManSourceKit ironMan && ironMan.BotChanneling)
        {
            ironMan.CacheAim(destination, _arena.Now);
            return true;
        }
        if (actor.Kit is KiritoSourceKit { BotVanishSpace: true } kirito)
        {
            kirito.CacheAim(destination, _arena.Now);
            return true;
        }
        if (actor.Kit is ChuDuSourceKit { BotChanneling: true } chuDu)
        {
            chuDu.CacheAim(destination, _arena.Now);
            return true;
        }

        if (actor.Kit is MedusaSourceKit { BotChanneling: true } medusa)
        {
            medusa.CacheAim(destination, _arena.Now);
            return true;
        }

        if (actor.Kit is PantherSourceKit { BotComboR: true } panther)
        {
            panther.CacheAim(destination, _arena.Now);
            return true;
        }

        if (actor.Kit is TsubasaSourceKit tsubasa)
        {
            bool steered = false;

            if (tsubasa.BotHasReflection)
            {
                tsubasa.AutoAim(destination, _arena.Now);
                steered = true;
            }

            if (tsubasa.BotDashUnbounced)
            {
                tsubasa.CacheAim(destination, _arena.Now);
                steered = true;
            }

            return steered;
        }

        return false;
    }

    public bool TryCast(
        ActorLife life,
        SourcePvpBotSkillChoice choice)
    {
        var actor = Current(life);
        long now = _arena.Now;

        if (actor is null ||
            !_arena.InputAllowed ||
            !actor.Kit.Slots.ContainsKey(choice.Slot) ||
            !double.IsFinite(choice.Destination.X) ||
            !double.IsFinite(choice.Destination.Y) ||
            (!_arena.Map.Inside(choice.Destination) &&
             !actor.Kit.AcceptsOutsideAim(choice.Slot, now)))
        {
            return false;
        }

        bool ichigoSpace =
            actor.Kit is IchigoSourceKit && choice.Slot == 2;

        bool repeat =
            (ichigoSpace && actor.HasBuff(339303, now)) ||
            (actor.Kit is QuanVuSourceKit quanVu &&
            choice.Slot == 1 && quanVu.BotSecondUntil > now) ||
            (actor.Kit is BaymaxSourceKit baymax &&
            choice.Slot == 10 && baymax.BotLinkTarget.HasValue) ||
            (actor.Kit is EdwinaSourceKit { BotChanneling: true } &&
            choice.Slot == 1) ||
            (actor.Kit is LuBuSourceKit &&
            choice.Slot == 1 && actor.HasBuff(349204, now)) ||
            (actor.Kit is MulanSourceKit mulan &&
            ((choice.Slot == 2 && mulan.BotReady.HasValue) ||
            (choice.Slot == 10 && mulan.BotRWindowEnd > now))) ||
            (actor.Kit is ElsaSourceKit elsa &&
             choice.Slot == 2 && elsa.BotChannel.HasValue) ||
            (actor.Kit is ThuyTinhSourceKit { BotHasWall: true } &&
             choice.Slot == 1 && actor.HasBuff(353501, now)) ||
            (actor.Kit is ChuDuSourceKit { BotChanneling: true } &&
             choice.Slot == 10) ||
            (actor.Kit is AquamanSourceKit { BotReadyBegin: not null } &&
             choice.Slot == 2) ||
            (actor.Kit is AssassinSourceKit &&
             choice.Slot == 2 && actor.HasBuff(322302, now)) ||
            (actor.Kit is PhoenixSourceKit phoenix &&
             choice.Slot == 1 && phoenix.BotSecondUntil > now) ||
            (actor.Kit is DeadpoolSourceKit { BotHasMark: true } &&
             choice.Slot == 1 && actor.HasBuff(344212, now)) ||
            (actor.Kit is NezhaSourceKit { BotHasFollow: true } &&
             choice.Slot == 1) ||
            (actor.Kit is SasukeSourceKit &&
             ((choice.Slot == 2 && actor.HasBuff(368304, now)) ||
              (choice.Slot == 10 && actor.HasBuff(368404, now)))) ||
            (actor.Kit is SaitamaSourceKit { BotCharge: not null } &&
             choice.Slot == 2) ||
            (actor.Kit is PeaSourceKit { BotGatling: true } &&
             choice.Slot == 2) ||
            (actor.Kit is PegasusSourceKit { BotVanishBegin: not null } &&
             choice.Slot == 1) ||
            (actor.Kit is ErlangSourceKit erlang &&
             ((choice.Slot == 1 && erlang.BotDog.HasValue && actor.HasBuff(361201, now)) ||
              (choice.Slot == 2 && erlang.BotPhase > 1 && now < erlang.BotPhaseEnd))) ||
            (actor.Kit is TimeHunterSourceKit { BotWorm: { Used: false } } &&
             choice.Slot == 10 && actor.HasBuff(325502, now)) ||
            (actor.Kit is StoneGodSourceKit stone &&
             ((choice.Slot == 1 && stone.BotBurrow.HasValue) ||
              (choice.Slot == 10 && stone.BotStormCount == 5))) ||
            (actor.Kit is StrangeSourceKit { BotShadow: not null } &&
             choice.Slot == 1) ||
            (actor.Kit is DraculaSourceKit { BotBatBegin: not null } &&
             choice.Slot == 1) ||
            (actor.Kit is KakashiSourceKit kakashi &&
             ((choice.Slot == 1 && kakashi.BotBorrowed is not null) ||
              (choice.Slot == 2 && kakashi.BotKamui.HasValue))) ||
            (actor.Kit is LacLongQuanSourceKit lac &&
             ((choice.Slot == 1 && now < lac.BotSecondUntil) ||
              (choice.Slot == 2 && lac.BotForm is { Used: false })));

        bool cleanse =
            (ichigoSpace && actor.Kit.Status(2, now).Skill == 339301) ||
            (actor.Kit is ThachSanhSourceKit && choice.Slot == 10) ||
            (actor.Kit is BaymaxSourceKit bm &&
             choice.Slot == 10 && bm.BotLinkTarget.HasValue) ||
            (actor.Kit is EdwinaSourceKit && choice.Slot == 10) ||
            (actor.Kit is SwordGodSourceKit && choice.Slot == 10) ||
            (actor.Kit is MikasaSourceKit && choice.Slot == 10) ||
            (actor.Kit is KanekiSourceKit && choice.Slot == 2);

        // Giữ ngoại lệ recast/Bankai ban đầu của nguồn.
        // Cleanse không cho phép bỏ qua cooldown.
        if (!repeat && !cleanse && actor.Sealed(choice.Slot, now))
            return false;

        if (!repeat && actor.Cooldowns[choice.Slot] > now)
            return false;

        int before = _arena.FactCount;

        // Helper có sẵn thiết lập và khôi phục damage context.
        // Gọi kit trực tiếp tại Now, không gọi Cast()->Advance() lồng nhau.
        _arena.PerformNpcCast(actor, () =>
            actor.Kit.Cast(
                choice.Slot,
                actor.PositionAt(now),
                choice.Destination,
                choice.TargetId,
                now));

        if (_arena.FactCount == before)
            return false;

        actor.SpawnSafeUntil = 0;

        foreach (int template in new[] { 358902, 30105 })
        {
            if (actor.HasBuff(template, now))
                actor.RemoveBuff(template, now);
        }

        return true;
    }

    public SourcePvpBotSkillChoice? TryFirst(
        ActorLife life,
        IEnumerable<SourcePvpBotSkillChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);

        foreach (var choice in choices)
        {
            if (TryCast(life, choice))
                return choice;
        }

        return null;
    }

    public bool TryWalk(
    ActorLife life,
    SourcePvpBotWalkDecision decision)
    {
        var actor = Current(life);
        long now = _arena.Now;

        if (actor is null ||
            !_arena.InputAllowed ||
            decision.Kind == SourcePvpBotWalkKind.None)
        {
            return false;
        }

        var position = actor.PositionAt(now);

        // Chỉ áp dụng lệnh lập từ đúng vị trí hiện tại.
        // Không tin một tọa độ start cũ hoặc tọa độ do bên ngoài tự đặt.
        if (decision.Start != position ||
            actor.Blocked("move", now) ||
            actor.Kit.WalkingLocked ||
            actor.Speed(now) <= 0)
        {
            return false;
        }

        if (decision.Kind == SourcePvpBotWalkKind.Stop)
        {
            if (decision.Direction != 8 ||
                decision.Destination != position ||
                actor.Motion is not { Kind: 0 })
            {
                return false;
            }

            actor.StopAt(position, now);
            return true;
        }

        if (decision.Kind != SourcePvpBotWalkKind.Move ||
            decision.Direction < 0 ||
            decision.Direction >= SourceNpcNavigation.Directions.Length ||
            actor.Motion is { } motion && motion.End > now)
        {
            return false;
        }

        var direction = SourceNpcNavigation.Directions[decision.Direction];

        var destination = new MapPoint(
            position.X + direction.X * 24,
            position.Y + direction.Y * 24);

        if (decision.Destination != destination ||
            _arena.Map.WalkEnd(
                position,
                destination,
                _arena.WaterRectangles(now)) != destination)
        {
            return false;
        }

        int speed = actor.Speed(now);

        // Theo bot_ai.walk: tạo motion từ vị trí hiện tại.
        // Không nhảy ngay Position tới điểm cuối.
        actor.Position = position;
        actor.Motion = SourceMotion.Create(
            position, destination, speed, now);

        _arena.Emit(new PositionFact(
            actor.Id, position, speed, 0, decision.Direction));

        actor.Kit.Moved(now);
        return true;
    }

    private SourceActorState? Current(ActorLife life)
    {
        var actor = _arena.Actor(_botId);

        return actor is not null &&
               ReferenceEquals(actor, _boundActor) &&
               Supported(actor) &&
               actor.Life == life &&
               actor.Alive &&
               actor.InRoom
            ? actor
            : null;
    }

    private static bool Supported(SourceActorState actor) =>
        !actor.Info.Human &&
        actor.Info.Summon is null &&
        actor.Info.TankLevel == 6 &&
        actor.Info.Strengthen == 0 &&
        actor.BorrowExecution is null &&
        SourcePvpBotTankRegistry.Supports(actor.Info.TankId) &&
        SourceKitRegistry.Ready(actor.Info.TankId);

    private static double Number(SourceDecimal value) =>
        double.Parse(value.ToString(), CultureInfo.InvariantCulture);
}