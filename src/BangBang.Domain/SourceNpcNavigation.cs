namespace BangBang.Domain;

/// <summary>Legacy bot_ai.Navigation grid, tie order and4500-expansion budget; per-arena caches.</summary>
public sealed class SourceNpcNavigation(SourceBattleMap map)
{
    public static readonly (int X, int Y)[] Directions = [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];
    private readonly Dictionary<(MapPoint, MapPoint), bool> _clear = [];
    private readonly Dictionary<MapPoint, MapPoint?> _nearest = [];
    private readonly Dictionary<MapPoint, HashSet<MapPoint>> _components = [];
    private IReadOnlyList<MapRectangle> _walls = map.Walls;
    private static double Dist(MapPoint a, MapPoint b) => SourceBattleMap.Distance(a, b);
    private static MapPoint Centre(MapPoint p) => new(Math.Round((p.X - 12) / 24, MidpointRounding.ToEven) * 24 + 12, Math.Round((p.Y - 12) / 24, MidpointRounding.ToEven) * 24 + 12);
    private void Invalidate() { if (ReferenceEquals(_walls, map.Walls)) return; _walls = map.Walls; _clear.Clear(); _nearest.Clear(); _components.Clear(); }
    public bool Clear(MapPoint a, MapPoint b)
    {
        Invalidate(); var key = (a, b); if (_clear.TryGetValue(key, out bool value)) return value;
        bool endpoint = map.Id is 14 or 19 or 70 && Math.Max(Math.Abs(b.X - a.X), Math.Abs(b.Y - a.Y)) <= 24 && new[] { a.X, a.Y, b.X, b.Y }.All(v => v == Math.Round(v));
        value = endpoint ? map.CanWalkTo(a) && map.CanWalkTo(b) : map.CanWalkTo(a) && map.WalkEnd(a, b) == b;
        if (_clear.Count >= 60000) _clear.Clear(); _clear[key] = value; return value;
    }
    public MapPoint? Nearest(MapPoint pos)
    {
        Invalidate(); if (_nearest.TryGetValue(pos, out var v)) return v; var c = Centre(pos);
        v = (from x in Enumerable.Range(-3, 7) from y in Enumerable.Range(-3, 7) select new MapPoint(c.X + x * 24, c.Y + y * 24)).OrderBy(p => Dist(pos, p)).Where(p => Clear(p, p) && Clear(pos, p)).Cast<MapPoint?>().FirstOrDefault();
        if (_nearest.Count >= 2048) _nearest.Clear(); _nearest[pos] = v; return v;
    }
    private IEnumerable<(MapPoint Point, double Cost)> Neighbors(MapPoint p)
    { foreach (var (x, y) in Directions) { var q = new MapPoint(p.X + x * 24, p.Y + y * 24); if (Clear(p, q)) yield return (q, Math.Sqrt(x * x + y * y) * 24); } }
    private HashSet<MapPoint> Reachable(MapPoint source)
    {
        if (_components.TryGetValue(source, out var component)) return component;
        var queue = new Queue<MapPoint>(); queue.Enqueue(source); var seen = new HashSet<MapPoint> { source };
        while (queue.TryDequeue(out var p)) foreach (var (q, _) in Neighbors(p)) if (seen.Add(q)) queue.Enqueue(q);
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
            var cells = (from x in Enumerable.Range(-6, 13) from y in Enumerable.Range(-6, 13) select new MapPoint(c.X + x * 24, c.Y + y * 24)).Where(reachable.Contains).ToArray();
            if (cells.Length == 0) { if (map.Id is not (12 or 14 or 50 or 169)) return []; cells = reachable.OrderBy(p => p.X).ThenBy(p => p.Y).ToArray(); }
            end = cells.MinBy(p => Dist(goal, p));
        }
        if (blockers.Any(b => Dist(end.Value, b) < 64))
        {
            var c = end.Value; var reachable = Reachable(source.Value);
            var cells = (from x in Enumerable.Range(-6, 13) from y in Enumerable.Range(-6, 13) select new MapPoint(c.X + x * 24, c.Y + y * 24)).Where(p => reachable.Contains(p) && blockers.All(b => Dist(p, b) >= 64)).ToArray();
            if (cells.Length == 0) return []; end = cells.MinBy(p => Dist(goal, p));
        }
        double Estimate(MapPoint p) { double x = Math.Abs(p.X - end.Value.X), y = Math.Abs(p.Y - end.Value.Y); return Math.Max(x, y) + (Math.Sqrt(2) - 1) * Math.Min(x, y); }
        var queue = new PriorityQueue<(MapPoint Point, double G), (double F, double G, double X, double Y)>(); queue.Enqueue((source.Value, 0), (Estimate(source.Value), 0, source.Value.X, source.Value.Y));
        var costs = new Dictionary<MapPoint, double> { { source.Value, 0 } }; var parents = new Dictionary<MapPoint, MapPoint>(); var best = source.Value;
        for (int i = 0; i < 4500 && queue.TryDequeue(out var row, out _); i++)
        {
            var p = row.Point; double g = row.G; if (g != costs[p]) continue; if (Dist(p, end.Value) < Dist(best, end.Value)) best = p; if (p == end) break;
            foreach (var (q, step) in Neighbors(p))
            {
                if (blockers.Any(b =>
                    Dist(q, b) < Math.Min(64, Dist(p, b))))
                {
                    continue;
                }

                // Theo bot_ai.Navigation.path:
                // điểm càng gần vùng nguy hiểm, chi phí đường đi càng cao.
                // Đây là chi phí chọn đường, không thay sát thương hay tốc độ.
                double danger = threats.Count == 0
                    ? 0
                    : threats.Sum(threat =>
                        Math.Max(0, 1 - Dist(q, threat) / 360d));

                double ng = g + step + danger * 48;
                if (ng >= costs.GetValueOrDefault(q, double.PositiveInfinity)) continue; costs[q] = ng; parents[q] = p; queue.Enqueue((q, ng), (ng + Estimate(q), ng, q.X, q.Y));
            }
        }
        var result = new List<MapPoint>(); for (var p = best; p != source.Value; p = parents[p]) result.Add(p); result.Add(source.Value); result.Reverse(); return result;
    }
}
