namespace BangBang.Domain;

public abstract record SourcePveMissionChange;
public sealed record SourcePveSpawnChange(int Point, int Template) : SourcePveMissionChange;
public sealed record SourcePveRemoveChange(int Instance) : SourcePveMissionChange;
public sealed record SourcePveLifeChange(int Lives) : SourcePveMissionChange;
public sealed record SourcePveFinishChange(bool Won, int Seconds, int Lives) : SourcePveMissionChange;

/// <summary>State machine nhiệm vụ map201 từ pve_rules.py. Adapter actor/AI/native/thưởng phải triển khai riêng.</summary>
public sealed class SourcePveAmbushMission
{
    private readonly SourcePveDefinition _map;
    private readonly List<(int Point, int Template, long Due)> _pending = [];
    private readonly List<SourcePveMissionChange> _changes = [];
    public long IntroUntil { get; }
    public long Deadline { get; }
    public bool Triggered { get; private set; }
    public string Stage { get; private set; } = "ambush";
    public int Lives { get; private set; } = 3;
    public int Deaths { get; private set; }
    public int Kills { get; private set; }
    public bool Finished { get; private set; }
    public bool Won { get; private set; }
    public int ElapsedSeconds { get; private set; }
    public IReadOnlyList<(int Point, int Template, long Due)> Pending => _pending.AsReadOnly();
    public SourcePveAmbushMission(SourcePveDefinition map, long created)
    {
        if (created < 0 || map.AmbushArea is null || new[] { 6, 10, 12, 27 }.Any(p => map.Spawns.Count(r => r.Point == p) != 1))
            throw new ArgumentException("Thiếu định nghĩa nhiệm vụ map201.");
        _map = map; IntroUntil = checked(created + 3000); Deadline = checked(IntroUntil + 900000);
    }
    public SourceDecimal DamageTotal(SourcePveBalance balance)
    {
        if (balance.Request.LayoutId != 201) throw new ArgumentException("Cân bằng nhiệm vụ map201 không khớp.");
        SourceDecimal total = 0;
        foreach (int t in new[] { 1109, 1102, 1115, 1102, 1115, 1120 }) total += balance.Health(t);
        return total;
    }
    /// <summary>Dùng chung cho vùng phục kích và callback phá vật thể; gọi lại không spawn thêm.</summary>
    public void Ambush()
    {
        if (Triggered || Finished) return; Triggered = true; _changes.Add(new SourcePveSpawnChange(27, 1109));
    }
    public void Tick(long now, MapPoint playerPosition, bool playerAlive, bool stasis)
    {
        if (Finished) return;
        var r = _map.AmbushArea!.Value;
        if (playerAlive && !stasis && !Triggered && playerPosition.X >= r.Left && playerPosition.X <= r.Right &&
            playerPosition.Y >= r.Top && playerPosition.Y <= r.Bottom) Ambush();
        foreach (var spawn in _pending.Where(p => now >= p.Due)) _changes.Add(new SourcePveSpawnChange(spawn.Point, spawn.Template));
        _pending.RemoveAll(p => now >= p.Due);
    }
    public void NpcDied(int point, int template, long now)
    {
        if (Finished) return; Kills++;
        if (template == 1120) { Finish(now, true); return; }
        if (point != 27 || Stage != "ambush") return;
        Stage = "boss";
        foreach (int instance in new[] { 22, 23, 24 }) _changes.Add(new SourcePveRemoveChange(instance));
        foreach (int p in new[] { 10, 12 })
        {
            _pending.Add((p, 1102, checked(now + 1000))); _pending.Add((p, 1115, checked(now + 2000)));
        }
        _pending.Add((6, 1120, checked(now + 5000)));
    }
    public void PlayerDied(long now)
    {
        if (Finished) return; Deaths++; Lives--; _changes.Add(new SourcePveLifeChange(Lives));
        if (Lives == 0) Finish(now, false);
    }
    public void Timeout(long now)
    {
        if (now < Deadline) return; Finish(Deadline, false);
    }
    private void Finish(long now, bool won)
    {
        if (Finished) return; Finished = true; Won = won;
        ElapsedSeconds = checked((int)Math.Max(0, (now - IntroUntil) / 1000));
        _changes.Add(new SourcePveFinishChange(won, ElapsedSeconds, Lives));
    }
    public IReadOnlyList<SourcePveMissionChange> Drain()
    { var changes = _changes.ToArray(); _changes.Clear(); return Array.AsReadOnly(changes); }
}
