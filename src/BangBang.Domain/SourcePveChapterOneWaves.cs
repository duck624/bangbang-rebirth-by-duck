namespace BangBang.Domain;

public sealed record SourcePveSpawnTicket(int Rule, int Template, int Remaining, bool Loop, long Due);

/// <summary>Lịch đợt quái chương một từ pve_chapter1.py, tách khỏi AI/packet/DB.
/// Có planner không đồng nghĩa một màn đã được mở chơi: controller nhiệm vụ và NPC vẫn cần nghiệm thu riêng.</summary>
public sealed class SourcePveChapterOneWaves
{
    private readonly SourcePveDefinition _definition;
    private readonly Action<int> _removeObject;
    private readonly List<int> _active = [];
    private readonly List<SourcePveSpawnTicket> _pending = [];
    private readonly HashSet<int> _zones = [];
    private bool _started;
    public int MapId { get; }
    public int Stage { get; private set; }
    public bool Bridge { get; private set; }
    public bool BossDead { get; private set; }
    public IReadOnlyList<int> Active => _active.AsReadOnly();
    public IReadOnlyList<SourcePveSpawnTicket> Pending => _pending.AsReadOnly();
    public IReadOnlySet<int> Zones => _zones.ToHashSet();
    public static IReadOnlyList<int> StageNumbers(int map) => Array.AsReadOnly(map switch
    {
        204 => new[] { 1, 2, 3, 5, 6, 7, 8 }, 205 => new[] { 1, 3, 4, 5 },
        203 => new[] { 1, 2, 3 }, 206 => new[] { 1, 2, 3, 4, 5 },
        _ => throw new ArgumentException("Planner đợt quái chỉ hỗ trợ bốn map chương một sau màn 201.")
    });
    private static bool Helper(int template) => template is 261 or 263 or 264;
    private static bool Hostage(int template) => template is 265 or 266;
    public SourcePveChapterOneWaves(int map, SourcePveDefinition definition, Action<int> removeObject)
    {
        _ = StageNumbers(map); ArgumentNullException.ThrowIfNull(removeObject);
        MapId = map; _definition = definition; _removeObject = removeObject;
    }
    public SourceDecimal DamageTotal(SourcePveBalance balance)
    {
        if (balance.Request.LayoutId != MapId) throw new ArgumentException("Cân bằng không khớp map của planner.");
        var stages = StageNumbers(MapId); SourceDecimal total = 0;
        foreach (var r in _definition.Spawns)
        {
            bool finite = stages.Contains(r.Wave) && r.Camp == 0 && r.Repeat >= 0 || MapId == 205 && r.Wave == 0;
            if (!finite) continue;
            foreach (int t in r.Templates) if (t != 255 && !Hostage(t)) total += balance.Health(t) * (r.Repeat + 1);
        }
        return total;
    }
    public void Start(long now)
    {
        if (_started) return; _started = true; BeginStage(1, now);
        foreach (var r in _definition.Spawns.Where(r => r.Wave == 0 && r.DelaySeconds >= 0)) Schedule(r, now);
    }
    public void BeginStage(int wave, long now)
    {
        if (!StageNumbers(MapId).Contains(wave)) throw new ArgumentException("Đợt quái không thuộc map nguồn.");
        Stage = wave;
        foreach (var r in _definition.Spawns.Where(r => r.Wave == wave))
            if (!(MapId == 205 && wave == 4)) Schedule(r, now);
        foreach (var r in _definition.Waves.Where(r => r.Number == wave)) Commands(r.Commands, now);
        if (MapId == 203 && wave == 3)
            foreach (var r in _definition.Spawns.Where(r => r.Point is 27 or 30)) Schedule(r, now, true, 0);
    }
    private void Schedule(SourcePveSpawn r, long now, bool loop = false, int? delay = null)
    {
        if (_active.Contains(r.Index)) return; _active.Add(r.Index);
        for (int n = 0; n < r.Templates.Count; n++)
        {
            int t = r.Templates[n]; if (t == 255) continue;
            int first = delay ?? Math.Max(0, r.DelaySeconds);
            _pending.Add(new(r.Index, t, r.Repeat, loop, checked(now + ((long)first + (long)n * Math.Max(1, r.IntervalSeconds)) * 1000)));
        }
    }
    public void Commands(IReadOnlyList<SourcePveCommand> commands, long now)
    {
        foreach (var c in commands)
        {
            if (c.Kind == 4) _removeObject(c.Argument);
            else if (c.Kind == 7)
            {
                foreach (var r in _definition.Spawns.Where(r => r.Point == c.Argument && r.Wave == 0 && r.DelaySeconds < 0))
                    Schedule(r, now, true, 0);
            }
            else if (c.Kind == 5) Stop(_definition.Spawns.Where(r => r.Point == c.Argument).Select(r => r.Index));
            // Như controller Python chương một: các loại thông báo khác không thay gameplay.
        }
    }
    private void Stop(IEnumerable<int> rules)
    {
        var ids = rules.ToHashSet(); _active.RemoveAll(ids.Contains); _pending.RemoveAll(s => ids.Contains(s.Rule));
    }
    public void EnterZone(int id, long now)
    {
        var z = _definition.Zones.SingleOrDefault(z => z.Id == id) ?? throw new ArgumentException("Vùng kích hoạt không tồn tại.");
        if (_zones.Add(id)) Commands(z.Commands, now);
    }
    public void ReleaseBridge(long now)
    {
        if (MapId != 205 || Stage != 4 || !_zones.Contains(1) || Bridge) return;
        Bridge = true; int n = 0;
        foreach (var r in _definition.Spawns.Where(r => r.Wave == 4)) Schedule(r, now, delay: 2 + n++ * 2);
    }
    public IReadOnlyList<SourcePveSpawnTicket> TakeDue(long now)
    {
        var due = _pending.Where(s => s.Due <= now).ToArray(); _pending.RemoveAll(s => s.Due <= now);
        return Array.AsReadOnly(due);
    }
    public void Died(SourcePveSpawnTicket life, long now)
    {
        var r = _definition.Spawns[life.Rule];
        if (Helper(life.Template) || _active.Contains(r.Index) && (life.Loop || life.Remaining > 0))
            _pending.Add(life with { Remaining = Math.Max(0, life.Remaining - 1),
                Due = checked(now + (Helper(life.Template) ? 3000L : (long)Math.Max(1, r.IntervalSeconds) * 1000)) });
        if (MapId == 203 && life.Template == 233 || MapId == 206 && life.Template == 226)
        {
            Stop(_definition.Spawns.Where(r => r.Wave == 0 && r.Camp == 0).Select(r => r.Index)); BossDead = true;
        }
    }
    /// <summary>Không tự kết luận thắng khi hết hàng đợi: map204/205/206 còn mục tiêu riêng.</summary>
    public bool HasPendingEnemies => _pending.Any(s => !Helper(s.Template) && !Hostage(s.Template));
}
