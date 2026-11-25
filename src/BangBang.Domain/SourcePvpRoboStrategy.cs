namespace BangBang.Domain;

/// <summary>
/// Ghép chiến thuật legacy cho bot Zoro/Ichigo trên Robo.
/// Chỉ trả ý định; runtime thực thi bằng kit thật.
/// team cung cấp các strategy bot trong cùng trận.
/// </summary>
public sealed class SourcePvpRoboStrategy : ISourcePvpBotStrategy
{
    private readonly SourceBattleArena _arena;
    private readonly SourceActorState _actor;
    private readonly SourceNpcNavigation _navigation;
    private readonly SourcePvpBotKitBridge _bridge;
    private readonly SourcePvpBotRepairPlanner _repair;
    private readonly SourcePvpBotFiringPosition _firing;
    private readonly SourcePvpBotObstacleProbe _obstacles;
    private readonly Func<double, double, double> _uniform;
    private readonly Func<double, double, double> _gauss;
    private readonly Func<IEnumerable<SourcePvpRoboStrategy>> _team;

    private SourcePvpBotRouteBlockerHint? _blocker;
    private readonly SourcePvpBotCaptureOrders _captureOrders;
    private IReadOnlyList<SourcePvpBotTargetObservation> _lastObservations = Array.Empty<SourcePvpBotTargetObservation>();
    private MapPoint? _goal;
    private int _stage;

    public int? TargetId { get; private set; }

    internal SourcePvpBotCapturePeer CapturePeer =>
    new(_actor.Id, _repair.BoxId.HasValue, _lastObservations);

    public SourcePvpRoboStrategy(
        SourceBattleArena arena,
        int botId,
        SourceNpcNavigation navigation,
        Func<double, double, double> uniform,
        Func<double, double, double> gauss,
        Func<IEnumerable<SourcePvpRoboStrategy>>? team = null,
        SourcePvpBotCaptureOrders? captureOrders = null)
    {
        ArgumentNullException.ThrowIfNull(uniform);
        ArgumentNullException.ThrowIfNull(gauss);

        _arena = arena;
        _actor = arena.Actor(botId)
            ?? throw new ArgumentException("Không tìm thấy bot.");

        _navigation = navigation;
        _bridge = new(arena, botId);
        _repair = new(arena.Map, navigation);
        _firing = new(arena.Map, navigation);
        _obstacles = new(arena.Map);
        _uniform = uniform;
        _gauss = gauss;
        _team = team ?? (() => Array.Empty<SourcePvpRoboStrategy>());
        _captureOrders = captureOrders ?? new();
    }

    public void Reset()
    {
        TargetId = null;
        _blocker = null;
        _goal = null;
        _stage = 0;
        _lastObservations = Array.Empty<SourcePvpBotTargetObservation>();
        _repair.Reset();
        _firing.Reset();
        _obstacles.Reset();
    }

