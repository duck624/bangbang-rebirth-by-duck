namespace BangBang.Domain;

internal sealed record SourcePve201Setup(SourcePveBalance Balance, SourcePveGradingProfile Grading);
public sealed record SourcePveLivesFact(long Account, int Lives) : SourceBattleFact;
public sealed record SourcePveResultFact(int MapId, int RequestedMapId, bool Won, int Seconds, int Lives,
    SourceScoreRow Player, SourcePveGrades Evaluation) : SourceBattleFact;

/// <summary>Solo map201: nhiệm vụ + actor/AI thật, chưa phải adapter phòng/lưu thưởng.</summary>
public sealed class SourcePve201Controller : SourceMatchController
{
    private readonly SourceActorState _player;
    private readonly SourcePveBalance _balance;
    private readonly SourcePveGradingProfile _grading;
    private readonly SourcePveDefinition _definition;
    private readonly SourceNpcNavigation _navigation;
    private readonly SourcePveHpLedger _ledger = new();
    private readonly Dictionary<int, SourcePveNpc201Brain> _brains = [];
    private readonly List<(uint Id, int Template)> _intro = [];
    private readonly int[] _stats = new int[21];
    private SourceDecimal _rawDamage;
    public SourceMapObjects Objects { get; private set; } = null!;
    public SourcePveAmbushMission Mission { get; }
    public SourcePveResultFact? Result { get; private set; }
    public SourceScoreRow PlayerRow => new(_player.Id, _player.Info.AccountId, _player.Info.TankId,
        _player.Info.TankLevel, 1, true, Array.AsReadOnly(_stats.ToArray()));
    public override bool Finished => Mission.Finished;
    public override long Deadline => Mission.Deadline;
    public override bool InputAllowed(long now) => !Finished && now >= Mission.IntroUntil;
    internal SourcePve201Controller(SourceBattleArena arena, SourcePve201Setup setup) : base(arena)
    {
        _balance = setup.Balance; _grading = setup.Grading; _grading.Validate();
        _player = arena.Actors.Single();
        if (arena.Map.Id != 201 || !_player.Info.Human || _player.Id != 1 || _player.Camp != 1 ||
            _player.Info.Summon is not null || _balance.Request.LayoutId != 201 || _grading.MapId != 201 ||
            _grading.RequestedMapId != _balance.Request.RequestId || _grading.RecommendedPower != _balance.RecommendedPower ||
            _grading.HelperPower != (_player.Info.PveHelper?.Attributes.Score ?? 0))
            throw new ArgumentException("Cấu hình trận solo map201 không khớp.");
        _definition = arena.Map.Script?.Pve ?? throw new ArgumentException("Thiếu nhiệm vụ map201.");
        Mission = new(_definition, arena.Now); _navigation = new(arena.Map);
    }
    public override void Start(long now)
    {
        // Nguồn cấp ba ID intro trước vật thể map; giữ thứ tự allocator.
        foreach (int template in new[] { 50353, 336302, 4083 })
        {
            uint id = Arena.NewId(6); _intro.Add((id, template));
            Arena.Emit(new BuffAddedFact(_player.Id, template, id, 1, _player.Id, 3000));
        }
        Objects = SourceMapObjects.ForPve201(Arena, Arena.Map.Script!, () => { Mission.Ambush(); ApplyChanges(Arena.Now); });
        Arena.Schedule(Mission.IntroUntil, new MatchStartKitsEvent());
        Arena.Schedule(Mission.IntroUntil, new MatchTickEvent());
    }
    internal override void StartKits(long now) { if (!Finished && _player.InRoom) _player.Kit.Spawn(now); }
    public override void Tick(long now)
    {
        if (Finished) return;
        foreach (var (id, _) in _intro) Arena.Emit(new BuffRemovedFact(_player.Id, id)); _intro.Clear();
        Objects.Tick(now);
        if (!Finished) { Mission.Tick(now, _player.PositionAt(now), _player.Alive, _player.Stasis); ApplyChanges(now); }
        foreach (var brain in _brains.Values.ToArray()) { if (Finished) break; brain.Tick(now); }
        if (!Finished && now < Deadline) Arena.Schedule(now + 50, new MatchTickEvent());
    }
    // BattleArena.tick của Python xử lý actor.update ở mốc cuối trước timeout.
    // Hook cuối frame giữ thứ tự đó, không finalize bên trong map tick.
    internal override void AfterFrame(long now)
    {
        if (!Finished) { Mission.Timeout(now); ApplyChanges(now); }
    }
    private static bool Eligible(SourceActorState actor) => actor.Info.PveNpc is { Loop: false, Unscored: false, Hostage: false, Trap: false } && actor.Camp != 1;
    public override void HealthCommitted(SourceActorState victim, SourceDecimal before, ActorLife? credit, long now)
    {
        if (Finished) return;
        var loss = SourceDecimal.Max(0, before - victim.Hp);
        if (victim == _player) _stats[13] = checked(_stats[13] + (int)loss.RoundEvenInt64());
        if (loss <= 0 || victim.Info.PveNpc is null || victim.Camp == 1 || victim.Info.PveNpc.Unscored) return;
        var source = credit.HasValue ? Arena.Actor(credit.Value.ObjectId) : null;
        bool valid = source is not null && source.Life == credit && source.Camp != victim.Camp;
        var owner = !valid ? null : source == _player ? source : Arena.Actor(source!.Info.Summon?.Owner ?? 0);
        bool credited = owner == _player && source!.Camp == _player.Camp;
        _ledger.Record(victim.Id, victim.MaxHp, before, victim.Hp, credited, Eligible(victim));
        if (credited) { _rawDamage += loss; _stats[6] = checked((int)_rawDamage.RoundEvenInt64()); }
    }
    public override void Died(SourceActorState victim, ActorLife? credit, long now)
    {
        if (Finished) return;
        if (victim == _player) { _stats[0]++; Mission.PlayerDied(now); }
        else if (victim.Info.PveNpc is { } npc) { _stats[2]++; Mission.NpcDied(npc.Point, npc.Template, now); }
        ApplyChanges(now);
    }
    public override int? RespawnDelay(SourceActorState actor, long now) => !Finished && actor == _player ? 5000 : null;
    private void ApplyChanges(long now)
    {
        foreach (var change in Mission.Drain())
        {
            switch (change)
            {
                case SourcePveSpawnChange spawn:
                    var row = _definition.Spawns.Single(s => s.Point == spawn.Point);
                    var actor = SourcePveNpc201Kit.Spawn(Arena, _balance, spawn.Template, spawn.Point, row.Position);
                    _brains.Add(actor.Id, new(actor, _navigation)); break;
                case SourcePveRemoveChange remove: Objects.DismantlePveGate(remove.Instance, now); break;
                case SourcePveLifeChange life: Arena.Emit(new SourcePveLivesFact(_player.Info.AccountId, life.Lives)); break;
                case SourcePveFinishChange finish:
                    foreach (var npc in Arena.Actors) _ledger.Include(npc.Id, npc.MaxHp, npc.Hp, Eligible(npc));
                    var totals = _ledger.Totals();
                    Result = new(201, _balance.Request.RequestId, finish.Won, finish.Seconds, finish.Lives, PlayerRow,
                        SourcePveGrading.Evaluate(_grading, finish.Won, totals.Damage, totals.Total, Mission.Deaths, finish.Seconds));
                    Arena.Freeze(now); Arena.Emit(Result); break;
                default: throw new InvalidOperationException("Sự kiện phụ bản chưa có adapter.");
            }
        }
    }
    public override IReadOnlyList<SourceBattleFact> Snapshot(long now)
    {
        var facts = new List<SourceBattleFact>();
        foreach (var (id, template) in _intro) facts.Add(new BuffAddedFact(_player.Id, template, id, 1, _player.Id, checked((int)Math.Max(0, Mission.IntroUntil - now))));
        facts.Add(new SourcePveLivesFact(_player.Info.AccountId, Mission.Lives));
        if (Result is not null) facts.Add(Result);
        return facts.AsReadOnly();
    }
}
