namespace BangBang.Domain;

public readonly record struct ActorLife(int ObjectId, int Generation);
public readonly record struct SourceMotion(MapPoint Start, MapPoint Destination, long Begin, long End, int Kind = 0)
{
    public MapPoint PositionAt(long now)
    {
        double f = Math.Clamp((double)(now - Begin) / Math.Max(1, End - Begin), 0, 1);
        var p = SourceGeometry.PointAt(Start, Destination, f);
        return new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven));
    }
    public static SourceMotion Create(MapPoint start, MapPoint end, double speed, long now, int kind = 0)
    {
        if (speed <= 0 || !double.IsFinite(speed)) throw new ArgumentOutOfRangeException(nameof(speed));
        long duration = Math.Max(1, checked((long)Math.Round(SourceBattleMap.Distance(start, end) * 1000 / speed, MidpointRounding.ToEven)));
        return new(start, end, now, checked(now + duration), kind);
    }
}

/// <summary>Source heap order is (due,eventSerial), object IDs retain kind in top six bits.
/// The owner passes explicit event time; never sample wall clock inside simulation.</summary>
public sealed class SourceTimeline<T>
{
    private readonly PriorityQueue<T, (long Due, long Order)> _events = new();
    private int _serial;
    private long _order;
    public int Count => _events.Count;
    public int ObjectSerial => _serial;
    public IEnumerable<T> PendingValues => _events.UnorderedItems.Select(item => item.Element);
    public SourceTimeline(int serial = 0)
    { if (serial is < 0 or >= (1 << 26)) throw new ArgumentOutOfRangeException(nameof(serial)); _serial = serial; }
    public uint NewId(int kind)
    {
        if (kind is < 0 or > 63) throw new ArgumentOutOfRangeException(nameof(kind));
        if (_serial == (1 << 26) - 1) throw new InvalidOperationException("Trận đã hết dải mã đối tượng; không được tái sử dụng mã cũ.");
        return ((uint)kind << 26) | checked((uint)++_serial);
    }
    public long Schedule(long due, T value)
    { SourceCombatMath.Milliseconds(due); long order = checked(++_order); _events.Enqueue(value, (due, order)); return order; }
    public bool TryDequeue(long now, out T value, out long due)
    {
        if (_events.TryPeek(out _, out var priority) && priority.Due <= now)
        { due = priority.Due; value = _events.Dequeue(); return true; }
        value = default!; due = 0; return false;
    }
    public bool HasDueAt(long now) => _events.TryPeek(out _, out var p) && p.Due <= now;
    public void RemoveWhere(Predicate<T> predicate)
    {
        var keep = _events.UnorderedItems.Where(item => !predicate(item.Element)).ToArray();
        _events.Clear(); foreach (var item in keep) _events.Enqueue(item.Element, item.Priority);
    }
}
public sealed record ActiveSourceBuff(int Template, int Instance, int Caster, long Started, long End, int Stacks, int Version);
public sealed record SourceBuffChange(ActiveSourceBuff Current, ActiveSourceBuff? Replaced, bool Reused);

/// <summary>Runtime instances only. Does not invent activation/damage from a BuffTemplate row.</summary>
public sealed class SourceBuffLedger
{
    private readonly Dictionary<int, ActiveSourceBuff> _active = [];
    private readonly Dictionary<int, int> _versions = [];
    private readonly Dictionary<int, int> _casters = [];
    public IReadOnlyList<ActiveSourceBuff> Active(long now) => _active.Values.Where(b => b.End > now).ToArray();
    public IReadOnlyList<ActiveSourceBuff> All() => _active.Values.ToArray();
    public ActiveSourceBuff? Get(int template, long now) => _active.TryGetValue(template, out var b) && b.End > now ? b : null;
    public ActiveSourceBuff? GetRaw(int template) => _active.GetValueOrDefault(template);
    public int Version(int template) => _versions.GetValueOrDefault(template);
    public int LastCaster(int template) => _casters.GetValueOrDefault(template);
    public SourceBuffChange Attach(int template, int caster, long now, int duration, int maximumStacks, int allocatedInstance, int? stacks = null, bool refresh = false)
    {
        if (maximumStacks < 1 || allocatedInstance <= 0) throw new ArgumentOutOfRangeException(nameof(maximumStacks));
        var old = _active.GetValueOrDefault(template); var live = Get(template, now);
        int count = stacks.HasValue ? Math.Max(1, Math.Min(maximumStacks, stacks.Value)) : live is null ? 1 : Math.Min(template == 327113 ? 6 : maximumStacks, live.Stacks + 1);
        bool reuse = refresh && live is not null && live.Caster == caster && live.Stacks == count;
        int version = checked(Version(template) + 1); _versions[template] = version; _casters[template] = caster;
        var current = new ActiveSourceBuff(template, reuse ? live!.Instance : allocatedInstance, caster, now, duration >= 0 ? checked(now + duration) : long.MaxValue, count, version);
        _active[template] = current; return new(current, old, reuse);
    }
    public ActiveSourceBuff? Remove(int template, bool expired = false, int? expectedInstance = null)
    {
        var old = _active.GetValueOrDefault(template);
        if (expectedInstance.HasValue && old?.Instance != expectedInstance.Value) return null;
        if (!expired) _versions[template] = checked(Version(template) + 1);
        _active.Remove(template); return old;
    }
    public void ClearOnDeath()
    { _active.Clear(); /* Source retains version history, so same-life callbacks cannot attach to a replacement instance. */ }
}