    public SourcePvpBotIntent Decide(
    SourcePvpBotDecisionContext context)
    {
        Validate(context);

        var self = context.Kit.Self;

        var nearby = context.Observed.Targets
            .Where(row =>
                Distance(self.Position, row.Position) < 960)
            .ToArray();

        var peers = Peers();

        var survival = SourcePvpBotSurvivalPolicy.Prepare(
            RepairContext(context, peers),
            _bridge.CaptureLastStandReadiness(context.Life),
            _repair,
            context.Kit);

        _lastObservations = context.Observed.Targets;

        var capturePeers = peers
            .Select(peer => peer.CapturePeer)
            .Append(CapturePeer)
            .ToArray();

        var combatSeen = nearby.Where(row => !row.Objective).ToArray();
        bool hasCombat = combatSeen.Length > 0;
        bool isSurvival = SourcePvpBotMapScope.IsSurvival(_arena.Map.Id);
        bool isEscort = SourcePvpBotMapScope.IsEscort(_arena.Map.Id);
        bool isBase = SourcePvpBotMapScope.IsBase(_arena.Map.Id);
        bool clearPath = SourcePvpBotMapScope.IsClearPath(_arena.Map.Id);
        bool clearBarriers = clearPath || isBase || isEscort || _arena.Map.Id == 21;

        int? siegeTargetId = null;
        SourcePvpBotCapturePlan? objective = null;

        if (isSurvival)
        {
            objective = SourcePvpBotSurvivalObjective.Goal(_arena, _actor);
        }
        else if (!survival.Recovering)
        {
            if (isBase)
            {
                var basePlan = SourcePvpBotBaseObjective.Goal(
                    _arena,
                    _actor,
                    nearby,
                    _firing,
                    SourcePvpBotSkillPolicy.BasicRange(context.Kit));

                if (basePlan is not null)
                {
                    objective = new(basePlan.Kind, basePlan.Position);
                    siegeTargetId = basePlan.SiegeTargetId;
                }
            }
            else if (SourcePvpBotMapScope.IsCapture(_arena.Map.Id))
            {
                objective = SourcePvpBotCaptureObjective.Goal(
                    _arena,
                    _actor,
                    combatSeen,
                    _captureOrders,
                    capturePeers);
            }
            else if (isEscort)
            {
                objective = SourcePvpBotEscortObjective.Goal(
                    _arena,
                    _actor,
                    nearby,
                    _navigation);
            }
        }

        if (objective is null &&
            !survival.Recovering &&
            _arena.Map.Id is 20 or 36)
        {
            objective = SourcePvpBotMapObjectives.CowGoal(
                _arena, _actor, combatSeen);
        }

        if (objective is null &&
            !survival.Recovering &&
            !hasCombat)
        {
            objective = _arena.Map.Id switch
            {
                21 => SourcePvpBotMapObjectives.EnergyGoal(_arena, _actor),
                18 => SourcePvpBotMapObjectives.TotemGoal(_arena, _actor),
                1 => SourcePvpBotMapObjectives.MayaGoal(_arena, _actor, nearby),
                _ => null
            };
        }

        if (objective is null &&
            clearPath &&
            !survival.Recovering &&
            !hasCombat)
        {
            var patrol = SourcePvpRoboMovement.Patrol(
                _arena.Map,
                self.Id,
                self.Camp,
                self.Position,
                _stage);

            _stage = patrol.NextStage;

            var destination = _arena.Map.Id == 35
                ? SourcePvpBotPortalRouting.Approach(
                    _arena,
                    _actor,
                    patrol.Goal,
                    nearby,
                    context.Now)
                : patrol.Goal;

            objective = new("clear_path", destination);
        }

        var focus = peers
            .Where(peer => peer.TargetId.HasValue)
            .Select(peer => peer.TargetId.GetValueOrDefault())
            .ToArray();

        var selection = SourcePvpBotTargeting.SelectRobo(
            self.Position,
            nearby,
            focus,
            survival.Recovering,
            _blocker,
            objective?.Position,
            clearBarriers);

        _blocker = selection.RouteBlocker;

        var eligible = nearby.Where(row =>
            !row.Barrier ||
            ((!hasCombat || isBase) &&
             !survival.Recovering &&
             ((_blocker is not null &&
               row.Id == _blocker.Target.ObjectId &&
               row.Generation == _blocker.Target.Generation) ||
              (clearBarriers &&
               objective is not null &&
               row.Rectangle.HasValue &&
               SourceGeometry.RectangleContact(
                   self.Position,
                   objective.Position,
                   [row.Rectangle.Value]) is not null))))
            .ToArray();

        var target = selection.Target;
        if (isEscort && !survival.Recovering)
        {
            var escortCandidates = SourcePvpBotEscortObjective.Targets(
                _actor,
                eligible,
                combatSeen,
                objective);

            if (escortCandidates.Count == 0)
            {
                target = null;
            }
            else
            {
                var focusCounts = focus
                    .GroupBy(id => id)
                    .ToDictionary(group => group.Key, group => group.Count());

                target = escortCandidates
                    .OrderBy(candidate =>
                        Distance(self.Position, candidate.Position) +
                        candidate.HpRatio * 180d -
                        focusCounts.GetValueOrDefault(candidate.Id) * 40d +
                        (objective is not null
                            ? Distance(objective.Position, candidate.Position) * .4
                            : 0d))
                    .First();
            }
        }

        if (isBase && !survival.Recovering)
        {
            var baseCandidates = SourcePvpBotBaseObjective.Targets(
                _arena,
                _actor,
                eligible,
                combatSeen,
                objective,
                siegeTargetId);

            if (baseCandidates.Count == 0)
            {
                target = null;
            }
            else
            {
                var focusCounts = focus
                    .GroupBy(id => id)
                    .ToDictionary(group => group.Key, group => group.Count());

                target = baseCandidates
                    .OrderBy(candidate =>
                        Distance(self.Position, candidate.Position) +
                        candidate.HpRatio * 180d -
                        focusCounts.GetValueOrDefault(candidate.Id) * 40d +
                        (objective is not null
                            ? Distance(objective.Position, candidate.Position) * .4
                            : 0d))
                    .First();
            }
        }

        TargetId = target?.Id;

        bool forceRepath =
            survival.Repair?.ForceRepath == true;

        if (target is null)
        {
            if (survival.Repair is { } repair)
            {
                _goal = repair.Goal;
            }
            else if (objective is not null)
            {
                _goal = objective.Position;
            }
            else
            {
                var patrol = SourcePvpRoboMovement.Patrol(
                    _arena.Map,
                    self.Id,
                    self.Camp,
                    self.Position,
                    _stage);

                _goal = patrol.Goal;
                _stage = patrol.NextStage;
            }

            var supportContext = context.Kit with
            {
                Objective = objective?.Kind,
                Goal = _goal
            };

            _goal = SourcePvpBotSkillPolicy.AdjustGoal(
                supportContext,
                eligible,
                _goal,
                survival.Recovering);

            var supportSeen = SourcePvpBotSkillPolicy.NeedsFullSeenForSupport(self.TankId)
                ? context.Observed.Targets
                : eligible;

            return new(
                _goal,
                SourcePvpBotSkillPolicy.SupportChoices(
                    supportContext with { Goal = _goal },
                    supportSeen,
                    survival.Recovering,
                    context.Observed.Bullets),
                ForceRepath: forceRepath);
        }

        var cursor = SourcePvpBotLegacyAim.Sample(
            context.Kit.Bounds,
            self.Position,
            target,
            _uniform,
            _gauss);

        IReadOnlySet<MapRectangle>? exclude =
            target.Rectangle is { } rectangle
                ? new HashSet<MapRectangle> { rectangle }
                : null;

        bool blocked = _arena.Map.WallContact(
            self.Position,
            target.Position,
            exclude: exclude) is not null;

        bool retreat = survival.RetreatWhenEngaged;

        if (survival.Repair is { } recovery)
        {
            _goal = recovery.Goal;
        }
        else if (retreat)
        {
            _goal = isSurvival && objective is not null
                ? objective.Position
                : _arena.Map.Spawn(
                    self.Camp,
                    _actor.Info.SpawnIndex,
                    respawn: true);
        }
        else if (target.Barrier || (isBase && target.Structure))
        {
            var friends = _arena.Actors
                .Where(ally =>
                    ally != _actor &&
                    ally.Alive &&
                    ally.Camp == self.Camp &&
                    ally.Info.MapNpc is null)
                .Select(ally => ally.PositionAt(context.Now))
                .ToArray();

            _goal = _firing.Find(
                self.Position,
                target,
                SourcePvpBotSkillPolicy.BasicRange(context.Kit),
                friends) ?? (objective?.Position ?? target.Position);
        }
        else if (objective?.Kind is "flag_hold" or "bomb_escort" or "bomb_intercept")
        {
            _goal = objective.Position;
        }
        else if (objective is not null &&
                 objective.Kind is not ("totem" or "clear_path" or "base_push") &&
                 (Distance(self.Position, target.Position) > 300 ||
                  Distance(target.Position, objective.Position) > 360))
        {
            // Theo bot_ai.py dòng 817: không bỏ mục tiêu (che cờ/hộ tống Tù Trưởng)
            // để đuổi theo mục tiêu ở xa; mục tiêu totem/clear_path vẫn giữ khoảng cách bắn thường.
            _goal = objective.Position;
        }
        else
        {
            _goal = SourcePvpRoboMovement.CombatGoal(
                _arena.Map,
                self,
                target,
                false,
                blocked,
                _actor.Info.SpawnIndex,
                SourcePvpBotSkillPolicy.DesiredRange(context.Kit));
        }

        if (isSurvival && _goal.HasValue)
        {
            _goal = SourcePvpBotSurvivalObjective.ConstrainGoal(
                _arena,
                _actor,
                _goal.Value,
                combatSeen);
        }

        var kit = context.Kit with
        {
            Objective = objective?.Kind,
            Goal = _goal
        };

        _goal = SourcePvpBotSkillPolicy.AdjustGoal(
            kit,
            eligible,
            _goal,
            survival.Recovering);

        kit = kit with { Goal = _goal };

        var aim = SourcePvpBotSkillPolicy.NeedsAimSteer(self.TankId)
            ? cursor
            : (MapPoint?)null;

        if (SourcePvpBotSkillPolicy.IsChanneling(kit))
        {
            return new(
                _goal,
                Array.Empty<SourcePvpBotSkillChoice>(),
                aim,
                survival.Repair?.Threats,
                forceRepath);
        }

        var choices = new List<SourcePvpBotSkillChoice>();

        var combatSupportSeen = SourcePvpBotSkillPolicy.NeedsFullSeenForSupport(self.TankId)
            ? context.Observed.Targets
            : eligible;

        choices.AddRange(
            SourcePvpBotSkillPolicy.SupportChoices(
                kit,
                combatSupportSeen,
                survival.Recovering,
                context.Observed.Bullets));

        if (self.AttackBlocked)
        {
            choices.AddRange(
                SourcePvpBotSkillPolicy.CcBreakChoices(
                    kit,
                    target,
                    eligible,
                    context.Observed.Bullets,
                    cursor,
                    retreat,
                    blocked,
                    context.Now));
        }
        else if (!SourcePvpBotSkillPolicy.HoldStealth(kit, target, retreat))
        {
            bool basicOpen = Distance(self.Position, target.Position) <=
                    SourcePvpBotSkillPolicy.BasicRange(kit) &&
                _arena.Map.WallContact(
                    self.Position,
                    cursor,
                    exclude: exclude) is null;

            if (target.Barrier || (isBase && target.Structure))
            {
                if (basicOpen)
                {
                    choices.AddRange(
                        SourcePvpBotSkillPolicy.StructureChoices(
                            kit, target, eligible, cursor, retreat));
                    choices.Add(new(0, cursor, target.Id));
                }
            }
            else
            {
                choices.AddRange(
                    SourcePvpBotSkillPolicy.Choices(
                        kit,
                        target,
                        eligible,
                        context.Observed.Bullets,
                        cursor,
                        retreat,
                        blocked,
                        context.Now));

                if (basicOpen && SourcePvpBotSkillPolicy.BasicAllowed(kit, target))
                    choices.Add(new(0, cursor, target.Id));
            }
        }

        return new(
            _goal,
            choices,
            aim,
            survival.Repair?.Threats,
            forceRepath);
    }


