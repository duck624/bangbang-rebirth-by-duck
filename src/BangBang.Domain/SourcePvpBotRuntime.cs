namespace BangBang.Domain;

/// <summary>
/// Điều phối một bot trong một trận.
/// Caller phải Advance arena trước, rồi gọi Tick tại Arena.Now.
/// Không có timer riêng và không tự gọi Advance.
/// </summary>
public sealed class SourcePvpBotRuntime
{
    private readonly SourceBattleArena _arena;
    private readonly SourceActorState _actor;
    private readonly ISourcePvpBotStrategy _strategy;
    private readonly Func<int, int, int> _randomInt;

    private readonly SourcePvpBotKitBridge _bridge;
    private readonly SourcePvpBotPerception _perception;
    private readonly SourcePvpBotWalker _walker;

    private readonly SourcePvpBotLegacyReaction<SourcePvpBotPerceptionFrame>
        _reaction;

    private SourcePvpBotPerceptionFrame _observed =
        SourcePvpBotPerceptionFrame.Empty;

    private MapPoint? _goal;
    private IReadOnlyList<MapPoint> _repairThreats = Array.Empty<MapPoint>();
    private int _generation = -1;
    private long _lastTick = -1;
    private long _lastPortalJump;
    private bool _insideTick;
    public bool Stopped { get; private set; }

    public SourcePvpBotRuntime(
        SourceBattleArena arena,
        int botId,
        SourceNpcNavigation navigation,
        ISourcePvpBotStrategy strategy,
        Func<int, int, int> randomIntInclusive,
        SourcePvpBotDifficulty? difficulty = null)
    {
        ArgumentNullException.ThrowIfNull(strategy);
        ArgumentNullException.ThrowIfNull(randomIntInclusive);

        // A caller without a preset retains the raw Python cadence for source
        // comparisons; native matches always supply the selected difficulty.
        _reaction = new(
            () => SourcePvpBotPerceptionFrame.Empty,
            difficulty?.ReactionScale ?? 1d);

        _arena = arena;
        _actor = arena.Actor(botId)
            ?? throw new ArgumentException("Không tìm thấy bot.");

        _bridge = new(arena, botId);
        _perception = new(arena, botId);
        _walker = new(
            arena.Map,
            navigation,
            (_, goal, direct) => SourcePvpBotPortalRouting.Route(
                _arena,
                _actor,
                navigation,
                _observed.Targets,
                goal,
                direct,
                _arena.Now));

        _strategy = strategy;
        _randomInt = randomIntInclusive;

        // Mỗi bot phải có strategy riêng.
        // Navigation và bộ lấy mẫu RNG có thể dùng chung trong cùng trận.
        _strategy.Reset();
    }

