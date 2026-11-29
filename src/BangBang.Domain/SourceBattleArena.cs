namespace BangBang.Domain;

/// <summary>Pure source simulation with explicit tank and match controllers.
/// A map without its own accepted controller cannot run under fallback trial rules.</summary>
public sealed class SourceBattleArena
{
    private static readonly (int X, int Y)[] MoveDirs = [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (0, 0)];
    private static readonly HashSet<int> BasicSpeedAttr = [23];
    private static readonly HashSet<int> SkillSpeedAttr = [37];
    private readonly List<SourceActorState> _tickActors = [];
    private readonly SourceTimeline<SourceBattleEvent> _timeline = new();
    private readonly List<BattleFactEnvelope> _facts = [];
    private readonly Dictionary<uint, SourceFlight> _flights = [];
    private readonly Dictionary<uint, ObjectAddedFact> _objects = [];
    public IReadOnlyDictionary<uint, ObjectAddedFact> Objects => _objects;
    public SourceBattleMap Map { get; private set; }
    public SourceCombatData Data { get; }
    public double MapTurretProjectileSpeedMultiplier { get; }
    internal bool Pve201 { get; }
    public SourceControlRules Controls { get; }
    private readonly List<SourceActorState> _actors;
    private readonly Dictionary<int, SourceActorState> _byId;
    public IReadOnlyList<SourceActorState> Actors { get; }
    public long Now { get; private set; }
    public SourceMatchController? Match { get; }
    public bool InputAllowed => Match?.InputAllowed(Now) ?? true;
    private readonly SourceMapDefinition _definition;
    private readonly SourceActorInfo[] _initialActors;
    private readonly Func<SourceActorState, SourceBattleKit> _kitFactory;
    public Func<double> Random { get; }
    internal int ForcedBasicActor { get; set; }
    internal SourceFlight? CurrentFlight { get; private set; }
    internal ActorLife? DamageContext { get; private set; }
    internal string? DamageContextKey { get; private set; }
    private long _damageEventSerial;
    internal IReadOnlySet<string> LiveAttackKeys => _flights.Values.Select(f => f.AttackKey).ToHashSet();
    public SourceBattleArena(SourceBattleMap map, SourceCombatData data, IReadOnlyList<SourceActorInfo> infos, long now,
        Func<SourceActorState, SourceBattleKit> script, Func<double> random, Func<SourceBattleArena, SourceMatchController>? match = null, double mapTurretProjectileSpeedMultiplier = 1)
        : this(map, data, infos, now, script, random, match, mapTurretProjectileSpeedMultiplier, null) { }
    /// <summary>Explicit single-human factory; no fake opponent or relaxed public PvP constructor.</summary>
    public static SourceBattleArena CreatePve201(SourceBattleMap map, SourceCombatData data, SourceActorInfo human, long now,
        Func<SourceActorState, SourceBattleKit> script, Func<double> random, SourcePveBalance balance, SourcePveGradingProfile grading)
    {
        if (now < 0 || map.Id != 201 || human.ObjectId != 1 || !human.Human || human.Camp != 1 || human.AccountId <= 0 ||
            human.Summon is not null || human.PveNpc is not null || human.MapNpc is not null)
            throw new ArgumentException("Trận phụ bản phải có đúng người chơi solo hợp lệ.");
        return new(map, data, [human], now, script, random, null, 1, new(balance, grading));
    }
    private SourceBattleArena(SourceBattleMap map, SourceCombatData data, IReadOnlyList<SourceActorInfo> infos, long now,
        Func<SourceActorState, SourceBattleKit> script, Func<double> random, Func<SourceBattleArena, SourceMatchController>? match,
        double mapTurretProjectileSpeedMultiplier, SourcePve201Setup? pve)
    {
        if (map.Id != 101 && match is null && pve is null) throw new UnresolvedFormulaException("Bộ điều khiển PK/PvE của map này chưa được chuyển; không dùng luật map thử thay thế.");
        if (infos.Count < (pve is null ? 2 : 1) || infos.Select(a => a.ObjectId).Distinct().Count() != infos.Count || infos.Select(a => a.AccountId).Distinct().Count() != infos.Count)
            throw new ArgumentException("Danh sách tank trong trận không hợp lệ.");
        if (!double.IsFinite(mapTurretProjectileSpeedMultiplier) || mapTurretProjectileSpeedMultiplier <= 0)
            throw new ArgumentOutOfRangeException(nameof(mapTurretProjectileSpeedMultiplier));
        MapTurretProjectileSpeedMultiplier = mapTurretProjectileSpeedMultiplier;
        _definition = map.Definition; _initialActors = infos.ToArray(); _kitFactory = script;
        Map = map; Data = data; Controls = new(data); Now = now; Random = random; Pve201 = pve is not null;
        _actors = infos.Select(info => new SourceActorState(this, info)).ToList(); Actors = _actors.AsReadOnly(); _byId = _actors.ToDictionary(a => a.Id);
        foreach (var actor in Actors) actor.Kit = script(actor) ?? throw new UnresolvedFormulaException("Tank chưa có bộ xử lý skill.");
        Match = pve is null ? match?.Invoke(this) : new SourcePve201Controller(this, pve);
        if (Match is null) foreach (var actor in Actors) actor.Kit.Spawn(now);
        else Match.Start(now);
    }
    internal void ResetRound(long now)
    {
        var present = _actors.Where(a => a.Info.Summon is null).ToDictionary(a => a.Id, a => a.InRoom);
        _timeline.RemoveWhere(_ => true); _flights.Clear(); _objects.Clear(); _actors.Clear(); _byId.Clear(); Map = new(_definition); Now = now; ForcedBasicActor = 0; DamageContext = null; DamageContextKey = null; CurrentFlight = null;
        foreach (var info in _initialActors) { var a = new SourceActorState(this, info) { InRoom = present.GetValueOrDefault(info.ObjectId, true) }; a.Kit = _kitFactory(a); AddActor(a); }
        ((SourcePkController)Match!).RebuildSurvivalRound(now);
    }
    public SourceActorState? Actor(int id) => _byId.GetValueOrDefault(id);
    private void AddActor(SourceActorState actor)
    { if (!_byId.TryAdd(actor.Id, actor)) throw new InvalidOperationException("Trùng ID tank/NPC trong trận."); _actors.Add(actor); }
    internal SourceActorState AddMapNpc(SourceMapNpc definition, Func<SourceActorState, SourceBattleKit> factory)
    {
        var row = Data.Row("NpcTemplate_table", ("nTemplateId", definition.Template));
        var stats = new Dictionary<string, SourceDecimal> { { "iHp", definition.Hp }, { "iArmor", SourceDecimal.Parse(row.Text("iBdArmor") is "" ? "0" : row.Text("iBdArmor")) }, { "iEgArmor", 0 }, { "iAttack", 0 }, { "iEgAtk", 0 }, { "iCentesis", 0 }, { "iEgCtsis", 0 }, { "iSpeed", 0 }, { "iMp", 0 }, { "iFireInterv", 0 } };
        if (definition.Type == 4) { stats["iAttack"] = SourceDecimal.Parse(row.Text("iAttack")); stats["iEgAtk"] = SourceDecimal.Parse(row.Text("iEgAtk")); stats["iFireInterv"] = row.Int("nInterval"); }
        bool ordinary = SourceMapObjectKit.Ordinary(definition);
        var info = new SourceActorInfo((3 << 26) | definition.Instance, 0, "", 10000019, 1, ordinary ? 0 : definition.Camp, definition.Position, Human: false, Summon: new(definition.Template, 0, stats), MapNpc: definition);
        var actor = new SourceActorState(this, info); actor.Kit = factory(actor); AddActor(actor); return actor;
    }
    internal SourceActorState AddMapRobot(SourceRobotDefinition definition)
    {
        var stats = new Dictionary<string, SourceDecimal> { ["iHp"] = definition.Base ? 2598 : 1800, ["iAttack"] = SourceDecimal.Parse(definition.Base ? "730.8" : "187.2"), ["iEgAtk"] = SourceDecimal.Parse(definition.Base ? "730.8" : "187.2"), ["iArmor"] = definition.Base ? 191 : 100, ["iEgArmor"] = definition.Base ? 191 : 200, ["iCentesis"] = 0, ["iEgCtsis"] = 0, ["iSpeed"] = definition.Base ? 90 : 60, ["iFireInterv"] = definition.Base ? 2400 : 2250, ["nFireRange"] = definition.Base ? 650 : 480, ["iMp"] = 0 };
        void Set(string hp, string attack, int armor, int energyArmor, int speed, int interval, int range) { stats["iHp"] = SourceDecimal.Parse(hp); stats["iAttack"] = stats["iEgAtk"] = SourceDecimal.Parse(attack); stats["iArmor"] = armor; stats["iEgArmor"] = energyArmor; stats["iSpeed"] = speed; stats["iFireInterv"] = interval; stats["nFireRange"] = range; }
        if (definition.Role == SourceRobotRole.Chief) Set("1494", "301.6", 225, 225, 90, 4000, 480);
        if (definition.Role == SourceRobotRole.Mascot) Set("5000", "135", 25, 25, 60, 10000, 216);
        if (definition.Role == SourceRobotRole.Spider) Set("138.4", "306", 226, 113, 140, 1000, 100);
        var info = new SourceActorInfo((int)NewId(5), 0, "", 10000019, 1, definition.Camp, definition.Position, Human: false, Summon: new(definition.Template, 0, stats), Robot: definition);
        var actor = new SourceActorState(this, info); actor.Kit = new SourceRobotKit(actor, definition); if (definition.Role == SourceRobotRole.Spider) actor.SetSummonHealth(0); AddActor(actor); return actor;
    }
    internal SourceActorState AddMapWind(SourceWindDefinition definition, long spawnAt)
    {
        var stats = Data.TankStats(10000019, 1).Where(p => p.Key is "iHp" or "iAttack" or "iEgAtk" or "iArmor" or "iEgArmor" or "iCentesis" or "iEgCtsis" or "iSpeed" or "iFireInterv" or "iMp").ToDictionary(p => p.Key, p => SourceDecimal.Parse(p.Value));
        stats["iHp"] = 1; stats["iSpeed"] = 100; stats["iMp"] = 0;
        var info = new SourceActorInfo((int)NewId(5), 0, "", 10000019, 1, 0, definition.Position, Human: false, Summon: new(definition.Template, 0, stats), Wind: definition);
        var actor = new SourceActorState(this, info); actor.Kit = new SourceWindKit(actor, definition, spawnAt); actor.SetSummonHealth(0); AddActor(actor); return actor;
    }
    internal void AddStaticObject(ObjectAddedFact fact) { if (!_objects.TryAdd(fact.Id, fact)) throw new InvalidOperationException("Trùng ID vật thể bản đồ."); }