    public SourcePvpBotWalkOverride? AfterCast(
    SourcePvpBotDecisionContext context)
    {
        Validate(context);

        bool hasBullets = context.Observed.Bullets.Count > 0;
        bool hasWinds = _arena.Map.Id == 170 &&
                        context.Observed.Winds.Count > 0;
        bool hasVents = _arena.Map.Id == 40 &&
                        context.Observed.Vents.Count > 0;

        if (!hasBullets && !hasWinds && !hasVents)
            return null;

        var water = _arena.WaterRectangles(context.Now);

        bool CanWalk(MapPoint start, MapPoint end) =>
            _arena.Map.WalkEnd(start, end, water) == end;

        SourcePvpBotWalkOverride? movement = null;

        if (hasBullets)
        {
            movement = SourcePvpRoboMovement.Evade(
                _actor.Id,
                context.Kit.Self.Position,
                context.Observed.Bullets,
                context.Now,
                CanWalk);
        }

        if (hasWinds)
        {
            var windEvade = SourcePvpBotQuicksandHazard.Evade(
                context.Kit.Self.Position,
                context.Observed.Winds,
                context.Now,
                CanWalk);

            if (windEvade is not null)
                movement = windEvade;
        }

        if (hasVents)
        {
            var currentGoal = movement?.Goal ?? _goal ?? context.Kit.Self.Position;
            var ventEvade = SourcePvpBotSurvivalObjective.EvadeVents(
                _arena,
                context.Kit.Self.Position,
                currentGoal,
                context.Observed.Vents,
                context.Now,
                CanWalk);

            if (ventEvade is not null)
                movement = ventEvade;
        }

        if (movement is not null)
            _goal = movement.Goal;

        return movement;
    }

