using System.Globalization;

namespace BangBang.Domain;

// Chỉ lưu giá trị đã quan sát, không giữ SourceActorState.
public sealed record SourcePvpBotTargetObservation(
    int Id,
    int Generation,
    MapPoint Position,
    MapPoint Velocity,
    double HpRatio,
    double HpRaw,
    long ObservedAt,
    bool Robot,
    bool Objective,
    bool IsTank,
    bool ZoroMark,
    bool IchigoMark,
    bool Airborne,
    bool Barrier = false,
    MapRectangle? Rectangle = null,
    bool Structure = false,
    bool BombCart = false,
    int Marks = 0,
    bool Controlled = false,
    bool Silenced = false,
    int TankId = 0);

public sealed record SourcePvpBotBulletObservation(
    uint Id,
    MapPoint Position,
    MapPoint Velocity,
    long ObservedAt);

public sealed record SourcePvpBotWindObservation(
    MapPoint Position,
    MapPoint Velocity,
    long ObservedAt);

public sealed record SourcePvpBotVentObservation(
    MapPoint Position,
    long ObservedAt,
    long EndAt);

/// <summary>
/// Một bản chụp bất biến cho nhịp phản ứng.
/// Collection được sao chép và bọc chỉ đọc.
/// </summary>
public sealed class SourcePvpBotPerceptionFrame
{
    public static SourcePvpBotPerceptionFrame Empty { get; } =
        new(default, 0,
            Array.Empty<SourcePvpBotTargetObservation>(),
            Array.Empty<SourcePvpBotBulletObservation>(),
            Array.Empty<SourcePvpBotWindObservation>(),
            Array.Empty<SourcePvpBotVentObservation>());

    public ActorLife Observer { get; }
    public long CapturedAt { get; }

    public IReadOnlyList<SourcePvpBotTargetObservation> Targets { get; }
    public IReadOnlyList<SourcePvpBotBulletObservation> Bullets { get; }
    public IReadOnlyList<SourcePvpBotWindObservation> Winds { get; }
    public IReadOnlyList<SourcePvpBotVentObservation> Vents { get; }

    internal SourcePvpBotPerceptionFrame(
        ActorLife observer,
        long capturedAt,
        IEnumerable<SourcePvpBotTargetObservation> targets,
        IEnumerable<SourcePvpBotBulletObservation> bullets,
        IEnumerable<SourcePvpBotWindObservation>? winds = null,
        IEnumerable<SourcePvpBotVentObservation>? vents = null)
    {
        Observer = observer;
        CapturedAt = capturedAt;
        Targets = Array.AsReadOnly(targets.ToArray());
        Bullets = Array.AsReadOnly(bullets.ToArray());
        Winds = Array.AsReadOnly(
            (winds ?? Array.Empty<SourcePvpBotWindObservation>()).ToArray());
        Vents = Array.AsReadOnly(
            (vents ?? Array.Empty<SourcePvpBotVentObservation>()).ToArray());
    }
}

/// <summary>
/// bot_ai.observe / observe_bullets trong phạm vi Robo,
/// với các tank người chơi Zoro và Ichigo.
///
/// Không gọi Advance, không dùng RNG và không sửa trạng thái chiến đấu.
/// Mỗi bot có một instance, được tạo mới cho mỗi trận.
/// </summary>
public sealed class SourcePvpBotPerception
{
    private readonly SourceBattleArena _arena;
    private readonly int _botId;

    private SourceActorState? _observer;
    private int _generation = -1;

    private Dictionary<int, SourcePvpBotTargetObservation> _previous = [];

    public SourcePvpBotPerception(SourceBattleArena arena, int botId)
    {
        SourcePvpBotMapScope.Require(arena.Map);

        _arena = arena;
        _botId = botId;
        GetObserver();
    }

    public void Reset()
    {
        _previous.Clear();
        _observer = null;
        _generation = -1;
    }