    internal SourceActorState AddObjective(SourceObjectiveDefinition definition, Func<SourceActorState, SourceBattleKit> factory)
    {
        var stats = Data.TankStats(10000019, 1, 0).Where(p => p.Key is "iHp" or "iAttack" or "iEgAtk" or "iArmor" or "iEgArmor" or "iCentesis" or "iEgCtsis" or "iSpeed" or "iFireInterv" or "iMp").ToDictionary(p => p.Key, p => SourceDecimal.Parse(p.Value));
        if (definition.Kind is SourceObjectiveKind.Totem or SourceObjectiveKind.Energy)
        {
            var npc = Data.Row("AINpcTemplate_table", ("nTemplateId", definition.Template)); var arms = Data.Row("AINpcArmsTemplate_table", ("nTemplateId", npc.Int("nArmsId"))); var level = Data.Row("AINpcLevelTemplate_table", ("nLevelId", npc.Int("nLevelId")));
            stats["iHp"] = SourceDecimal.Parse(level.Text("iHp")) * SourceDecimal.Parse(arms.Text("fHpCoef")); stats["iArmor"] = SourceDecimal.Parse(level.Text("iBdArmor")); stats["iEgArmor"] = SourceDecimal.Parse(level.Text("iEgArmor"));
            foreach (string key in new[] { "iAttack", "iEgAtk", "iCentesis", "iEgCtsis" }) stats[key] = 0;
        }
        else stats["iHp"] = 1;
        if (definition.Kind == SourceObjectiveKind.BombCart) { stats["iHp"] = 7500; stats["iArmor"] = stats["iEgArmor"] = 113; stats["iAttack"] = stats["iEgAtk"] = stats["iCentesis"] = stats["iEgCtsis"] = 0; }
        stats["iSpeed"] = definition.Kind == SourceObjectiveKind.BombCart ? 20 : 0; stats["iMp"] = 0;
        var info = new SourceActorInfo((int)NewId(5), 0, "", 10000019, 1, definition.Camp, definition.Position, Human: false, Summon: new(definition.Template, 0, stats), Objective: definition);
        var actor = new SourceActorState(this, info); actor.Kit = factory(actor); AddActor(actor); return actor;
    }
    internal SourceActorState AddHuluTurret(SourceActorState owner, MapPoint pos, long now)
    {
        var stats = new[] { "iHp", "iAttack", "iEgAtk", "iArmor", "iEgArmor", "iCentesis", "iEgCtsis", "iSpeed", "iFireInterv", "iMp" }.ToDictionary(k => k, owner.BaseStat);
        foreach (string key in new[] { "iAttack", "iEgAtk", "iArmor", "iEgArmor", "iCentesis", "iEgCtsis" }) stats[key] = owner.Stat(key, now);
        stats["iHp"] = owner.MaxHp * SourceDecimal.Parse(".5"); stats["iSpeed"] = 0; stats["iFireInterv"] = 1000;
        var info = new SourceActorInfo((int)NewId(5), owner.Info.AccountId, "Hồ Lô", owner.Info.TankId, owner.Info.TankLevel, owner.Camp, pos, Human: false, Summon: new(20017, owner.Id, stats, owner.BorrowExecution?.Serial ?? 0));
        var actor = new SourceActorState(this, info); actor.Kit = new HuluTurretSourceKit(actor); AddActor(actor); Emit(SummonView(actor)); actor.Kit.Spawn(now); return actor;
    }
    internal SourceActorState AddJokerClone(SourceActorState owner, MapPoint pos, long now)
    {
        var stats = new[] { "iHp", "iAttack", "iEgAtk", "iArmor", "iEgArmor", "iCentesis", "iEgCtsis", "iSpeed", "iFireInterv", "iMp" }.ToDictionary(k => k, owner.BaseStat);
        foreach (string key in new[] { "iAttack", "iEgAtk", "iArmor", "iEgArmor", "iCentesis", "iEgCtsis" }) stats[key] = owner.Stat(key, now);
        stats["iHp"] = owner.MaxHp;
        var info = new SourceActorInfo((int)NewId(5), owner.Info.AccountId, "Joker", owner.Info.TankId, owner.Info.TankLevel, owner.Camp, pos, Human: false, Summon: new(451401, owner.Id, stats, owner.BorrowExecution?.Serial ?? 0));
        var actor = new SourceActorState(this, info); actor.Kit = new JokerCloneSourceKit(actor, owner.Life); AddActor(actor); Emit(SummonView(actor)); actor.Kit.Spawn(now); return actor;
    }
    internal SourceActorState AddMinionTurret(SourceActorState owner, MapPoint pos, long now)
    {
        var stats = new[] { "iHp", "iAttack", "iEgAtk", "iArmor", "iEgArmor", "iCentesis", "iEgCtsis", "iSpeed", "iFireInterv", "iMp" }.ToDictionary(k => k, owner.BaseStat);
        foreach (string key in new[] { "iAttack", "iEgAtk", "iArmor", "iEgArmor", "iCentesis", "iEgCtsis" }) stats[key] = owner.Stat(key, now);
        stats["iHp"] = owner.MaxHp * SourceDecimal.Parse(".6"); stats["iSpeed"] = 0; stats["iFireInterv"] = 1000;
        var info = new SourceActorInfo((int)NewId(5), owner.Info.AccountId, "Minion", owner.Info.TankId, owner.Info.TankLevel, owner.Camp, pos, Human: false, Summon: new(20006, owner.Id, stats, owner.BorrowExecution?.Serial ?? 0));
        var actor = new SourceActorState(this, info); actor.Kit = new MinionTurretSourceKit(actor, owner.Life); AddActor(actor); Emit(SummonView(actor)); actor.Kit.Spawn(now); return actor;
    }
    internal SourceActorState AddScriptedSummon(SourceActorState owner, MapPoint pos, int template, IReadOnlyDictionary<string, SourceDecimal> stats, Func<SourceActorState, SourceBattleKit> factory, long now)
    {
        var info = new SourceActorInfo((int)NewId(5), owner.Info.AccountId, owner.Info.Name, owner.Info.TankId, owner.Info.TankLevel, owner.Camp, pos, Human: false, Summon: new(template, owner.Id, stats, owner.BorrowExecution?.Serial ?? 0));
        var actor = new SourceActorState(this, info); actor.Kit = factory(actor); AddActor(actor); Emit(SummonView(actor)); actor.Kit.Spawn(now); return actor;
    }
    internal ObjectAddedFact SummonView(SourceActorState actor) => actor.Kit.NpcSnapshot(Now) ?? new((uint)actor.Id, actor.Info.Summon!.Owner, actor.Info.Summon.Template, actor.PositionAt(Now), actor.Camp,
        Hp: (int)actor.Hp.CeilingInt64(), MaxHp: (int)actor.MaxHp.CeilingInt64(), Shield: (int)actor.Shields.Where(s => s.ExpiresMs > Now).Aggregate((SourceDecimal)0, (sum, s) => sum + s.Remaining).CeilingInt64());
    internal bool RetireSummon(SourceActorState actor)
    {
        if (_flights.Values.Any(f => f.Owner == actor || f.Path.Target?.ObjectId == actor.Id)) return false;
        // Retain tombstones while delayed typed event payloads still refer to them, as in the source.
        bool Refers(object? value, HashSet<object> seen)
        {
            if (value is null) return false; if (value is int i) return i == actor.Id; if (value is uint u) return u == (uint)actor.Id;
            if (value is ActorLife life) return life.ObjectId == actor.Id; if (value is string || value is SourceDecimal || value is MapPoint) return false;
            if (value is SourceActorState state) return state.Id == actor.Id;
            if (!value.GetType().IsValueType && !seen.Add(value)) return false; if (seen.Count > 2048) return true;
            if (value is System.Runtime.CompilerServices.ITuple tuple) { for (int n = 0; n < tuple.Length; n++) if (Refers(tuple[n], seen)) return true; return false; }
            if (value.GetType().IsGenericType && value.GetType().GetGenericTypeDefinition() == typeof(KeyValuePair<,>)) return Refers(value.GetType().GetProperty("Key")!.GetValue(value), seen) || Refers(value.GetType().GetProperty("Value")!.GetValue(value), seen);
            if (value is System.Collections.IEnumerable list) { foreach (var item in list) if (Refers(item, seen)) return true; return false; }
            if (value.GetType().Namespace != "BangBang.Domain") return false;
            return value.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).Any(f => Refers(f.GetValue(value), seen));
        }
        if (_timeline.PendingValues.Any(e => Refers(e, new(ReferenceEqualityComparer.Instance)))) return false;
        _actors.Remove(actor); _byId.Remove(actor.Id); return true;
    }
    public bool Observable(SourceActorState observer, SourceActorState target, long now)
    {
        if (!observer.Alive || !target.Alive || target.Camp == observer.Camp || target.Untargetable) return false;
        var types = Controls.Types(target.ControlState(), now); if (types.Contains(26) && !types.Contains(32)) return false;
        return SourceBattleMap.Distance(observer.PositionAt(now), target.PositionAt(now)) <= (Map.Id == 40 ? 600 : 960) &&
            Map.WallContact(observer.PositionAt(now), target.PositionAt(now)) is null && SourceMayaController.Visible(this, observer, target, now);
    }
    public bool TeamVisible(SourceActorState observer, SourceActorState target, long now) =>
        Actors.Any(scout => scout.Alive && scout.Camp == observer.Camp && scout.Info.Summon is null && Observable(scout,target,now));
    internal IReadOnlyList<SourceFlight> Flights => _flights.Values.ToArray();
    internal void PerformNpcCast(SourceActorState actor, Action cast)
    {
        var previous = DamageContext; var key = DamageContextKey;
        DamageContext = actor.Life; DamageContextKey = $"{actor.Id}:{actor.Generation}:0:{NewId(2)}";
        try { cast(); } finally { DamageContext = previous; DamageContextKey = key; }
    }
    internal void PerformPveNpcCast(SourceActorState actor, Action cast)
    {
        var previous = DamageContext; var key = DamageContextKey;
        DamageContext = actor.Life; DamageContextKey = $"pve:{actor.Id}:{actor.Generation}:{++_damageEventSerial}";
        try { cast(); } finally { DamageContext = previous; DamageContextKey = key; }
    }
    internal SourceActorState AddPveNpc201(SourcePveBalance balance, int template, int point, MapPoint position)
    {
        if (Map.Id != 201) throw new UnresolvedFormulaException("NPC201 không được spawn ở map khác.");
        var info = SourcePveNpc201Kit.CreateInfo(Data, balance, (int)NewId(5), template, point, position);
        var actor = new SourceActorState(this, info); actor.Kit = new SourcePveNpc201Kit(actor, balance);
        AddActor(actor); Emit(actor.Kit.NpcSnapshot(Now)!); return actor;
    }
    public uint NewId(int kind) => _timeline.NewId(kind);
    public void Schedule(long due, SourceBattleEvent value)
    { if (value is KitTickEvent e && e.Payload is not BorrowedSourceEvent && Actor(e.Owner)?.BorrowExecution is { } borrow) value = e with { Payload = new BorrowedSourceEvent(borrow, e.Payload, borrow.Pen, borrow.Multiplier) }; _timeline.Schedule(due, value); }
    public void Emit(SourceBattleFact fact, int? only = null, int? exclude = null)
    { if (fact is CooldownFact c && Actor(c.Owner)?.BorrowExecution is { } borrow) { borrow.CooldownFacts.Add(new(c, only, exclude)); return; } _facts.Add(new(fact, only, exclude)); }
    internal bool HasBorrowEvents(SourceBorrowSession session) => _timeline.PendingValues.Any(v => v is KitTickEvent { Payload: BorrowedSourceEvent b } && b.Session == session) || _flights.Values.Any(f => f.BorrowSession == session);
    internal int FactCount => _facts.Count;
    public IReadOnlyList<BattleFactEnvelope> Drain()
    { var result = _facts.ToArray(); _facts.Clear(); return result; }
    /// <summary>Read-only presentation recovery, following battle_persistence.py's existing object/flight snapshots.
    /// Re-sending these identities never schedules another projectile or executes a skill.</summary>
    public IReadOnlyList<BattleFactEnvelope> PresentationSnapshot()
    {
        var result = _objects.Values.Select(o => new BattleFactEnvelope(o)).ToList();
        result.AddRange(Actors.Where(a => a.Alive && a.Info.Summon is not null).Select(a => new BattleFactEnvelope(SummonView(a))));
        foreach (var flight in _flights.Values.Where(f => f.Path.Finish > Now))
        {
            var path = flight.Path;
            var position = path.Target.HasValue ? path.Position : SourceGeometry.PointAt(path.Start, path.Destination,
                Math.Clamp((double)(Now - path.Begin) / (path.Finish - path.Begin), 0, 1));
            result.Add(new(new ProjectileFact(flight.Id, flight.Owner.Id, path.Template, position, path.Destination, path.Speed)));
        }
        foreach (var actor in Actors.Where(a => a.InRoom)) result.AddRange(actor.Kit.Presentation(Now));
        if (Match is not null) result.AddRange(Match.Snapshot(Now).Select(f => new BattleFactEnvelope(f)));
        return result;
    }
    internal void Freeze(long now)
    {
        foreach (var actor in Actors) { actor.Position = actor.PositionAt(now); actor.Motion = null; }
        _timeline.RemoveWhere(_ => true);
        _flights.Clear();
    }
    public void Advance(long now)
    {
        if (now < Now) throw new ArgumentException("Đồng hồ trận không thể chạy lùi.");
        if (Match?.Finished == true) return;
        if (Match is SourcePkController paused && paused.Survival?.Waiting == true) { Now = now; paused.Survival.Transition(now); return; }
        if (Match is not null) now = Math.Min(now, Match.Deadline);
        while (Match?.Finished != true && _timeline.TryDequeue(now, out var value, out long due))
        {
            Now = due;
            switch (value)
            {
                case MatchTickEvent: Match?.Tick(due); break;
                case MapNpcTickEvent: if (Match is SourcePkController npcMode) npcMode.TickNpcs(due); break;
                case MatchStartKitsEvent: Match?.StartKits(due); break;
                case UnbuffEvent e:
                    { var a = Actor(e.Target); if (a?.Buffs.GetRaw(e.Template) is { } b && b.Instance == e.Instance && b.End <= due) a.RemoveBuff(e.Template, due, true, e.Instance); break; }
                case RespawnEvent e: Actor(e.Life.ObjectId)?.Respawn(e.Life, due); break;
                case ProjectileTickEvent e: TickFlight(e.Id, due); break;
                case SourceMapAmmoEvent e: LaunchMapAmmo(e.Flight, due); break;
                case KitTickEvent e:
                    DamageContext = Actor(e.Owner)?.Life; DamageContextKey = $"event:{e.Owner}:{++_damageEventSerial}";
                    try { Actor(e.Owner)?.Kit.Event(e.Payload, due); } finally { DamageContext = null; DamageContextKey = null; }
                    break;
            }
            if (!_timeline.HasDueAt(due)) { Match?.AfterEvents(due); if (Match?.SimulationPaused == true) return; }
        }
        if (Match?.Finished == true) return;
        Now = now;
        _tickActors.Clear();
        _tickActors.AddRange(_actors);
        for (int i = 0; i < _tickActors.Count; i++)
        {
            var actor = _tickActors[i];
            actor.NoelBox?.Hold(now); actor.ExpireStatLoans(now); actor.Kit.Update(now); actor.SyncSpeed(now); actor.Regenerate(now);
        }
        Match?.AfterEvents(now);
        Match?.AfterFrame(now);
    }
    public IReadOnlyList<MapRectangle> WaterRectangles(long now)
    {
        List<MapRectangle>? list = null;
        for (int i = 0; i < _actors.Count; i++)
        {
            var rects = _actors[i].Kit.WaterRectangles(now);
            if (rects.Count == 0) continue;
            list ??= new List<MapRectangle>(rects.Count);
            for (int j = 0; j < rects.Count; j++) list.Add(rects[j]);
        }
        return list is null ? Array.Empty<MapRectangle>() : list;
    }
    public MapPoint ClipMotion(MapPoint start, MapPoint destination)
    {
        var dest = Map.ClipMotion(start, destination); var water = WaterRectangles(Now); var hit = SourceGeometry.RectangleContact(start, dest, water, 35.999);
        if (hit.HasValue) { var p = SourceGeometry.PointAt(start, dest, Math.Max(0, hit.Value - .0001)); dest = new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven)); }
        return Map.ClearLanding(Map.Clamp(start), dest, water);
    }
    internal MapPoint? FreePosition(MapPoint pos, long now, IReadOnlyList<MapRectangle>? extra = null, IReadOnlyList<MapPoint>? occupied = null)
    {
        pos = Map.Clamp(pos); var rects = WaterRectangles(now).Concat(extra ?? []).ToArray(); var candidates = new HashSet<MapPoint> { pos };
        foreach (var r in rects) { candidates.Add(new(Math.Round(r.Left - 36), pos.Y)); candidates.Add(new(Math.Round(r.Right + 36), pos.Y)); candidates.Add(new(pos.X, Math.Round(r.Top - 36))); candidates.Add(new(pos.X, Math.Round(r.Bottom + 36))); }
        return candidates.Where(p => Map.Clamp(p) == p && Map.InPlayableRegion(p) && SourceGeometry.RectangleContact(p, p, rects, 35.999) is null && Map.WallContact(p, p, 35.999) is null && (occupied ?? []).All(q => SourceBattleMap.Distance(p, q) >= 72)).OrderBy(p => SourceBattleMap.Distance(pos, p)).ThenBy(p => p.X).ThenBy(p => p.Y).Cast<MapPoint?>().FirstOrDefault();
    }
    public void Cast(int actor, int slot, MapPoint destination, int target, long now)
    {
        Advance(now); var a = Actor(actor) ?? throw new ArgumentException("Không tìm thấy tank.");
        if (!InputAllowed) return;
        if (!double.IsFinite(destination.X) || !double.IsFinite(destination.Y) || !Map.Inside(destination) && !a.Kit.AcceptsOutsideAim(slot, now) || !a.Alive || !a.InRoom) return;
        int before = FactCount; a.Kit.Cast(slot, a.PositionAt(now), destination, target, now);
        if (Match is not null && FactCount > before) a.SpawnSafeUntil = 0;
    }
    public void Move(int actor, MapPoint start, int direction, long now)
    {
        Advance(now); var a = Actor(actor) ?? throw new ArgumentException("Không tìm thấy tank.");
        if (!InputAllowed) return;
        if (direction is < 0 or > 8 || !Map.Inside(start) || a.Blocked("move", now) || a.Kit.WalkingLocked || a.Speed(now) <= 0) return;
        if (!Map.CanWalkTo(start)) { a.StopAt(a.PositionAt(now), now); return; }
        var d = MoveDirs[direction]; var dest = new MapPoint(start.X + 24 * d.X, start.Y + 24 * d.Y); var end = Map.WalkEnd(start, dest, WaterRectangles(now));
        if (end == dest)
        {
            a.Position = end; a.Motion = SourceMotion.Create(start, end, a.Speed(now), now);
            // Self predicts native grid walking; only other viewers receive a normal move.
            Emit(direction == 8 ? new PositionFact(a.Id, end) : new PositionFact(a.Id, start, a.Speed(now), 0, direction), exclude: a.Id);
            if (start != end) a.Kit.Moved(now);
        }
        else a.StopAt(Map.CanWalkTo(end) ? end : ClipMotion(start, end), now);
    }
    public SourceFlight? Shoot(SourceActorState owner, int template, MapPoint start, MapPoint dest, SourceDecimal raw, string school, bool basic = false,
        SourceActorState? target = null, SourceDecimal? power = null, bool reflected = false, bool throughWalls = false, bool fixedDestination = false,
        HashSet<ActorLife>? sharedHits = null, bool proc = false, double speedMultiplier = 1, SourceDecimal lifesteal = default, SourceDecimal? rangeMultiplier = null)
    {
        var row = Data.Row("SkillTemplate_table", ("nId", template));
        var bonus = Controls.AttributeBonus(owner.ControlState(), basic ? BasicSpeedAttr : SkillSpeedAttr, Now, owner.CrystalBonus(basic ? 23 : 37));
        var path = SourceProjectileRules.Launch(new(template, row.Int("iLifeTime"), row.Int("iFlyRange")), start, dest, Now, target?.Life,
            speedMultiplier: speedMultiplier, launchSpeedBonus: bonus, fixedDestination: fixedDestination, throughWalls: throughWalls, rangeMultiplier: rangeMultiplier);
        if (path is null) return null;
        uint id = NewId(2);
        uint action = id;
        if (!reflected && !proc)
        {
            if (owner.LastAttack is not { } previous || previous.Begin != Now || previous.Template != template) owner.LastAttack = (Now, template, id);
            action = owner.LastAttack!.Value.Id;
        }
        var flight = new SourceFlight(id, owner, path, raw, school, basic, power ?? owner.Stat("iEgAtk", Now))
        { KakashiPen = owner.BorrowExecution?.Pen ?? (owner.Kit is KakashiSourceKit k ? k.CastPen : null), BorrowMultiplier = owner.BorrowExecution?.Multiplier ?? 1, BorrowSession = owner.BorrowExecution, SourceLife = owner.BorrowExecution is { } borrow ? new ActorLife(owner.Id, borrow.Generation) : owner.Life, Reflected = reflected, Proc = proc, Lifesteal = lifesteal, AttackerAttack = owner.Stat("iAttack", Now), Hits = sharedHits ?? [], AttackKey = $"{owner.Id}:{owner.Generation}:{template}:{action}" };
        _flights.Add(id, flight); Emit(new ProjectileFact(id, owner.Id, template, start, path.Destination, path.Speed));
        Schedule(Now + Math.Min(20, path.Finish - path.Begin), new ProjectileTickEvent(id));
        EnhanceMapAmmo(flight, Now); return flight;
    }
    private void EnhanceMapAmmo(SourceFlight flight, long now)
    {
        var actor = flight.Owner;
        if (actor.MapAmmo is not { } ammo || !actor.Alive || actor.Info.Summon is not null || !flight.Basic || flight.Proc || flight.Reflected || flight.Path.Target.HasValue || flight.Hits.Count > 0) return;
        int template = Data.Row("TankBaseTemplate_table", ("nTankId", actor.Info.TankId)).Int("nBullet");
        if (flight.Path.Template != template || template == 386100) return;
        if (actor.Buffs.Active(now).Any(b => b.Template is not (203 or 204) && Data.Row("BuffTemplate_table", ("nBuffId", b.Template)).Int("nEffectType") is 24 or 25 or 52)) return;
        if (ammo.Attack == flight.AttackKey) return;
        actor.MapAmmo = (ammo.Template, ammo.Remaining - 1, flight.AttackKey);
        for (int i = 1; i <= 2; i++)
        {
            var path = flight.Path;
            if (ammo.Template == 105)
            {
                double angle = Math.Atan2(path.Destination.Y - path.Start.Y, path.Destination.X - path.Start.X) + (i == 1 ? -15 : 15) * Math.PI / 180;
                double length = SourceBattleMap.Distance(path.Start, path.Destination);
                path = path with { Destination = new(Math.Round(path.Start.X + length * Math.Cos(angle), MidpointRounding.ToEven), Math.Round(path.Start.Y + length * Math.Sin(angle), MidpointRounding.ToEven)) };
            }
            var extra = new SourceFlight(NewId(2), actor, path, flight.Raw, flight.School, flight.Basic, flight.Power) { SourceLife = actor.Life, AttackerAttack = flight.AttackerAttack, Reflected = flight.Reflected, Proc = flight.Proc, Lifesteal = flight.Lifesteal, AttackKey = flight.AttackKey, CriticalDisplay = flight.CriticalDisplay };
            if (ammo.Template == 105) LaunchMapAmmo(extra, now); else Schedule(now + i * 100, new SourceMapAmmoEvent(extra));
        }
        if (ammo.Remaining == 1) { actor.MapAmmo = null; actor.RemoveBuff(ammo.Template == 105 ? 203 : 204, now); }
    }
    private void LaunchMapAmmo(SourceFlight extra, long now)
    {
        var actor = extra.Owner; if (!actor.Alive || actor.Life != extra.SourceLife) return;
        var path = extra.Path; long duration = path.Finish - path.Begin; var start = actor.PositionAt(now);
        var dest = new MapPoint(start.X + path.Destination.X - path.Start.X, start.Y + path.Destination.Y - path.Start.Y);
        extra.Path = path with { Start = start, Position = start, Destination = dest, Begin = now, Previous = now, Finish = now + duration };
        _flights.Add(extra.Id, extra); Emit(new ProjectileFact(extra.Id, actor.Id, path.Template, start, dest, path.Speed)); Schedule(now + Math.Min(20, duration), new ProjectileTickEvent(extra.Id));
    }
    private void TickFlight(uint id, long now)
    {
        if (!_flights.TryGetValue(id, out var flight)) return;
        var previousContext = DamageContext; var previousKey = DamageContextKey; var previousFlight = CurrentFlight; CurrentFlight = flight; DamageContext = flight.SourceLife; DamageContextKey = flight.AttackKey;
        try
        {
            var p = flight.Path; var water = WaterRectangles(now); double? contact = null;
            if (water.Count > 0 && p.Template != 352501)
            {
                var target = p.Target.HasValue ? Actor(p.Target.Value.ObjectId) : null; var start = target is null ? SourceGeometry.PointAt(p.Start, p.Destination, (double)(p.Previous - p.Begin) / Math.Max(1, p.Finish - p.Begin)) : p.Position;
                var end = target is null ? SourceGeometry.PointAt(p.Start, p.Destination, Math.Min(1, (double)(now - p.Begin) / Math.Max(1, p.Finish - p.Begin))) : SourceGeometry.PointAt(start, target.PositionAt(now), Math.Min(1, p.Speed * (now - p.Previous) / 1000.0 / Math.Max(1, SourceBattleMap.Distance(start, target.PositionAt(now)))));
                contact = SourceGeometry.RectangleContact(start, end, water, p.Template == 386301 ? 96 : 0);
            }
            long due = contact.HasValue ? Math.Max(p.Previous, Math.Min(p.Finish - 1, p.Previous + (long)Math.Floor((now - p.Previous) * contact.Value))) : now;
            if (flight.BorrowSession is { } borrow) borrow.RunBound(() => TickFlightCore(flight, id, due), due, flight.KakashiPen ?? 0, flight.BorrowMultiplier); else TickFlightCore(flight, id, due);
            if (contact.HasValue) { _timeline.RemoveWhere(e => e is ProjectileTickEvent tick && tick.Id == id); if (_flights.ContainsKey(id)) EndFlight(id, false); }
        }
        finally { DamageContext = previousContext; DamageContextKey = previousKey; CurrentFlight = previousFlight; }
    }
    private void TickFlightCore(SourceFlight flight, uint id, long now)
    {
        if (flight.Owner.Kit.FlightStep(flight, now)) return;
        if (flight.Owner.Kit.VisualOnly(flight))
        {
            if (now < flight.Path.Finish) { Schedule(flight.Path.Finish, new ProjectileTickEvent(id)); return; }
            EndFlight(id, false); return;
        }
        var actors = Actors.Select(a => new SourceFlightActor(a.Life, a.Camp, a.Alive, a.PositionAt(flight.Path.Previous), a.PositionAt(now), flight.Owner.Kit.ProjectileTargetable(flight, a, now), a.Info.MapNpc?.Rectangle)).ToArray();
        bool piercing = flight.Owner.Kit.Piercing(flight);
        var trace = SourceProjectileRules.Trace(flight.Path, flight.Owner.Camp, now, actors, Map, flight.Hits, piercing);
        if (trace.TargetExpired) { EndFlight(id, false); return; }
        if (trace.AimChanged) Emit(new ProjectileAimFact(id, trace.Start, trace.Aim));
        foreach (var contact in trace.Contacts)
        {
            var target = Actor(contact.Target.ObjectId)!;
            if (target.Kit.AvoidProjectile(flight, now) || target.Kit.TryReflectProjectile(flight, now)) { EndFlight(id, false); return; }
            if (target.HasBuff(351401, now)) { target.Kit.Reflect(flight, now); EndFlight(id, false); return; }
            if (target.HasBuff(323401, now) || target.HasBuff(382121, now) || target.HasBuff(334212, now) || target.HasBuff(341401, now) || target.HasBuff(318402, now)) { EndFlight(id, false); return; }
            flight.Hits.Add(contact.Target); flight.Owner.Kit.Hit(flight, target, now);
            if (!piercing) { EndFlight(id, true); return; }
        }
        if (trace.Wall is not null || now >= flight.Path.Finish) { EndFlight(id, trace.Wall is not null); return; }
        flight.Path = SourceProjectileRules.Advance(flight.Path, trace, now); Schedule(Math.Min(now + 20, flight.Path.Finish), new ProjectileTickEvent(id));
    }
    internal bool HasFlight(uint id) => _flights.ContainsKey(id);
    internal void EndFlight(uint id, bool blown) { _flights.Remove(id); Emit(new ProjectileEndFact(id, blown)); }
    internal SourceFlight RegisterSourceFlight(SourceActorState owner, SourceProjectilePath path, SourceDecimal raw, string school, SourceDecimal power, bool basic = false)
    {
        uint id = NewId(2); var flight = new SourceFlight(id, owner, path, raw, school, basic, power) { BorrowSession = owner.BorrowExecution, KakashiPen = owner.BorrowExecution?.Pen, BorrowMultiplier = owner.BorrowExecution?.Multiplier ?? 1, SourceLife = owner.BorrowExecution is { } b ? new ActorLife(owner.Id, b.Generation) : owner.Life, AttackerAttack = owner.Stat("iAttack", Now) };
        _flights.Add(id, flight); Emit(new ProjectileFact(id, owner.Id, path.Template, path.Start, path.Destination, path.Speed));
        Schedule(Now + Math.Min(20, path.Finish - path.Begin), new ProjectileTickEvent(id)); return flight;
    }
    /// <summary>Teddy's source distance-speed flight uses its own travel duration, not a generic Skill life-time row.</summary>
    internal SourceFlight LaunchFlight(SourceActorState owner, int template, MapPoint start, MapPoint dest, double speedFactor, SourceDecimal raw, string school)
    {
        int speed = Math.Max(1, checked((int)Math.Round(SourceBattleMap.Distance(start, dest) * speedFactor, MidpointRounding.ToEven)));
        long duration = checked((long)Math.Round(1000 / speedFactor, MidpointRounding.ToEven));
        uint id = NewId(2); var path = new SourceProjectilePath(template, start, dest, Now, Now + duration, speed, Now, start);
        var flight = new SourceFlight(id, owner, path, raw, school, false, owner.Stat("iEgAtk", Now)) { BorrowSession = owner.BorrowExecution, KakashiPen = owner.BorrowExecution?.Pen, BorrowMultiplier = owner.BorrowExecution?.Multiplier ?? 1, SourceLife = owner.BorrowExecution is { } b ? new ActorLife(owner.Id, b.Generation) : owner.Life, AttackerAttack = owner.Stat("iAttack", Now) };
        _flights.Add(id, flight); Emit(new ProjectileFact(id, owner.Id, template, start, dest, speed)); Schedule(Now + 20, new ProjectileTickEvent(id)); return flight;
    }
    public uint AddObject(SourceActorState owner, int template, MapPoint position, bool alliesOnly = false)
    { uint id = NewId(4); var fact = new ObjectAddedFact(id, owner.Id, template, position, owner.Camp, alliesOnly); _objects.Add(id, fact); Emit(fact); return id; }
    internal uint AddUntargetedOrb(SourceActorState owner, int template, MapPoint position, params int[] buffs)
        => AddSourceObject(owner, template, position, 5, 10, buffs);
    internal uint AddSourceObject(SourceActorState owner, int template, MapPoint position, int kind, int hp, params int[] buffs)
    {
        uint id = NewId(kind); var fact = new ObjectAddedFact(id, owner.Id, template, position, owner.Camp, Hp: hp,
            Buffs: buffs.Select(t => new SourceObjectBuff(t, NewId(6))).ToArray()); _objects.Add(id, fact); Emit(fact); return id;
    }
    public void RemoveObject(uint id, bool destroyed = false) { if (_objects.Remove(id)) Emit(new ObjectRemovedFact(id, destroyed)); }
}
