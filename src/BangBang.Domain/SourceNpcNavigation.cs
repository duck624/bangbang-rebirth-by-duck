namespace BangBang.Domain;

/// <summary>Legacy bot_ai.Navigation grid, tie order and4500-expansion budget; per-arena caches.</summary>
public sealed class SourceNpcNavigation(SourceBattleMap map)
{
    public static readonly (int X, int Y)[] Directions = [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];
    private static readonly (int X, int Y, double Cost)[] DirectionSteps =
    [
        (-1, -1, Math.Sqrt(2) * 24), (0, -1, 24), (1, -1, Math.Sqrt(2) * 24), (1, 0, 24),
        (1, 1, Math.Sqrt(2) * 24), (0, 1, 24), (-1, 1, Math.Sqrt(2) * 24), (-1, 0, 24)
    ];
    private static readonly double DiagDelta = Math.Sqrt(2) - 1;
    private readonly Dictionary<(MapPoint, MapPoint), bool> _clear = [];
    private readonly Dictionary<MapPoint, MapPoint?> _nearest = [];
    private readonly Dictionary<MapPoint, HashSet<MapPoint>> _components = [];
    private readonly Dictionary<MapPoint, (MapPoint Point, double Cost)[]> _neighbors = [];
    private readonly PriorityQueue<(MapPoint Point, double G), (double F, double G, double X, double Y)> _queue = new();
    private readonly Dictionary<MapPoint, double> _costs = [];
    private readonly Dictionary<MapPoint, MapPoint> _parents = [];
    private IReadOnlyList<MapRectangle> _walls = map.Walls;
    private static double Dist(MapPoint a, MapPoint b) => SourceBattleMap.Distance(a, b);
    private static MapPoint Centre(MapPoint p) => new(Math.Round((p.X - 12) / 24, MidpointRounding.ToEven) * 24 + 12, Math.Round((p.Y - 12) / 24, MidpointRounding.ToEven) * 24 + 12);
    private void Invalidate() { if (ReferenceEquals(_walls, map.Walls)) return; _walls = map.Walls; _clear.Clear(); _nearest.Clear(); _components.Clear(); _neighbors.Clear(); }
    public bool Clear(MapPoint a, MapPoint b)
    {
        Invalidate(); var key = (a, b); if (_clear.TryGetValue(key, out bool value)) return value;
        bool endpoint = map.Id is 14 or 19 or 70 && Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y)) <= 24 &&
            a.X == Math.Round(a.X) && a.Y == Math.Round(a.Y) && b.X == Math.Round(b.X) && b.Y == Math.Round(b.Y);
        value = endpoint ? map.CanWalkTo(a) && map.CanWalkTo(b) : map.CanWalkTo(a) && map.WalkEnd(a, b) == b;
        if (_clear.Count >= 60000) _clear.Clear(); _clear[key] = value; return value;
    }
    public MapPoint? Nearest(MapPoint pos)
    {
        Invalidate(); if (_nearest.TryGetValue(pos, out var v)) return v; var c = Centre(pos);
        MapPoint? best = null; double bestDist = double.PositiveInfinity;
        for (int x = -3; x <= 3; x++)
        {
            double px = c.X + x * 24;
            for (int y = -3; y <= 3; y++)
            {
                var p = new MapPoint(px, c.Y + y * 24);
                double d = Dist(pos, p);
                if (d < bestDist && Clear(p, p) && Clear(pos, p)) { best = p; bestDist = d; }
            }
        }
        v = best;
        if (_nearest.Count >= 2048) _nearest.Clear(); _nearest[pos] = v; return v;
    }
    private (MapPoint Point, double Cost)[] Neighbors(MapPoint p)
    {
        if (_neighbors.TryGetValue(p, out var cached)) return cached;
        var buf = new (MapPoint Point, double Cost)[8];
        int count = 0;
        for (int i = 0; i < DirectionSteps.Length; i++)
        {
            var (x, y, cost) = DirectionSteps[i];
            var q = new MapPoint(p.X + x * 24, p.Y + y * 24);
            if (Clear(p, q)) buf[count++] = (q, cost);
        }
        var result = count == 8 ? buf : count == 0 ? [] : buf[..count];
        if (_neighbors.Count >= 16384) _neighbors.Clear();
        _neighbors[p] = result;
        return result;
    }
    private HashSet<MapPoint> Reachable(MapPoint source)
    {
        if (_components.TryGetValue(source, out var component)) return component;
        var queue = new Queue<MapPoint>(); queue.Enqueue(source); var seen = new HashSet<MapPoint> { source };
        while (queue.TryDequeue(out var p))
        {
            var list = Neighbors(p);
            for (int i = 0; i < list.Length; i++) if (seen.Add(list[i].Point)) queue.Enqueue(list[i].Point);
        }
        foreach (var p in seen) _components[p] = seen; return seen;
    }
    // Hai điểm truyền vào phải là ô đã lấy từ Nearest.
    // Không trả HashSet ra ngoài để bên gọi sửa nhầm cache.
    public bool CanReachCell(MapPoint source, MapPoint destination)
    {
        Invalidate();
        return Reachable(source).Contains(destination);
    }
    public List<MapPoint> Path(
       MapPoint start,
       MapPoint goal,
       IReadOnlyList<MapPoint>? blockers = null,
       IReadOnlyList<MapPoint>? threats = null)
    {
        // blockers: vị trí đồng đội cần giữ khoảng cách.
        // threats: vị trí nguy hiểm do bộ quan sát cung cấp.
        // Không tự đọc vị trí địch ẩn trong bộ tìm đường.
        blockers ??= [];
        threats ??= [];

        var source = Nearest(start);
        var end = Nearest(goal);

        if (source is null)
            return [];
        if (end is null)
        {
            var c = Centre(goal); var reachable = Reachable(source.Value);
            MapPoint? bestCell = null; double bestCellDist = double.PositiveInfinity;
            for (int x = -6; x <= 6; x++)
            {
                double px = c.X + x * 24;
                for (int y = -6; y <= 6; y++)
                {
                    var p = new MapPoint(px, c.Y + y * 24);
                    if (!reachable.Contains(p)) continue;
                    double d = Dist(goal, p);
                    if (d < bestCellDist) { bestCell = p; bestCellDist = d; }
                }
            }
            if (bestCell is null)
            {
                if (map.Id is not (12 or 14 or 50 or 169)) return [];
                var cells = reachable.OrderBy(p => p.X).ThenBy(p => p.Y).ToArray();
                bestCell = cells.MinBy(p => Dist(goal, p));
            }
            end = bestCell;
        }
        int blockerCount = blockers.Count;
        bool endBlocked = false;
        for (int bi = 0; bi < blockerCount; bi++)
            if (Dist(end.Value, blockers[bi]) < 64) { endBlocked = true; break; }
        if (endBlocked)
        {
            var c = end.Value; var reachable = Reachable(source.Value);
            MapPoint? bestCell = null; double bestCellDist = double.PositiveInfinity;
            for (int x = -6; x <= 6; x++)
            {
                double px = c.X + x * 24;
                for (int y = -6; y <= 6; y++)
                {
                    var p = new MapPoint(px, c.Y + y * 24);
                    if (!reachable.Contains(p)) continue;
                    bool ok = true;
                    for (int bi = 0; bi < blockerCount; bi++)
                        if (Dist(p, blockers[bi]) < 64) { ok = false; break; }
                    if (!ok) continue;
                    double d = Dist(goal, p);
                    if (d < bestCellDist) { bestCell = p; bestCellDist = d; }
                }
            }
            if (bestCell is null) return [];
            end = bestCell;
        }
        var endVal = end.Value;
        double Estimate(MapPoint p) { double x = Math.Abs(p.X - endVal.X), y = Math.Abs(p.Y - endVal.Y); return Math.Max(x, y) + DiagDelta * Math.Min(x, y); }
        _queue.Clear(); _costs.Clear(); _parents.Clear();
        _queue.Enqueue((source.Value, 0), (Estimate(source.Value), 0, source.Value.X, source.Value.Y));
        _costs[source.Value] = 0;
        var best = source.Value; double bestDist = Dist(best, endVal);
        int threatCount = threats.Count;
        for (int i = 0; i < 4500 && _queue.TryDequeue(out var row, out _); i++)
        {
            var p = row.Point; double g = row.G; if (g != _costs[p]) continue;
            double pd = Dist(p, endVal);
            if (pd < bestDist) { best = p; bestDist = pd; }
            if (p == endVal) break;
            var neighbors = Neighbors(p);
            for (int ni = 0; ni < neighbors.Length; ni++)
            {
                var (q, step) = neighbors[ni];
                bool blocked = false;
                for (int bi = 0; bi < blockerCount; bi++)
                {
                    var b = blockers[bi];
                    if (Dist(q, b) < Math.Min(64, Dist(p, b))) { blocked = true; break; }
                }
                if (blocked) continue;

                // Theo bot_ai.Navigation.path:
                // điểm càng gần vùng nguy hiểm, chi phí đường đi càng cao.
                // Đây là chi phí chọn đường, không thay sát thương hay tốc độ.
                double danger = 0;
                for (int ti = 0; ti < threatCount; ti++)
                {
                    double t = 1 - Dist(q, threats[ti]) / 360d;
                    if (t > 0) danger += t;
                }

                double ng = g + step + danger * 48;
                if (ng >= _costs.GetValueOrDefault(q, double.PositiveInfinity)) continue;
                _costs[q] = ng; _parents[q] = p; _queue.Enqueue((q, ng), (ng + Estimate(q), ng, q.X, q.Y));
            }
        }
        var result = new List<MapPoint>(); for (var p = best; p != source.Value; p = _parents[p]) result.Add(p); result.Add(source.Value); result.Reverse(); return result;
    }
}