    public SourcePvpBotPerceptionFrame Capture()
    {
        var observer = GetObserver();
        long now = _arena.Now;

        // ResetRound có thể dựng actor mới nhưng dùng lại ObjectId.
        // Hồi sinh có thể giữ actor nhưng tăng Generation.
        if (!ReferenceEquals(_observer, observer) ||
            _generation != observer.Generation)
        {
            _previous.Clear();
            _observer = observer;
            _generation = observer.Generation;
        }

        if (!observer.Alive)
        {
            _previous.Clear();

            return new(
                observer.Life,
                now,
                Array.Empty<SourcePvpBotTargetObservation>(),
                Array.Empty<SourcePvpBotBulletObservation>());
        }

        // Chỉ tank đồng minh còn sống được chia sẻ tầm nhìn mục tiêu.
        // NPC/summon không tự trở thành trạm nhìn cho bot người chơi.
        var scouts = _arena.Actors
            .Where(actor =>
                actor.Alive &&
                actor.Camp == observer.Camp &&
                actor.Info.Summon is null)
            .ToArray();

        var targets = new List<SourcePvpBotTargetObservation>();

        foreach (var target in _arena.Actors)
        {
            if (!target.Alive ||
                target.Camp == observer.Camp ||
                target.Untargetable)
            {
                continue;
            }

            var types = _arena.Controls.Types(target.ControlState(), now);

            // Theo nguồn: tàng hình loại 26 chỉ được nhìn khi có loại 32.
            if (types.Contains(26) && !types.Contains(32))
                continue;

            var npc = target.Info.MapNpc;
            bool barrier = npc is not null &&
                           SourceMapObjectKit.Ordinary(npc);
            bool structure = npc is not null &&
                             (npc.Base || npc.Type == 4);

            // Chỉ đưa scenery phá được (Ordinary) và trụ/nhà chính đang mở khóa vào quan sát.
            if (npc is not null && !barrier && !structure)
                continue;

            if (structure &&
                _arena.Match is SourcePkController { Objects: { } objects } &&
                objects.IsLocked(npc!))
            {
                continue;
            }

            var position = target.PositionAt(now);

            IReadOnlySet<MapRectangle>? exclude = barrier || structure
                ? new HashSet<MapRectangle> { npc!.Rectangle }
                : null;

            int sight = _arena.Map.Id == 40 ? 600 : 960;

            bool visible = scouts.Any(scout =>
            {
                var start = scout.PositionAt(now);

                return Distance(start, position) <= sight &&
                    _arena.Map.WallContact(
                        start, position, exclude: exclude) is null &&
                    SourceMayaController.Visible(
                        _arena, scout, target, now);
            });

            if (!visible)
                continue;

            var velocity = new MapPoint(0, 0);

            if (_previous.TryGetValue(target.Id, out var old) &&
                old.Generation == target.Generation)
            {
                double seconds =
                    Math.Max(1, now - old.ObservedAt) / 1000d;

                velocity = new(
                    Math.Clamp(
                        (position.X - old.Position.X) / seconds, -400, 400),
                    Math.Clamp(
                        (position.Y - old.Position.Y) / seconds, -400, 400));
            }

            bool zoro = observer.Info.TankId == 10000077;
            bool ichigo = observer.Info.TankId == 10000064;

            bool robot = target.Info.Robot is
            {
                Base: false,
                Role: SourceRobotRole.Robo or SourceRobotRole.Chief
            };

            bool objective =
                target.Info.Robot is not null ||
                target.Info.Objective is not null ||
                barrier ||
                structure;

            bool airborne = ichigo && target.Buffs.Active(now).Any(buff =>
                _arena.Data.Row(
                    "BuffTemplate_table",
                    ("nBuffId", buff.Template)).Int("nBuffShowType") == 1);

            bool bombCart =
                target.Info.Objective?.Kind == SourceObjectiveKind.BombCart;
            int marks = CaptureMarks(observer, target, now);
            bool controlled = types.Any(t => t is 30 or 35 or 36 or 62);

            bool silenced = types.Contains(66);

            targets.Add(new(
                target.Id,
                target.Generation,
                position,
                velocity,
                Number(target.Hp / target.MaxHp),
                Number(target.Hp),
                now,
                robot,
                objective,
                target.Info.Summon is null,
                zoro && target.Buffs.Get(351112, now)?.Caster == observer.Id,
                ichigo && target.Buffs.Get(339210, now)?.Caster == observer.Id,
                airborne,
                barrier,
                barrier || structure ? npc!.Rectangle : null,
                structure,
                bombCart,
                marks,
                controlled,
                silenced,
                target.Info.Summon is null && !objective ? target.Info.TankId : 0));
        }

        var bullets = CaptureBullets(observer, now);
        var winds = _arena.Map.Id == 170
                ? CaptureWinds(observer, now)
                : Array.Empty<SourcePvpBotWindObservation>();
        var vents = _arena.Map.Id == 40
                ? CaptureVents(observer, now)
                : Array.Empty<SourcePvpBotVentObservation>();

        // Chỉ giữ những mục tiêu nhìn thấy ở lần chụp này.
        // Mục tiêu biến mất rồi xuất hiện lại không dùng vận tốc cũ.
        _previous = targets.ToDictionary(target => target.Id);

        return new(observer.Life, now, targets, bullets, winds, vents);
    }

