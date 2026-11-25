namespace BangBang.Domain;

public sealed record SourceMapDefinition(int Id, int Width, int Height, MapRectangle Bounds,
    IReadOnlyList<MapRectangle> Walls, IReadOnlyList<MapRectangle> MovementWalls, IReadOnlyList<MapRectangle> WalkObjects,
    IReadOnlyDictionary<int, IReadOnlyList<MapPoint>> Spawns, IReadOnlyDictionary<int, IReadOnlyList<MapPoint>> Respawns, SourceMapScript? Script = null);

/// <summary>battle_map.py geometry: separate bullet/vehicle/NPC layers and original 24px occupancy.
/// Pure per-arena instance. No IO, native DLL, timer, sockets or player-state access.</summary>
public sealed class SourceBattleMap
{
    private sealed class Index
    {
        private readonly MapRectangle[]?[] _grid;
        private readonly int _minX, _maxX, _minY, _maxY, _rows;
        public Index(IEnumerable<MapRectangle> rectangles)
        {
            var bins = new Dictionary<(int X, int Y), HashSet<MapRectangle>>();
            int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
            foreach (var r in rectangles)
            {
                int x0 = (int)Math.Floor(r.Left / 192), x1 = (int)Math.Floor(r.Right / 192);
                int y0 = (int)Math.Floor(r.Top / 192), y1 = (int)Math.Floor(r.Bottom / 192);
                if (x0 < minX) minX = x0; if (x1 > maxX) maxX = x1;
                if (y0 < minY) minY = y0; if (y1 > maxY) maxY = y1;
                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                    { if (!bins.TryGetValue((x, y), out var bucket)) bins[(x, y)] = bucket = []; bucket.Add(r); }
            }
            if (bins.Count == 0) { _grid = []; _minX = 0; _maxX = -1; _minY = 0; _maxY = -1; _rows = 0; return; }
            _minX = minX; _maxX = maxX; _minY = minY; _maxY = maxY; _rows = maxY - minY + 1;
            _grid = new MapRectangle[]?[(maxX - minX + 1) * _rows];
            foreach (var ((x, y), bucket) in bins)
                _grid[(x - minX) * _rows + (y - minY)] = bucket.ToArray();
        }
        public double? Contact(MapPoint a, MapPoint b, double padding, IReadOnlySet<MapRectangle>? exclude = null)
        {
            SourceGeometry.Finite(a.X, a.Y, b.X, b.Y, padding);
            if (_grid.Length == 0) return null;
            int x0 = (int)Math.Floor((Math.Min(a.X, b.X) - padding) / 192);
            int x1 = (int)Math.Floor((Math.Max(a.X, b.X) + padding) / 192);
            int y0 = (int)Math.Floor((Math.Min(a.Y, b.Y) - padding) / 192);
            int y1 = (int)Math.Floor((Math.Max(a.Y, b.Y) + padding) / 192);
            if (x0 < _minX) x0 = _minX; if (x1 > _maxX) x1 = _maxX;
            if (y0 < _minY) y0 = _minY; if (y1 > _maxY) y1 = _maxY;
            if (x0 > x1 || y0 > y1) return null;
            double ax = a.X, ay = a.Y, dx = b.X - ax, dy = b.Y - ay;
            double? first = null;
            for (int x = x0; x <= x1; x++)
            {
                int colOffset = (x - _minX) * _rows;
                for (int y = y0; y <= y1; y++)
                {
                    var bucket = _grid[colOffset + (y - _minY)];
                    if (bucket is null) continue;
                    for (int i = 0; i < bucket.Length; i++)
                    {
                        var rect = bucket[i];
                        if (exclude is not null && exclude.Contains(rect)) continue;
                        double? low = SourceGeometry.RectangleContactSingle(ax, ay, dx, dy, rect, padding);
                        if (low is not null && (first is null || low.Value < first.Value))
                        {
                            first = low;
                            if (first == 0) return first;
                        }
                    }
                }
            }
            return first;
        }
    }
    private readonly SourceMapDefinition _definition;
    internal SourceMapDefinition Definition=>_definition;
    private readonly MapRectangle[] _exterior;
    private Index _bullets, _movement, _terrain, _objects;
    public int Id => _definition.Id;
    public SourceMapScript? Script => _definition.Script;
    public int Width => _definition.Width;
    public int Height => _definition.Height;
    public MapRectangle Bounds => _definition.Bounds;
    public IReadOnlyList<MapRectangle> Walls { get; private set; }
    public IReadOnlyList<MapRectangle> MovementWalls { get; private set; }
    public SourceBattleMap(SourceMapDefinition definition)
    {
        _definition = definition; Walls = definition.Walls.ToArray(); MovementWalls = definition.MovementWalls.ToArray();
        _exterior = Id == 7 ? [new(0, 0, Width, 216), new(0, 0, 216, 504)] : [];
        _bullets = new(Walls); _movement = new(MovementWalls); _objects = new(definition.WalkObjects);
        _terrain = new(Subtract(MovementWalls, definition.WalkObjects));
    }
    private static IReadOnlyList<MapRectangle> Subtract(IEnumerable<MapRectangle> from, IEnumerable<MapRectangle> remove)
    {
        var counts = from.GroupBy(r => r).ToDictionary(g => g.Key, g => g.Count());
        foreach (var r in remove) if (counts.TryGetValue(r, out int count)) counts[r] = Math.Max(0, count - 1);
        return counts.SelectMany(pair => Enumerable.Repeat(pair.Key, pair.Value)).ToArray();
    }
    public void RemoveObjects(IEnumerable<MapRectangle> rectangles)
    {
        var remove = rectangles.ToArray(); Walls = Subtract(_definition.Walls, remove); MovementWalls = Subtract(_definition.MovementWalls, remove);
        _bullets = new(Walls); _movement = new(MovementWalls); _objects = new(Subtract(_definition.WalkObjects, remove));
        // Terrain is immutable; removing an object must not remove an overlapping terrain copy.
    }
    public MapPoint Spawn(int camp, int index = 0, bool respawn = false)
    {
        if (index < 0) throw new ArgumentOutOfRangeException(nameof(index));
        var points = (respawn ? _definition.Respawns : _definition.Spawns)[camp];
        if (points.Count == 0) throw new InvalidDataException("Phe không có điểm xuất phát."); return points[index % points.Count];
    }
    public bool Inside(MapPoint p) => double.IsFinite(p.X) && double.IsFinite(p.Y) && p.X >= 0 && p.Y >= 0 && p.X <= Width && p.Y <= Height;
    public MapPoint Clamp(MapPoint p) => SourceGeometry.Clamp(p, Bounds);
    public bool InPlayableRegion(MapPoint p) => _exterior.Length == 0 || SourceGeometry.RectangleContact(p, p, _exterior, 35.999) is null;
    private static MapPoint Round(MapPoint p) => new(Math.Round(p.X, MidpointRounding.ToEven), Math.Round(p.Y, MidpointRounding.ToEven));
    private static MapPoint Toward(MapPoint edge, MapPoint start, MapPoint end)
    {
        static double V(double value, double a, double z) => z > a ? Math.Floor(value) : z < a ? Math.Ceiling(value) : Math.Round(value, MidpointRounding.ToEven);
        return new(V(edge.X, start.X, end.X), V(edge.Y, start.Y, end.Y));
    }
    private MapPoint ClipPlayable(MapPoint start, MapPoint dest)
    {
        double? hit = SourceGeometry.RectangleContact(start, dest, _exterior, 35.999);
        return hit is null ? dest : Toward(SourceGeometry.PointAt(start, dest, hit.Value), start, dest);
    }
    public MapPoint ClipMotion(MapPoint start, MapPoint dest)
    { start = Clamp(start); return ClipPlayable(start, SourceGeometry.ClipMotion(start, dest, Bounds)); }
    public double? WallContact(MapPoint start, MapPoint dest, double padding = 0, IReadOnlySet<MapRectangle>? exclude = null, bool bullets = false) =>
        (bullets || padding == 0 ? _bullets : _movement).Contact(start, dest, padding, exclude);
    private double? WalkContact(MapPoint start, MapPoint dest, bool objects = false) => (objects ? _objects : _terrain).Contact(start, dest, 35.999);
    private bool WalkBounds(MapPoint p) => p.X >= Bounds.Left && p.X <= Bounds.Right && p.Y >= Bounds.Top && p.Y <= Bounds.Bottom && InPlayableRegion(p);
    private static MapPoint Grid(MapPoint p) => new(Math.Floor((p.X - 36) / 24) * 24 + 36, Math.Floor((p.Y - 36) / 24) * 24 + 36);
    private bool GridClear(MapPoint p) { var grid = Grid(p); return WalkBounds(grid) && WalkContact(grid, grid) is null; }
    public bool CanWalkTo(MapPoint p) => Inside(p) && WalkBounds(p) && WalkContact(p, p, true) is null && (GridClear(p) || WalkContact(p, p) is null);
    public bool CanWalkStep(MapPoint start, MapPoint dest, IReadOnlyList<MapRectangle>? water = null)
    {
        if (!CanWalkTo(start) || !CanWalkTo(dest)) return false;
        if (WalkContact(start, dest, true) is not null ||
            (water is not null && water.Count > 0 && SourceGeometry.RectangleContact(start, dest, water, 35.999) is not null) ||
            (_exterior.Length > 0 && SourceGeometry.RectangleContact(start, dest, _exterior, 35.999) is not null)) return false;
        if (WalkContact(start, dest) is null) return true;
        var cuts = new SortedSet<double> { 0, 1 };
        if (start.X != dest.X)
        {
            for (int cell = (int)Math.Floor((Math.Min(start.X, dest.X) - 36) / 24) + 1; cell < Math.Ceiling((Math.Max(start.X, dest.X) - 36) / 24); cell++)
            { double fraction = (36 + 24 * cell - start.X) / (dest.X - start.X); if (fraction > 0 && fraction < 1) cuts.Add(fraction); }
        }
        if (start.Y != dest.Y)
        {
            for (int cell = (int)Math.Floor((Math.Min(start.Y, dest.Y) - 36) / 24) + 1; cell < Math.Ceiling((Math.Max(start.Y, dest.Y) - 36) / 24); cell++)
            { double fraction = (36 + 24 * cell - start.Y) / (dest.Y - start.Y); if (fraction > 0 && fraction < 1) cuts.Add(fraction); }
        }
        var points = cuts.ToArray();
        for (int i = 1; i < points.Length - 1; i++)
            if (!CanWalkTo(SourceGeometry.PointAt(start, dest, points[i]))) return false;
        for (int i = 0; i < points.Length - 1; i++)
            if (!GridClear(SourceGeometry.PointAt(start, dest, (points[i] + points[i + 1]) / 2)) &&
                WalkContact(SourceGeometry.PointAt(start, dest, points[i]), SourceGeometry.PointAt(start, dest, points[i + 1])) is not null) return false;
        return true;
    }
    public MapPoint WalkEnd(MapPoint start, MapPoint dest, IReadOnlyList<MapRectangle>? water = null)
    {
        int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dest.X - start.X), Math.Abs(dest.Y - start.Y)) / 24));
        var end = start;
        for (int i = 1; i <= steps; i++)
        { var point = Round(SourceGeometry.PointAt(start, dest, (double)i / steps)); if (!CanWalkStep(end, point, water)) break; end = point; }
        return end;
    }
    public MapPoint ClearLanding(MapPoint start, MapPoint destination, IReadOnlyList<MapRectangle>? water = null)
    {
        water ??= []; var dest = ClipPlayable(start, Round(destination)); var walls = MovementWalls.Concat(_exterior).ToArray();
        for (int i = 0; i < walls.Length; i++)
        {
            var blocked = walls.Where(r => SourceGeometry.RectangleContact(dest, dest, [r], 35.999) is not null).ToArray();
            if (blocked.Length == 0) return MobileLanding(start, dest, water);
            double fraction = blocked.Min(r => SourceGeometry.RectangleContact(start, dest, [r], 36)!.Value);
            if (fraction <= 0) return Round(start);
            dest = Toward(SourceGeometry.PointAt(start, dest, fraction), start, dest);
        }
        return Round(start);
    }
    private static readonly (int X, int Y)[] Directions = [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];
    private MapPoint MobileLanding(MapPoint start, MapPoint dest, IReadOnlyList<MapRectangle> water)
    {
        bool Mobile(MapPoint p) => Directions.Any(d => CanWalkStep(p, new(p.X + 24 * d.X, p.Y + 24 * d.Y), water));
        if (Mobile(dest)) return dest;
        start = Clamp(start); int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(Math.Abs(dest.X - start.X), Math.Abs(dest.Y - start.Y)))); var previous = dest;
        for (int i = steps - 1; i >= 0; i--)
        {
            var point = Round(SourceGeometry.PointAt(start, dest, (double)i / steps)); if (point == previous) continue; previous = point;
            if (!CanWalkTo(point) || WallContact(point, point, 35.999) is not null || SourceGeometry.RectangleContact(start, point, water, 35.999) is not null) continue;
            if (Mobile(point)) return point;
        }
        return dest;
    }
    public MapPoint? RecoverWalkPosition(MapPoint p, IReadOnlyList<MapRectangle>? water = null, IReadOnlyList<MapPoint>? occupied = null)
    {
        water ??= []; occupied ??= [];
        if (CanWalkTo(p) && SourceGeometry.RectangleContact(p, p, water, 35.999) is null) return p;
        if (!WalkBounds(p)) return null;
        var rectangles = MovementWalls.Concat(_exterior).Concat(water).Distinct().ToArray();
        var overlaps = rectangles.Where(r => SourceGeometry.RectangleContact(p, p, [r], 35.999) is not null).ToArray();
        if (overlaps.Length == 0) return null;
        var xs = new HashSet<double> { p.X }; var ys = new HashSet<double> { p.Y }; var exits = new List<(MapRectangle R, HashSet<int> Sides)>();
        foreach (var r in overlaps)
        {
            double[] distances = [p.X - (r.Left - 36), r.Right + 36 - p.X, p.Y - (r.Top - 36), r.Bottom + 36 - p.Y]; double nearest = distances.Min();
            var sides = Enumerable.Range(0, 4).Where(i => distances[i] <= nearest + .001).ToHashSet(); exits.Add((r, sides));
            if (sides.Contains(0)) xs.Add(Math.Floor(r.Left - 36)); if (sides.Contains(1)) xs.Add(Math.Ceiling(r.Right + 36));
            if (sides.Contains(2)) ys.Add(Math.Floor(r.Top - 36)); if (sides.Contains(3)) ys.Add(Math.Ceiling(r.Bottom + 36));
        }
        var others = rectangles.Except(overlaps).ToArray(); var legal = new List<MapPoint>();
        foreach (double x in xs) foreach (double y in ys)
            {
                var dest = new MapPoint(x, y); if (dest == p || Math.Max(Math.Abs(x - p.X), Math.Abs(y - p.Y)) > 24) continue;
                if (!CanWalkTo(dest) || SourceGeometry.RectangleContact(dest, dest, rectangles, 35.999) is not null || occupied.Any(q => Distance(dest, q) < 72)) continue;
                if (SourceGeometry.RectangleContact(p, dest, others, 35.999) is not null) continue;
                if (!exits.All(e => e.Sides.Contains(0) && x <= e.R.Left - 36 || e.Sides.Contains(1) && x >= e.R.Right + 36 ||
                    e.Sides.Contains(2) && y <= e.R.Top - 36 || e.Sides.Contains(3) && y >= e.R.Bottom + 36)) continue;
                legal.Add(dest);
            }
        return legal.Count == 0 ? null : legal.OrderBy(q => Distance(p, q)).ThenBy(q => q.X).ThenBy(q => q.Y).First();
    }
    public static double Distance(MapPoint a, MapPoint b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
}
