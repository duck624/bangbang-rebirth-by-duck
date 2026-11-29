namespace BangBang.Domain;

/// <summary>Luật trận thuần túy, dùng đồng hồ và sự kiện của arena; không phụ thuộc packet hay dữ liệu tài khoản.</summary>
public abstract class SourceMatchController(SourceBattleArena arena)
{
    protected SourceBattleArena Arena { get; } = arena;
    internal virtual void StartKits(long now) { }
    internal virtual void AfterFrame(long now) { }
    public virtual void AfterEvents(long now) { }
    public virtual bool SimulationPaused => false;
    public abstract bool Finished { get; }
    public abstract long Deadline { get; }
    public abstract bool InputAllowed(long now);
    public abstract void Start(long now);
    public abstract void Tick(long now);
    public abstract void HealthCommitted(SourceActorState victim, SourceDecimal before, ActorLife? credit, long now);
    public abstract void Died(SourceActorState victim, ActorLife? credit, long now);
    public abstract int? RespawnDelay(SourceActorState actor, long now);
    public abstract IReadOnlyList<SourceBattleFact> Snapshot(long now);
}
public enum SourcePkKind { Elimination, Capture, Base, Survival, Escort }
public sealed record SourcePkRules(int MapId, SourcePkKind Kind, int Seconds, int IntroMs)
{
    public static readonly IReadOnlyList<int> Maps = Array.AsReadOnly(new[] { 1, 4, 7, 9, 10, 12, 14, 17, 18, 19, 20, 21, 30, 34, 35, 36, 37, 40, 50, 70, 169, 170 });
    public static SourcePkRules For(int id)
    {
        if (!Maps.Contains(id)) throw new ArgumentException("Map không thuộc luật PvP nguồn.");
        var kind = id is 7 or 9 or 10 or 37 or 170 ? SourcePkKind.Capture : id is 12 or 14 or 50 or 169 ? SourcePkKind.Base : id is 30 or 40 ? SourcePkKind.Survival : id == 70 ? SourcePkKind.Escort : SourcePkKind.Elimination;
        int seconds = kind == SourcePkKind.Survival ? 150 : kind is SourcePkKind.Base or SourcePkKind.Escort ? 900 : kind == SourcePkKind.Capture ? 600 : id is 18 or 34 ? 210 : 240;
        return new(id, kind, seconds, id is 7 or 18 or 19 or 20 ? 0 : 3000);
    }
}
public sealed record SourceScoreRow(int Actor, long Account, int Tank, int Level, int Camp, bool Human, IReadOnlyList<int> Stats);
public sealed record MatchScoreFact(SourcePkKind Kind, int Camp1, int Camp2) : SourceBattleFact;
public sealed record MatchStatsFact(IReadOnlyList<SourceScoreRow> Rows) : SourceBattleFact;
public sealed record MatchKillFact(int Killer, int Victim, int Skill, MapPoint Position, int Multi, int Streak, int DeadStreak, bool First, IReadOnlyList<int> Assistants) : SourceBattleFact;
public sealed record MatchResultFact(SourcePkKind Kind, int MapId, int Seconds, int Winner, int Camp1, int Camp2, IReadOnlyList<SourceScoreRow> Rows, long BestKiller, long BestAssistant, long Mvp, long Destroyer) : SourceBattleFact;
public sealed record SourceFlagDefinition(int Index, MapPoint Position, int Camp, int Locked, int CaptureMs, int Score);
public sealed record SourceFlagView(int Index, int Camp, int Locked, int Progress);
public sealed record SourceFlagStatus(int Index, MapPoint Position, int Camp, int Score);
public sealed record MatchFlagsFact(IReadOnlyList<SourceFlagView> Flags) : SourceBattleFact;
public sealed record MatchFlagScoreFact(int Index, int Camp, int Gain) : SourceBattleFact;
public sealed record SourcePortalDefinition(int Index, MapPoint Position, int Radius, int State, int CooldownMs, IReadOnlyList<int> Destinations);
public sealed record MatchPortalsFact(IReadOnlyList<(int Index, int State)> Portals) : SourceBattleFact;
public sealed record SourcePortalStatus(int Index, MapPoint Position, int Radius, int State, IReadOnlyList<int> Destinations);
public sealed record MatchTickEvent : SourceBattleEvent;
public sealed record MatchStartKitsEvent : SourceBattleEvent;