    private List<SourcePvpBotBulletObservation> CaptureBullets(
        SourceActorState observer,
        long now)
    {
        var result = new List<SourcePvpBotBulletObservation>();
        var position = observer.PositionAt(now);

        foreach (var flight in _arena.Flights)
        {
            if (flight.Owner.Camp == observer.Camp)
                continue;

            // Đạn base dùng cơ chế riêng trong nguồn, không phải
            // bullet thường của observe_bullets.
            if (flight.Owner.Info.Robot?.Base == true)
                continue;

            var path = flight.Path;

            // Đạn bám mục tiêu dùng vị trí đã được mô phỏng ghi nhận.
            // Không đọc vị trí mới của mục tiêu để tự dự đoán lại đạn.
            var point = path.Target.HasValue
                ? path.Position
                : SourceGeometry.PointAt(
                    path.Start,
                    path.Destination,
                    Math.Clamp(
                        (double)(now - path.Begin) /
                        Math.Max(1, path.Finish - path.Begin),
                        0,
                        1));

            // Đạn chỉ dùng tầm nhìn trực tiếp của bot, không của đồng đội.
            if (Distance(position, point) > 600 ||
                _arena.Map.WallContact(position, point) is not null)
            {
                continue;
            }

            double dx = path.Destination.X - point.X;
            double dy = path.Destination.Y - point.Y;
            double length = Math.Sqrt(dx * dx + dy * dy);

            if (length == 0)
                continue;

            result.Add(new(
                flight.Id,
                point,
                new(
                    dx / length * path.Speed,
                    dy / length * path.Speed),
                now));
        }

        return result;
    }