    public void NoteBlockage(
        SourcePvpBotDecisionContext context,
        SourcePvpBotWalkDecision decision)
    {
        Validate(context);

        SourcePvpBotObstacleState? Resolve(int id)
        {
            var actor = _arena.Actor(id);

            return actor?.Info.MapNpc is { } definition
                ? new(actor.Life, actor.Camp, actor.Alive, definition)
                : null;
        }

        var hint = _obstacles.Find(
            context.Kit.Self,
            decision,
            context.Observed.Targets,
            Resolve,
            _arena.WaterRectangles(context.Now));

        // Chỉ lưu; không chọn mục tiêu hoặc cast ngay tại đây.
        if (hint is not null)
            _blocker = hint;
    }

    private SourcePvpBotRepairContext RepairContext(
        SourcePvpBotDecisionContext context,
        IReadOnlyList<SourcePvpRoboStrategy> peers)
    {
        var boxes = _arena.Actors
            .Where(actor =>
                actor.Info.MapNpc?.Type == 6 &&
                actor.Kit is SourceMapObjectKit)
            .Select(actor => new SourcePvpBotRepairBox(
                actor.Id,
                actor.Camp,
                actor.Position,
                actor.Info.MapNpc!.Rectangle,
                actor.Alive,
                ((SourceMapObjectKit)actor.Kit).RepairBusy))
            .ToArray();

        var neighbors = _arena.Actors
            .Where(actor =>
                actor.Camp == _actor.Camp &&
                actor.Info.Summon is null)
            .Select(actor => new SourcePvpBotRepairNeighbor(
                actor.Id,
                actor.Camp,
                actor.PositionAt(context.Now),
                actor.Alive))
            .ToArray();

        var reservations = peers
            .Where(peer => peer._repair.BoxId.HasValue)
            .Select(peer => new SourcePvpBotRepairReservation(
                peer._actor.Id,
                peer._actor.Camp,
                peer._actor.Alive,
                peer._repair.BoxId.GetValueOrDefault(),
                peer._repair.CheckAt))
            .ToArray();

        long readyAt = (_arena.Match as SourcePkController)
            ?.Objects?.RepairReadyAt(_actor.Id) ?? 0;

        return new(
            context.Kit.Self,
            context.Now,
            readyAt,
            boxes,
            neighbors,
            reservations,
            context.Observed.Targets,
            _arena.WaterRectangles(context.Now));
    }