    public void Tick()
    {
        if (Stopped)
            return;

        if (_insideTick)
            throw new InvalidOperationException("Không gọi lồng Tick của bot.");

        _insideTick = true;

        try
        {
            if (!ReferenceEquals(_arena.Actor(_actor.Id), _actor) ||
                !_actor.InRoom ||
                _arena.Match?.Finished == true)
            {
                StopCore();
                return;
            }

            long now = _arena.Now;

            if (now < _lastTick)
                throw new ArgumentException("Đồng hồ điều phối bot chạy lùi.");

            // Một thời điểm không được điều phối hai lần.
            if (now == _lastTick)
                return;

            _lastTick = now;

            if (_generation != _actor.Generation)
            {
                if (_generation >= 0)
                {
                    _strategy.Reset();
                    _perception.Reset();
                    _walker.Reset();
                    _observed = SourcePvpBotPerceptionFrame.Empty;
                    _goal = null;
                    _repairThreats = Array.Empty<MapPoint>();
                }

                _generation = _actor.Generation;

                // Không Reset reaction ở đây:
                // reaction cần biết generation đổi để giữ chờ hồi sinh 250ms.
            }

            if (!_arena.InputAllowed)
                return;

            if (_arena.Match is SourcePkController pk)
            {
                long jumpedAt = pk.PortalTeleportedAt(_actor.Id);

                if (jumpedAt > _lastPortalJump)
                {
                    _lastPortalJump = jumpedAt;
                    _walker.ClearPathAndRepath();
                }
            }

            _reaction.Tick(
                _actor.Generation,
                now,
                _actor.Alive,
                _randomInt,
                observed => React(observed),
                () =>
                {
                    _observed = _perception.Capture();
                    return _observed;
                });

            if (_arena.Match?.Finished == true)
            {
                StopCore();
                return;
            }

            if (!_arena.InputAllowed || !_actor.Alive || !_goal.HasValue)
                return;

            bool canMove =
                !_actor.Blocked("move", now) &&
                !_actor.Kit.WalkingLocked &&
                _actor.Speed(now) > 0;

            bool moving = _actor.Motion is { } motion && motion.End > now;

            IReadOnlyList<MapPoint> friends = Array.Empty<MapPoint>();
            IReadOnlyList<MapRectangle> water = Array.Empty<MapRectangle>();

            // Không dựng lại danh sách hình học khi chưa thể bắt đầu bước mới.
            if (canMove && !moving)
            {
                friends = _arena.Actors
                    .Where(ally =>
                        ally != _actor &&
                        ally.Alive &&
                        ally.Camp == _actor.Camp &&
                        ally.Info.MapNpc is null &&
                        ally.Info.Objective is null)
                    .Select(ally => ally.PositionAt(now))
                    .ToArray();

                water = _arena.WaterRectangles(now);
            }

            var walk = _walker.Next(new(
                _actor.Generation,
                now,
                _actor.PositionAt(now),
                _goal.Value,
                Alive: true,
                CanMove: canMove,
                MotionActive: moving,
                Allies: friends,
                Water: water,
                RepairThreats: _repairThreats));

            _bridge.TryWalk(_actor.Life, walk);

            if (walk.BlockedAt.HasValue)
            {
                // Dùng quan sát đã được lấy ở phản ứng gần nhất,
                // không tự lấy thêm một bản quan sát tức thì.
                _strategy.NoteBlockage(Context(_observed), walk);
            }
        }
        finally
        {
            _insideTick = false;
        }
    }

    public void Stop()
    {
        if (_insideTick)
            throw new InvalidOperationException("Không Stop lồng trong Tick bot.");

        StopCore();
    }

    private void React(SourcePvpBotPerceptionFrame observed)
    {
        var life = _actor.Life;

        var intent = _strategy.Decide(Context(observed))
            ?? throw new InvalidOperationException("Chiến thuật trả intent null.");

        var threats = intent.RepairThreats?.ToArray()
            ?? Array.Empty<MapPoint>();

        if (intent.Choices is null ||
            intent.Goal is { } goal && !Finite(goal) ||
            intent.Aim is { } aim && !_arena.Map.Inside(aim) ||
            threats.Any(point => !Finite(point)))
        {
            throw new InvalidOperationException("Ý định bot không hợp lệ.");
        }


        _goal = intent.Goal;
        _repairThreats = threats;

        if (intent.ForceRepath)
            _walker.RequestRepath();

        if (intent.Aim is { } destination &&
            _actor.Kit is ZoroSourceKit)
        {
            _bridge.TrySteerZoro(life, destination);
        }

        // Chỉ thử đến chiêu thành công đầu tiên.
        _bridge.TryFirst(life, intent.Choices);

        if (!_actor.Alive ||
            _actor.Life != life ||
            !_arena.InputAllowed)
        {
            return;
        }

        var movement = _strategy.AfterCast(Context(observed));

        if (movement is not null)
        {
            if (!Finite(movement.Goal))
                throw new InvalidOperationException("Đích né tránh không hợp lệ.");

            _goal = movement.Goal;

            if (movement.ForceRepath)
                _walker.RequestRepath();
        }
    }

    private SourcePvpBotDecisionContext Context(
        SourcePvpBotPerceptionFrame observed) =>
        new(
            _actor.Life,
            _arena.Now,
            _bridge.Capture(_actor.Life, goal: _goal),
            observed);

    private void StopCore()
    {
        if (Stopped)
            return;

        Stopped = true;
        _reaction.Reset();
        _perception.Reset();
        _walker.Reset();
        _strategy.Reset();

        _observed = SourcePvpBotPerceptionFrame.Empty;
        _goal = null;
        _repairThreats = Array.Empty<MapPoint>();
    }

    private static bool Finite(MapPoint point) =>
        double.IsFinite(point.X) && double.IsFinite(point.Y);
}