/// <summary>Luật điểm/thời gian pk_rules.py và capture/portal. Các nhánh base, sinh tồn, hộ tống cần controller đặc thù trước khi mở phòng.</summary>
public sealed class SourcePkController : SourceMatchController
{
    private readonly SourcePkRules _rules;
    private readonly SourceNpcNavigation _navigation;
    private readonly SourceNpcRandom _npcRandom;
    private readonly List<SourceActorState> _robots = [];
    private readonly List<SourceActorState> _winds = [];
    private readonly List<(SourceRobotDefinition Definition, long Due)> _waves = [];

    public SourceMapObjects? Objects { get; private set; }
    public SourceMayaController? Maya { get; private set; }
    public SourceSurvivalController? Survival { get; private set; }
    public override bool SimulationPaused => Survival?.Waiting == true;
    public SourceMapObjectives? Objectives { get; private set; }
    private readonly Dictionary<int, int[]> _stats;
    private readonly Dictionary<int, Dictionary<int, (ActorLife Attacker, int VictimGeneration, long At)>> _contributors = [];
    private readonly Dictionary<int, int> _streaks = [];
    private readonly Dictionary<int, (int Count, long At)> _multi = [];
    private readonly List<(int Owner, uint Instance, int Template)> _intro = [];
    private readonly Flag[] _flags;
    private readonly Portal[] _portals;
    private readonly Dictionary<int, int> _exits = [];
    private readonly Dictionary<int, long> _portalJumps = [];
    private readonly Dictionary<int, SourceDecimal> _structures = [];
    private readonly int[] _scores = new int[3];
    private bool _firstBlood;
    private long _begin;
    public long IntroUntil { get; private set; }
    private long _deadline;
    public override long Deadline => _deadline;
    private bool _finished;
    public override bool Finished => _finished;
    public MatchResultFact? Result { get; private set; }
    public SourcePkRules Rules => _rules;
    public IReadOnlyList<SourceScoreRow> Rows => Array.AsReadOnly(_stats.Select(p => { var a = Arena.Actor(p.Key)!; return new SourceScoreRow(a.Id, a.Info.AccountId, a.Info.TankId, a.Info.TankLevel, a.Camp, a.Info.Human, Array.AsReadOnly(p.Value.ToArray())); }).ToArray());
    public int Score(int camp) => camp is 1 or 2 ? _scores[camp] : 0;
    public IReadOnlyList<SourceFlagStatus> FlagStates =>
    _flags.Select(f => new SourceFlagStatus(
        f.Definition.Index,
        f.Definition.Position,
        f.Camp,
        f.Definition.Score)).ToArray();
    public IReadOnlyList<SourcePortalStatus> PortalStates =>
    _portals.Select(p => new SourcePortalStatus(
        p.Definition.Index,
        p.Definition.Position,
        p.Definition.Radius,
        p.State,
        p.Definition.Destinations)).ToArray();
    internal bool HasPortalExit(int actorId) => _exits.ContainsKey(actorId);
    public long PortalTeleportedAt(int actorId) => _portalJumps.GetValueOrDefault(actorId);
    private sealed class Flag(SourceFlagDefinition value)
    {
        public readonly SourceFlagDefinition Definition = value;
        public int Camp = value.Camp, CaptureCamp;
        public long CaptureStarted, ScoreDue;
        public SourceFlagView? Last;
    }
    private sealed class Portal(SourcePortalDefinition value)
    {
        public readonly SourcePortalDefinition Definition = value;
        public int State = value.State;
        public long ReadyAt;
    }
    public SourcePkController(SourceBattleArena arena, IReadOnlyList<SourceFlagDefinition>? flags = null, IReadOnlyList<SourcePortalDefinition>? portals = null, bool installObjects = false) : base(arena)
    {
        _rules = SourcePkRules.For(arena.Map.Id);
        if (_rules.Kind is SourcePkKind.Base or SourcePkKind.Survival or SourcePkKind.Escort && !installObjects) throw new UnresolvedFormulaException("Chế độ cần controller mục tiêu/vòng đấu riêng, chưa dùng luật PvP chung thay thế.");
        _navigation = new(arena.Map); _npcRandom = new(arena.Random);
        _begin = arena.Now; IntroUntil = _begin + _rules.IntroMs;
        _deadline = (_rules.Kind == SourcePkKind.Survival ? IntroUntil : _begin) + _rules.Seconds * 1000;
        if (installObjects)
        {
            var script = arena.Map.Script ?? throw new InvalidOperationException("Thiếu định nghĩa vật thể map.");
            // Nguồn cấp ID cho vật tổ/bò trước khi dựng các vật thể static.
            foreach (var definition in (script.Robots ?? []).Concat(script.Mascots ?? [])) _robots.Add(arena.AddMapRobot(definition));
            foreach (var definition in script.BaseWaves ?? []) _waves.Add((definition, _begin + definition.BeginSeconds * 1000));
            Objects = new(arena, this, script);
        }
        _stats = arena.Actors.Where(a => a.Info.Summon is null).ToDictionary(a => a.Id, _ => new int[21]);
        _flags = (flags ?? []).Select(f => new Flag(f)).ToArray(); _portals = (portals ?? []).Select(p => new Portal(p)).ToArray();
        if (_flags.Select(f => f.Definition.Index).Distinct().Count() != _flags.Length || _flags.Any(f => f.Definition.CaptureMs < 0 || f.Definition.Score <= 0 || f.Camp is < 0 or > 2)) throw new ArgumentException("Cấu hình cờ không hợp lệ.");
        if (_portals.Select(p => p.Definition.Index).Distinct().Count() != _portals.Length || _portals.Any(p => p.Definition.Destinations.Any(d => !_portals.Any(t => t.Definition.Index == d)))) throw new ArgumentException("Đích cổng không hợp lệ.");
    }
    public override bool InputAllowed(long now) => !Finished && !SimulationPaused && now >= IntroUntil;
    public override void Start(long now)
    {
        foreach (var actor in Arena.Actors.Where(a => a.Info.Summon is null))
            if (_rules.IntroMs > 0) foreach (int template in new[] { 50353, 336302, 4083 })
            {
                uint id = Arena.NewId(6); _intro.Add((actor.Id, id, template));
                // Khóa đầu trận là presentation độc lập, không đi qua miễn khống chế của tank.
                Arena.Emit(new BuffAddedFact(actor.Id, template, id, 1, actor.Id, _rules.IntroMs));
            }
        if (Objects is not null) Objectives = new(Arena, this, Arena.Map.Script!.Objectives ?? []);
        if (Objects is not null && Arena.Map.Id == 1) { Maya = new(Arena, this); _robots.AddRange(Arena.Actors.Where(a => a.Info.Robot?.Role == SourceRobotRole.Spider)); }
        if (_rules.Kind == SourcePkKind.Survival) { Survival = new(Arena, this, now); Objects!.SetAirDropAt(IntroUntil + 60000); }
        if (Objects is not null) foreach (var definition in Arena.Map.Script!.Winds ?? []) _winds.Add(Arena.AddMapWind(definition, Math.Max(_begin + definition.SpawnMs, IntroUntil)));
        if (_robots.Count > 0 || _waves.Count > 0) Arena.Schedule(IntroUntil + 200, new MapNpcTickEvent());
        Arena.Schedule(IntroUntil + (_rules.IntroMs == 0 ? 50 : 0), new MatchTickEvent());
        Arena.Schedule(IntroUntil, new MatchStartKitsEvent());
    }
    internal override void StartKits(long now)
    {
        foreach (var actor in Arena.Actors.ToArray()) if (actor.InRoom) actor.Kit.Spawn(now);
    }
    public override int? RespawnDelay(SourceActorState actor, long now)
    {
        if (Finished) return null;
        if (actor.Info.Objective?.Kind is SourceObjectiveKind.Totem or SourceObjectiveKind.Energy) return 30000;
        if (actor.Info.Objective?.Kind == SourceObjectiveKind.BombCart) return 10000;
        if (actor.Info.Robot?.Role == SourceRobotRole.Spider) return null;
        if (actor.Info.MapNpc is not null || actor.Info.Robot?.Base == true) return null;
        if (actor.Info.Robot is not null) return 30000;
        if (actor.Info.Summon is not null) return 2000;
        if (_rules.Kind == SourcePkKind.Survival) return null;
        return _rules.Kind is SourcePkKind.Base or SourcePkKind.Escort ? Math.Min(30000, 5000 + (int)((now - _begin) / 120000) * 5000) : 5000;
    }
    public override void HealthCommitted(SourceActorState victim, SourceDecimal before, ActorLife? credit, long now)
    {
        if (Finished) return;
        if (_rules.Kind == SourcePkKind.Base && victim.Info.MapNpc is { } mapNpc && (mapNpc.Base || mapNpc.Type == 4) && victim.Camp is 1 or 2 && credit.HasValue)
        {
            var attacker = Arena.Actor(credit.Value.ObjectId); var owner = attacker is null ? null : _stats.ContainsKey(attacker.Id) ? attacker : Arena.Actor(attacker.Info.Summon?.Owner ?? 0);
            var actual = SourceDecimal.Max(0, before - victim.Hp);
            if (attacker?.Life == credit && attacker.Camp != victim.Camp && owner is not null && owner.Camp == attacker.Camp && _stats.ContainsKey(owner.Id) && actual > 0) { _structures[owner.Id] = _structures.GetValueOrDefault(owner.Id) + actual; _stats[owner.Id][7] = checked((int)_structures[owner.Id].RoundEvenInt64()); }
        }
        if (!_stats.TryGetValue(victim.Id, out var taken)) return;
        var loss = SourceDecimal.Max(0, before - victim.Hp); if (loss <= 0) return;
        int amount = checked((int)loss.RoundEvenInt64()); taken[13] += amount;
        var source = credit.HasValue ? Arena.Actor(credit.Value.ObjectId) : null;
        if (source is null || source.Life != credit || source.Camp == victim.Camp || !_stats.TryGetValue(source.Id, out var dealt)) return;
        dealt[6] += amount;
        if (!_contributors.TryGetValue(victim.Id, out var records)) _contributors[victim.Id] = records = [];
        records[source.Id] = (source.Life, victim.Generation, now);
    }
    public override void Died(SourceActorState victim, ActorLife? credit, long now)
    {
        bool totem = victim.Info.Objective?.Kind is SourceObjectiveKind.Totem or SourceObjectiveKind.Energy || victim.Info.Robot is { Base: false, Role: not SourceRobotRole.Spider };
        if (Finished || victim.Info.Summon is not null && !totem) return;
        _stats.TryGetValue(victim.Id, out var stats);
        if (stats is null && !totem) return;
        int camp = 3 - victim.Camp; if (camp is not (1 or 2)) return;
        var killer = credit.HasValue ? Arena.Actor(credit.Value.ObjectId) : null; if (killer?.Life != credit) killer = null;
        if (_rules.Kind == SourcePkKind.Elimination) _scores[camp]++;
        if (stats is not null) stats[0]++;
        if (killer?.Camp == camp && _stats.TryGetValue(killer.Id, out var kills)) { if (!totem) kills[1]++; kills[2]++; }
        if (victim.Info.Robot?.Role == SourceRobotRole.Chief) Maya!.ChiefDied(victim, now);
        int deadStreak = _streaks.GetValueOrDefault(victim.Id); _streaks.Remove(victim.Id);
        var assists = new List<int>();
        if (!totem && _contributors.Remove(victim.Id, out var records)) foreach (var (id, hit) in records)
        {
            var a = Arena.Actor(id);
            if (killer?.Info.MapNpc?.Explosion is null && a is not null && a != killer && a.Camp == camp && a.Life == hit.Attacker && victim.Generation == hit.VictimGeneration && now - hit.At <= 5000) { assists.Add(id); _stats[id][3]++; }
        }
        int multi = 0, streak = 0; bool first = false;
        if (!totem && killer is not null && _stats.ContainsKey(killer.Id))
        {
            streak = _streaks[killer.Id] = _streaks.GetValueOrDefault(killer.Id) + 1;
            var old = _multi.GetValueOrDefault(killer.Id); multi = now - old.At <= 8000 ? old.Count + 1 : 1; _multi[killer.Id] = (multi, now);
            first = !_firstBlood; _firstBlood = true;
        }
        _multi.Remove(victim.Id);
        if (killer?.Camp == camp)
        {
            int skill = Arena.CurrentFlight?.Path.Template ?? (killer.Info.Robot is not null ? killer.Info.Robot.Base ? 1000165 : killer.Info.Robot.Role == SourceRobotRole.Chief ? 1000041 : killer.Info.Robot.Role == SourceRobotRole.Spider ? 1000062 : 1000006 : killer.Info.Objective?.Kind == SourceObjectiveKind.Electric ? 1000114 : killer.Info.MapNpc?.Type == 4 ? Arena.Data.Row("NpcTemplate_table", ("nTemplateId", killer.Info.MapNpc.Template)).Int("nPropsId") : Arena.Data.Row("TankBaseTemplate_table", ("nTankId", killer.Info.TankId)).Int("nBullet"));
            Arena.Emit(new MatchKillFact(killer.Id, victim.Id, skill, victim.PositionAt(now), Math.Min(255, multi), Math.Min(255, streak), Math.Min(255, deadStreak), first, Array.AsReadOnly(assists.Order().ToArray())));
        }
        foreach (var fact in ScoreSnapshot()) Arena.Emit(fact);
        if (_rules.Kind == SourcePkKind.Elimination && Math.Max(_scores[1], _scores[2]) >= 25) Finish(now);
    }
    internal void AddObjectivePoint(int camp, long now)
    {
        if (Finished || camp is not (1 or 2)) return; _scores[camp]++;
        foreach (var fact in ScoreSnapshot()) Arena.Emit(fact);
        if (_scores[camp] >= 25) Finish(now);
    }
    private IEnumerable<SourceBattleFact> ScoreSnapshot()
    {
        if (_rules.Kind is not (SourcePkKind.Base or SourcePkKind.Escort)) yield return new MatchScoreFact(_rules.Kind, _scores[1], _scores[2]);
        if (Survival is not null) yield return new MatchAliveFact(Rows.Count(r => r.Camp == 1 && Arena.Actor(r.Actor)!.Alive), Rows.Count(r => r.Camp == 2 && Arena.Actor(r.Actor)!.Alive));
        yield return new MatchStatsFact(Rows);
    }
    public override IReadOnlyList<SourceBattleFact> Snapshot(long now)
    {
        var rows = ScoreSnapshot().ToList();
        if (now < IntroUntil) rows.AddRange(_intro.Select(b => (SourceBattleFact)new BuffAddedFact(b.Owner, b.Template, b.Instance, 1, b.Owner, checked((int)(IntroUntil - now)))));
        if (_flags.Length > 0) rows.Add(Flags(now)); if (_portals.Length > 0) rows.Add(Portals());
        if (Survival is not null) rows.AddRange(Survival.Snapshot(now));
        if (Result is not null) rows.Add(Result); return rows.AsReadOnly();
    }
    public override void Tick(long now)
    {
        if (Finished || SimulationPaused) return;
        if (now >= IntroUntil) { foreach (var (owner, id, _) in _intro) Arena.Emit(new BuffRemovedFact(owner, id)); _intro.Clear(); Objects?.Tick(now); ApplyMapBonuses(now); Objects?.AirDrops(now); TickBaseWaves(now); Survival?.Hazards(now); TickPortals(now); Maya?.Tick(now); foreach (var wind in _winds) ((SourceWindKit)wind.Kit).Tick(now); TickFlags(now); Objectives?.Tick(now); }
        if (!Finished && now >= Deadline)
        { if (_rules.Kind == SourcePkKind.Base) Objects!.FinishBase(Deadline); else if (_rules.Kind == SourcePkKind.Escort) FinishEscort(Deadline); else if (_rules.Kind is SourcePkKind.Elimination or SourcePkKind.Capture) Finish(Deadline); }
        if (!Finished) Arena.Schedule(Math.Min(now + 50, Math.Max(now + 1, Deadline)), new MatchTickEvent());
    }
    public override void AfterEvents(long now) => Survival?.CheckRound(now);
    internal void AddQuestPoints(int camp, int value, long now) { _scores[camp] += value; }
    internal void PublishQuestScore(long now) { foreach (var f in ScoreSnapshot()) Arena.Emit(f); if (Math.Max(_scores[1], _scores[2]) >= 25) Finish(now); }
    internal void RoundPoint(int camp) { if (camp > 0) _scores[camp]++; }
    internal void RebuildSurvivalRound(long now)
    {
        _begin = now; IntroUntil = now + 3000; _deadline = IntroUntil + 150000; _intro.Clear(); _contributors.Clear(); _streaks.Clear(); _multi.Clear(); _exits.Clear();
        foreach (var portal in _portals) { portal.State = portal.Definition.State; portal.ReadyAt = 0; }
        Objects = new(Arena, this, Arena.Map.Script!); Survival!.NewRound(now);
        foreach (var actor in Arena.Actors.Where(a => a.Info.Summon is null)) foreach (int template in new[] { 50353, 336302, 4083 }) { uint id = Arena.NewId(6); _intro.Add((actor.Id, id, template)); }
        Objects.SetAirDropAt(IntroUntil + 60000); Arena.Schedule(IntroUntil, new MatchTickEvent()); Arena.Schedule(IntroUntil, new MatchStartKitsEvent());
    }
    internal void FinishEscort(long now)
    {
        var carts = Arena.Actors.Where(a => a.Kit is SourceBombCartKit).ToDictionary(a => a.Camp, a => ((SourceBombCartKit)a.Kit).Progress(now)); Finish(now, SourceDecimal.Parse(carts[1].ToString(System.Globalization.CultureInfo.InvariantCulture)), SourceDecimal.Parse(carts[2].ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }
    private void TickBaseWaves(long now)
    {
        for (int i = 0; i < _waves.Count; i++)
        {
            var wave = _waves[i]; if (now < wave.Due) continue; var robot = Arena.AddMapRobot(wave.Definition); _robots.Add(robot); Arena.Emit(robot.Kit.NpcSnapshot(now)!); _waves[i] = (wave.Definition, wave.Due + wave.Definition.IntervalSeconds * 1000);
        }
    }
    internal void TickNpcs(long now)
    {
        if (Finished) return;
        foreach (var actor in _robots.ToArray()) { if (actor.Alive) ((SourceRobotKit)actor.Kit).Tick(now, _navigation, _npcRandom); if (Finished) break; }
        if (!Finished) Arena.Schedule(now + 50, new MapNpcTickEvent());
    }
    private void ApplyMapBonuses(long now)
    {
        if (Objects is null || Arena.Map.Id is not (1 or 4 or 12 or 14 or 17 or 21 or 34 or 35 or 36 or 50 or 70 or 169 or 170)) return;
        foreach (var actor in Arena.Actors.Where(a => a.Info.Summon is null && a.Alive)) ApplyActorMapBonuses(actor, now);
    }
    internal void ApplyActorMapBonuses(SourceActorState actor, long now)
    {
        if (Objects is null || actor.Info.Summon is not null || !actor.Alive || Arena.Map.Id is not (1 or 4 or 12 or 14 or 17 or 21 or 34 or 35 or 36 or 50 or 70 or 169 or 170)) return;
        foreach (int buff in new[] { 10400231, 10400232, 10400233 }) if (!actor.HasBuff(buff, now)) actor.Buff(buff, now, duration: -1, stacks: 1);
    }
    private MatchFlagsFact Flags(long now) => new(Array.AsReadOnly(_flags.Select(f => new SourceFlagView(f.Definition.Index, f.Camp, f.Definition.Locked, f.CaptureCamp == 0 ? 0 : (f.CaptureCamp == 1 ? -1 : 1) * (int)Math.Min(f.Definition.CaptureMs / 1000, Math.Max(0, (now - f.CaptureStarted) / 1000)))).ToArray()));
    private void TickFlags(long now)
    {
        if (_flags.Length == 0) return;
        var tanks = Arena.Actors.Where(a => a.Info.Summon is null && a.Alive && a.Camp is 1 or 2 && !a.Untargetable && !a.Stasis && !Arena.Controls.Types(a.ControlState(), now).Contains(26)).ToArray();
        bool changed = false;
        foreach (var f in _flags)
        {
            int Count(int c) => tanks.Count(a => a.Camp == c && SourceBattleMap.Distance(a.PositionAt(now), f.Definition.Position) <= 60);
            int a = Count(1), b = Count(2), lead = a > b ? 1 : b > a ? 2 : 0;
            if (f.Definition.Locked != 0 || lead == 0 || lead == f.Camp) { f.CaptureCamp = 0; f.CaptureStarted = 0; }
            else if (lead != f.CaptureCamp) { f.CaptureCamp = lead; f.CaptureStarted = now; }
            else if (now - f.CaptureStarted >= f.Definition.CaptureMs) { f.Camp = lead; f.CaptureCamp = 0; f.CaptureStarted = 0; f.ScoreDue = now + 3000; }
            var state = new SourceFlagView(f.Definition.Index, f.Camp, f.Definition.Locked, f.CaptureCamp == 0 ? 0 : (f.CaptureCamp == 1 ? -1 : 1) * (int)Math.Min(f.Definition.CaptureMs / 1000, Math.Max(0, (now - f.CaptureStarted) / 1000)));
            if (state != f.Last) { f.Last = state; changed = true; }
        }
        if (changed) Arena.Emit(Flags(now));
        bool twice = _flags.Length == 3 && _flags.Select(f => f.Camp).Distinct().Count() == 1 && _flags[0].Camp != 0;
        foreach (var f in _flags) if (f.Camp != 0 && f.ScoreDue != 0 && now >= f.ScoreDue)
        {
            int gain = Math.Min(f.Definition.Score * (twice ? 2 : 1), 1000 - _scores[f.Camp]); _scores[f.Camp] += gain; f.ScoreDue = now + 3000;
            Arena.Emit(new MatchFlagScoreFact(f.Definition.Index, f.Camp, gain));
        }
        if (Math.Max(_scores[1], _scores[2]) >= 1000) Finish(now);
    }
    private MatchPortalsFact Portals() => new(Array.AsReadOnly(_portals.OrderBy(p => p.Definition.Index).Select(p => (p.Definition.Index, p.State)).ToArray()));
    private void TickPortals(long now)
    {
        bool changed = false; var moved = new HashSet<int>();
        if (Arena.Map.Id == 40) foreach (var actor in Arena.Actors)
        {
            var exit = _portals.SingleOrDefault(p => p.Definition.Index == _exits.GetValueOrDefault(actor.Id));
            if (exit is not null && SourceBattleMap.Distance(actor.PositionAt(now), exit.Definition.Position) > exit.Definition.Radius) _exits.Remove(actor.Id);
        }
        foreach (var p in _portals)
        {
            var def = p.Definition; if (def.Destinations.Count == 0) continue;
            if (p.State == 2 && now >= p.ReadyAt) { p.State = 1; changed = true; }
            if (p.State != 1) continue;
            foreach (var actor in Arena.Actors.OrderBy(a => a.Id))
            {
                if (moved.Contains(actor.Id) || actor.Info.Summon is not null || !actor.Alive || actor.Untargetable || _exits.ContainsKey(actor.Id) || actor.Blocked("move", now) || actor.Kit.CastLocked || actor.ForcedUntil > now) continue;
                var pos = actor.PositionAt(now); if (SourceBattleMap.Distance(pos, def.Position) > def.Radius || Arena.Map.WallContact(pos, def.Position) is not null || SourceGeometry.RectangleContact(pos, def.Position, Arena.WaterRectangles(now)) is not null) continue;
                var center = _portals.Single(t => t.Definition.Index == def.Destinations[0]).Definition.Position;
                var occupied = Arena.Actors.Where(a => a != actor && a.Alive && !a.Untargetable).Select(a => a.PositionAt(now)).ToArray();
                var candidates = from x in Enumerable.Range(-3, 7) from y in Enumerable.Range(-3, 7) where x * x + y * y <= 9 select new MapPoint(center.X + 24 * x, center.Y + 24 * y);
                var land = candidates.OrderBy(q => SourceBattleMap.Distance(center, q)).ThenBy(q => q.X).ThenBy(q => q.Y).Where(q => Arena.Map.Clamp(q) == q && Arena.Map.WallContact(q, q, 35.999) is null && Arena.Map.WallContact(center, q) is null && SourceGeometry.RectangleContact(q, q, Arena.WaterRectangles(now), 35.999) is null && occupied.All(o => SourceBattleMap.Distance(q, o) >= 72)).Cast<MapPoint?>().FirstOrDefault();
                if (!land.HasValue) continue;
                actor.StopAt(land.Value, now); if (Arena.Map.Id == 40) _exits[actor.Id] = def.Destinations[0]; _portalJumps[actor.Id] = now; moved.Add(actor.Id); p.State = 2; p.ReadyAt = now + def.CooldownMs; changed = true; break;
            }
        }
        if (changed) Arena.Emit(Portals());
    }
    public void Finish(long now, SourceDecimal? camp1 = null, SourceDecimal? camp2 = null)
    {
        if (Finished) return;
        if (_rules.Kind is SourcePkKind.Base or SourcePkKind.Escort && (!camp1.HasValue || !camp2.HasValue)) throw new InvalidOperationException("Thiếu kết quả mục tiêu riêng của map.");
        _finished = true; var a = camp1 ?? _scores[1]; var b = camp2 ?? _scores[2]; int winner = a > b ? 1 : b > a ? 2 : 0;
        long Account(int? id) => id.HasValue ? Arena.Actor(id.Value)!.Info.AccountId : 0;
        int? Best(int index) => _stats.Where(p => p.Value[index] > 0).OrderByDescending(p => p.Value[index]).ThenByDescending(p => p.Value[6]).ThenBy(p => p.Key).Select(p => (int?)p.Key).FirstOrDefault();
        var winners = Rows.Where(r => r.Camp == winner).ToArray();
        // So sánh tỷ lệ bằng tích chéo để giữ đúng thứ hạng khi bằng điểm.
        var mvp = winners.OrderByDescending(r => r, Comparer<SourceScoreRow>.Create((x, y) => { long ratio = (long)(x.Stats[1] + x.Stats[3]) * Math.Max(1, y.Stats[0]) - (long)(y.Stats[1] + y.Stats[3]) * Math.Max(1, x.Stats[0]); return ratio != 0 ? ratio.CompareTo(0) : x.Stats[6] != y.Stats[6] ? x.Stats[6].CompareTo(y.Stats[6]) : y.Actor.CompareTo(x.Actor); })).FirstOrDefault();
        int? destroyer = _structures.Where(p => p.Value > 0).OrderByDescending(p => p.Value).ThenByDescending(p => _stats[p.Key][6]).ThenBy(p => p.Key).Select(p => (int?)p.Key).FirstOrDefault();
        Result = new(_rules.Kind, _rules.MapId, (int)(_rules.Kind == SourcePkKind.Survival ? Math.Max(0, (now - Survival!.MatchStarted) / 1000) : Math.Max(0, Math.Min(_rules.Seconds, (now - _begin) / 1000))), winner, _scores[1], _scores[2], Rows, Account(Best(1)), Account(Best(3)), mvp?.Account ?? 0, Account(destroyer));
        Arena.Freeze(now); Arena.Emit(Result);
    }
}