    private SourcePvpRoboStrategy[] Peers() =>
        _team()
            .Where(peer =>
                !ReferenceEquals(peer, this) &&
                ReferenceEquals(peer._arena, _arena) &&
                peer._actor.Id != _actor.Id &&
                peer._actor.Camp == _actor.Camp &&
                peer.Attached)
            .DistinctBy(peer => peer._actor.Id)
            .ToArray();

    private bool Attached =>
        ReferenceEquals(_arena.Actor(_actor.Id), _actor) &&
        _actor.InRoom;

    private void Validate(SourcePvpBotDecisionContext context)
    {
        if (!Attached ||
            !_actor.Alive ||
            context.Now != _arena.Now ||
            context.Life != _actor.Life ||
            context.Kit.Self.Id != _actor.Id ||
            context.Kit.Self.Camp != _actor.Camp ||
            context.Kit.Self.TankId != _actor.Info.TankId ||
            context.Kit.Self.Position != _actor.PositionAt(context.Now) ||
            context.Observed.Observer != default &&
                context.Observed.Observer != context.Life)
        {
            throw new InvalidOperationException(
                "Context chiến thuật không còn khớp bot/thời điểm hiện tại.");
        }
    }

    private static double Distance(MapPoint a, MapPoint b) =>
        SourceBattleMap.Distance(a, b);
}