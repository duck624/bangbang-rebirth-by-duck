namespace BangBang.Domain;

/// <summary>Lịch spawn và lệnh phase chương2–9. Chỉ port schedule/scripts/stage/stop;
/// không thay controller mục tiêu, AI, vật thể hay điều kiện thắng riêng của từng màn.</summary>
public sealed class SourcePveChapterWaves
{
    private readonly SourcePveDefinition _definition;
    private readonly Action<int> _removeObject;
    private readonly Action<int, IReadOnlyList<int>> _retireEmitters;
    private readonly List<int> _active = [];
    private readonly SortedSet<int> _stopped = [];
    private readonly HashSet<int> _spawnedLoops = [];
    private readonly List<int> _zoneIndexes = [];
    private readonly List<int> _disabledZones = [];
    private readonly List<int> _deferredBoss = [];
    private readonly List<SourcePveSpawnTicket> _pending = [];
    public int MapId { get; }
    public int Chapter { get; }
    public int Stage { get; private set; }
    public int EscortsDone { get; private set; }
    public IReadOnlyList<int> Active => _active.AsReadOnly();
    public IReadOnlyList<int> Stopped => _stopped.ToArray();
    public IReadOnlyList<int> DisabledZones => _disabledZones.AsReadOnly();
    public IReadOnlyList<int> DeferredBoss => _deferredBoss.AsReadOnly();
    public IReadOnlyList<SourcePveSpawnTicket> Pending => _pending.AsReadOnly();
    public SourcePveChapterWaves(int requestedMap, SourcePveDefinition definition, Action<int> removeObject,
        Action<int, IReadOnlyList<int>> retireEmitters)
    {
        var r = SourcePveCatalog.Resolve(requestedMap);
        if (r.Stage.Chapter < 2) throw new ArgumentException("Chương một có planner riêng.");
        ArgumentNullException.ThrowIfNull(removeObject); ArgumentNullException.ThrowIfNull(retireEmitters);
        MapId = r.LayoutId; Chapter = r.Stage.Chapter; _definition = definition;
        _removeObject = removeObject; _retireEmitters = retireEmitters;
    }
    public void SetEscortCount(int count)
    { if (count < 0) throw new ArgumentException("Số lượt hộ tống không hợp lệ."); EscortsDone = count; }
    public void RememberZone(int index)
    {
        if (index < 0 || index >= _definition.Zones.Count) throw new ArgumentException("Vùng kích hoạt không tồn tại.");
        if (!_zoneIndexes.Contains(index)) _zoneIndexes.Add(index);
    }
    private bool HasNumberedStages => MapId is 401 or 402 or 403 or 404 or 405 or 406 or 701 or 702 or 703 or 501 or 502 or 503 or 601 or 602 or 603;
    private bool Decor(int t) => Chapter switch
    {
        2 => t is 409 or 414 or 415 or 416 or 440 or 612 or 613,
        3 => t is 1409 or 1414 or 1416 or 1440 or 353 or 342,
        4 => t is 1350 or 1351 or 1353 or 2612 or 2613 or 2673 or 2676,
        5 => t is 517 or 518 or 519 or 520 or 522 or 524 or 525 or 526 or 527 or 567 or 578,
        6 => t is 717 or 718 or 719 or 720 or 721 or 3110112 or 3110113,
        7 => t is 3130210 or 3130211 or 3130108,
        _ => t is 3150209 or 3150210 or 3160112 or 3160113 or 3160115 or 3160116
    };
    public void Schedule(int rule, long now, bool triggered = false)
    {
        if (rule < 0 || rule >= _definition.Spawns.Count) throw new ArgumentException("Quy tắc spawn không tồn tại.");
        var r = _definition.Spawns[rule];
        if (MapId == 703 && r.Point == 105) return;
        if (MapId == 31402 && r.Templates.Contains(3140209) && EscortsDone < 2)
        { if (!_deferredBoss.Contains(rule)) _deferredBoss.Add(rule); return; }
        if (_active.Contains(rule) || Chapter >= 4 && _stopped.Contains(rule)) return;
        _active.Add(rule);
        for (int n = 0; n < r.Templates.Count; n++)
        {
            int template = r.Templates[n];
            bool skip = Chapter switch { 2 => template is 416 or 440, 3 => template is 1416 or 1440, 4 => template == 2613, 5 => template == 578, _ => false };
            if (skip) continue;
            int delay = Chapter >= 6 || Chapter == 5 && MapId >= 504 || Chapter == 3 && triggered && MapId == 406 && r.DelaySeconds < -1
                ? Math.Abs(r.DelaySeconds) : Math.Max(0, r.DelaySeconds);
            bool decor = Chapter <= 6 && Decor(template);
            _pending.Add(new(rule, template, decor ? 0 : r.Repeat, !decor && r.Repeat < 0,
                checked(now + ((long)delay + (long)n * Math.Max(1, r.IntervalSeconds)) * 1000)));
        }
    }
    public void StopPoint(int point)
    {
        var ids = _definition.Spawns.Where(r => r.Point == point).Select(r => r.Index).ToHashSet();
        if (Chapter >= 4) _stopped.UnionWith(ids);
        _active.RemoveAll(ids.Contains); _pending.RemoveAll(s => ids.Contains(s.Rule));
    }
    public void Commands(IReadOnlyList<SourcePveCommand> commands, long now)
    {
        foreach (var c in commands)
        {
            if (c.Kind == 3 && Chapter == 5)
            { if (!_disabledZones.Contains(c.Argument)) _disabledZones.Add(c.Argument); }
            else if (c.Kind == 4) _removeObject(c.Argument);
            else if (c.Kind == 5)
            {
                StopPoint(c.Argument);
                if (Chapter == 6) _retireEmitters(c.Argument, new[] { 719, 720, 721, 3110112 });
            }
            else if (c.Kind == 7)
            {
                foreach (var r in _definition.Spawns.Where(r => r.Point == c.Argument && r.DelaySeconds < 0))
                {
                    if (Chapter == 3 && r.Camp == 1 && r.Templates.Contains(1432)) continue;
                    bool stageRestricted = Chapter is 2 or 5 or 6 || Chapter is 3 or 4 && HasNumberedStages;
                    if (stageRestricted && r.Wave != 0 && r.Wave != Stage) continue;
                    Schedule(r.Index, now, triggered: Chapter == 3);
                }
            }
        }
    }
    public void BeginStage(int wave, long now)
    {
        if (Chapter >= 7 || wave < 0) throw new ArgumentException("Chương này không có lệnh stage đánh số.");
        int old = Stage; Stage = wave;
        if (Chapter == 2)
        {
            var loops = _pending.Where(s => s.Loop).Select(s => s.Rule).Concat(_spawnedLoops).ToHashSet();
            _active.RemoveAll(loops.Contains); _pending.RemoveAll(s => loops.Contains(s.Rule));
        }
        if (Chapter is 3 or 4)
            foreach (var r in _definition.Spawns.Where(r => old != 0 && r.Wave == old && r.Repeat < 0)) StopPoint(r.Point);
        foreach (var r in _definition.Spawns)
        {
            if (Chapter is 5 or 6 && old != 0 && r.Wave == old && r.Repeat < 0) StopPoint(r.Point);
            if (r.Wave == wave && r.DelaySeconds >= 0) Schedule(r.Index, now);
        }
        foreach (var r in _definition.Waves.Where(r => r.Number == wave)) Commands(r.Commands, now);
        if (Chapter is 5 or 6)
            foreach (int index in _zoneIndexes)
            {
                var zone = _definition.Zones[index];
                if (Chapter == 6 || !_disabledZones.Contains(zone.Id)) Commands(zone.Commands, now);
            }
    }
    public IReadOnlyList<SourcePveSpawnTicket> TakeDue(long now)
    {
        var due = _pending.Where(s => s.Due <= now).ToArray(); _pending.RemoveAll(s => s.Due <= now);
        foreach (var s in due.Where(s => s.Loop)) _spawnedLoops.Add(s.Rule);
        return Array.AsReadOnly(due);
    }
}