    private SourcePvpBotWindObservation[] CaptureWinds(
    SourceActorState observer,
    long now)
    {
        var position = observer.PositionAt(now);
        var result = new List<SourcePvpBotWindObservation>();

        foreach (var wind in _arena.Actors)
        {
            if (wind.Info.Wind is null || !wind.Alive)
                continue;

            var point = wind.PositionAt(now);

            // Theo quicksand_map.observe: chỉ thấy lốc trong tầm 600 và không bị tường chắn.
            if (Distance(position, point) > 600 ||
                _arena.Map.WallContact(position, point) is not null)
            {
                continue;
            }

            var velocity = new MapPoint(0, 0);

            if (wind.Motion is { } motion)
            {
                double span = Math.Max(1, motion.End - motion.Begin);
                velocity = new(
                    (motion.Destination.X - motion.Start.X) * 1000d / span,
                    (motion.Destination.Y - motion.Start.Y) * 1000d / span);
            }

            result.Add(new(point, velocity, now));
        }

        return result.ToArray();
    }
    private static int CaptureMarks(
        SourceActorState observer,
        SourceActorState target,
        long now) =>
        observer.Kit switch
        {
            LegolasSourceKit legolas => legolas.BotMarkStage(target, now),
            ScorpionSourceKit scorpion => scorpion.BotMarkStacks(target, now),
            StarLordSourceKit starLord => starLord.BotMarkStacks(target, now),
            AssassinSourceKit assassin => assassin.BotHasMark(target, now) ? 1 : 0,
            DeadpoolSourceKit deadpool => deadpool.BotMarked(target, now) ? 1 : 0,
            _ => observer.Info.TankId switch
            {
                10000039 => target.HasBuff(313132, now)
                    ? 2
                    : target.HasBuff(313131, now) ? 1 : 0,
                10000047 => Enumerable.Range(0, 4)
                    .Select(i => target.HasBuff(321121 + i, now) ? i + 1 : 0)
                    .Max(),
                10000067 => target.Buffs.Get(342208, now)?.Caster == observer.Id ? 1 : 0,
                10000081 => target.Buffs.Get(355202, now)?.Caster == observer.Id ? 1 : 0,
                10000099 => target.Buffs.Get(374405, now)?.Caster == observer.Id ? 1 : 0,
                10000079 => target.HasBuff(353401, now) ? 1 : 0,
                10000092 => Enumerable.Range(367203, 4)
                    .Any(b => target.Buffs.Get(b, now)?.Caster == observer.Id) ? 1 : 0,
                10000093 => target.Buffs.Get(368405, now)?.Caster == observer.Id ? 1 : 0,
                10000049 =>
                    (target.Buffs.Get(324203, now)?.Caster == observer.Id ? 1 : 0) |
                    (target.Buffs.Get(324402, now)?.Caster == observer.Id ? 2 : 0) |
                    (target.Buffs.Get(324413, now)?.Caster == observer.Id ? 4 : 0),
                10000104 => target.Buffs.Get(379302, now)?.Caster == observer.Id ? 1 : 0,
                10000087 => target.Buffs.Get(361403, now)?.Caster == observer.Id ? 1 : 0,
                10000083 => target.Buffs.Get(357404, now)?.Caster == observer.Id ? 1 : 0,
                10000080 =>
                    (target.Buffs.Get(354208, now)?.Caster == observer.Id ? 1 : 0) |
                    (target.Buffs.Get(354303, now)?.Caster == observer.Id ? 2 : 0),
                10000054 =>
                    (target.HasBuff(329302, now) ? 1 : 0) |
                    (target.Kit.CcImmune(false) ||
                     observer.Arena.Controls.CcImmune(target.ControlState(), now, false) ? 2 : 0),
                10000091 => (target.CaoCaoHostage is not null || target.HasBuff(366806, now)) ? 1 : 0,
                10000115 => target.Buffs.Get(391413, now)?.Caster == observer.Id ? 1 : 0,
                10000084 =>
                    (target.HasBuff(358501, now) ? 1 : 0) |
                    (target.HasBuff(358604, now) ? 2 : 0),
                10000094 or 10000097 or 10000113 =>
                    (target.HasBuff(389202, now) ? 1 : 0) |
                    (target.HasBuff(372202, now) ? 2 : 0),
                _ => 0
            }
        };
    private SourcePvpBotVentObservation[] CaptureVents(
    SourceActorState observer,
    long now)
    {
        if (_arena.Match is not SourcePkController { Survival: { } survival })
            return Array.Empty<SourcePvpBotVentObservation>();

        var position = observer.PositionAt(now);
        var result = new List<SourcePvpBotVentObservation>();

        foreach (var vent in survival.VentStates)
        {
            // Theo death_city.observe: chỉ thấy địa hỏa trong tầm 600 và không bị tường chắn.
            if (Distance(position, vent.Position) > 600 ||
                _arena.Map.WallContact(position, vent.Position) is not null)
            {
                continue;
            }

            result.Add(new(vent.Position, now, vent.End));
        }

        return result.ToArray();
    }

    private SourceActorState GetObserver()
    {
        var observer = _arena.Actor(_botId)
            ?? throw new InvalidOperationException(
                "Không tìm thấy bot cần quan sát.");

        if (observer.Info.Human ||
            observer.Info.Summon is not null ||
            !SourcePvpBotTankRegistry.Supports(observer.Info.TankId))
        {
            throw new NotSupportedException(
                "Bộ quan sát này chỉ dùng cho bot có chính sách AI legacy.");
        }

        return observer;
    }

    private static double Number(SourceDecimal value) =>
        double.Parse(value.ToString(), CultureInfo.InvariantCulture);

    private static double Distance(MapPoint a, MapPoint b) =>
        SourceBattleMap.Distance(a, b);
}