namespace BangBang.Domain;

public readonly record struct MapPoint(double X, double Y);
public readonly record struct MapRectangle(double Left, double Top, double Right, double Bottom);

/// <summary>Pure combat_geometry.py primitives. Source radius36 is a provisional hitbox, not original-server evidence.</summary>
public static class SourceGeometry
{
    public const double MoveHalf = 36;
    public const double ProvisionalContactRadius = 36;
    public static MapPoint PointAt(MapPoint start, MapPoint end, double fraction) => new(start.X + (end.X - start.X) * fraction, start.Y + (end.Y - start.Y) * fraction);
    private static void ThrowNonfinite() => throw new ArgumentException("Nonfinite source geometry.");
    internal static void Finite(double a, double b)
    { if (!double.IsFinite(a) || !double.IsFinite(b)) ThrowNonfinite(); }
    internal static void Finite(double a, double b, double c, double d)
    { if (!double.IsFinite(a) || !double.IsFinite(b) || !double.IsFinite(c) || !double.IsFinite(d)) ThrowNonfinite(); }
    internal static void Finite(double a, double b, double c, double d, double e)
    { if (!double.IsFinite(a) || !double.IsFinite(b) || !double.IsFinite(c) || !double.IsFinite(d) || !double.IsFinite(e)) ThrowNonfinite(); }
    private static void Finite(double a, double b, double c, double d, double e, double f)
    { if (!double.IsFinite(a) || !double.IsFinite(b) || !double.IsFinite(c) || !double.IsFinite(d) || !double.IsFinite(e) || !double.IsFinite(f)) ThrowNonfinite(); }
    private static void Finite(double a, double b, double c, double d, double e, double f, double g, double h, double i)
    { if (!double.IsFinite(a) || !double.IsFinite(b) || !double.IsFinite(c) || !double.IsFinite(d) || !double.IsFinite(e) || !double.IsFinite(f) || !double.IsFinite(g) || !double.IsFinite(h) || !double.IsFinite(i)) ThrowNonfinite(); }
    public static double? CircleContact(MapPoint start, MapPoint end, MapPoint centerStart, MapPoint centerEnd, double radius = ProvisionalContactRadius)
    {
        Finite(start.X, start.Y, end.X, end.Y, centerStart.X, centerStart.Y, centerEnd.X, centerEnd.Y, radius);
        if (radius < 0) throw new ArgumentOutOfRangeException(nameof(radius));
        double x = start.X - centerStart.X, y = start.Y - centerStart.Y;
        double dx = (end.X - start.X) - (centerEnd.X - centerStart.X), dy = (end.Y - start.Y) - (centerEnd.Y - centerStart.Y);
        double c = x * x + y * y - radius * radius;
        if (c <= 0) return 0;
        double a = dx * dx + dy * dy, b = 2 * (x * dx + y * dy), discriminant = b * b - 4 * a * c;
        if (a == 0 || discriminant < 0) return null;
        double t = (-b - Math.Sqrt(discriminant)) / (2 * a);
        return t is >= 0 and <= 1 ? t : null;
    }
    internal static double? RectangleContactSingle(double x, double y, double dx, double dy, MapRectangle rect, double padding)
    {
        double low = 0, high = 1;
        if (dx == 0) { if (!(rect.Left - padding <= x && x <= rect.Right + padding)) return null; }
        else
        {
            double t1 = (rect.Left - padding - x) / dx, t2 = (rect.Right + padding - x) / dx;
            if (t1 > t2) (t1, t2) = (t2, t1);
            if (t1 > low) low = t1; if (t2 < high) high = t2; if (low > high) return null;
        }
        if (dy == 0) { if (!(rect.Top - padding <= y && y <= rect.Bottom + padding)) return null; }
        else
        {
            double t1 = (rect.Top - padding - y) / dy, t2 = (rect.Bottom + padding - y) / dy;
            if (t1 > t2) (t1, t2) = (t2, t1);
            if (t1 > low) low = t1; if (t2 < high) high = t2; if (low > high) return null;
        }
        return low;
    }
    public static double? RectangleContact(MapPoint start, MapPoint end, IEnumerable<MapRectangle> rectangles, double padding = 0)
    {
        Finite(start.X, start.Y, end.X, end.Y, padding);
        double x = start.X, y = start.Y, dx = end.X - x, dy = end.Y - y;
        double? first = null;
        if (rectangles is MapRectangle[] arr)
        {
            for (int i = 0; i < arr.Length; i++)
            {
                double? low = RectangleContactSingle(x, y, dx, dy, arr[i], padding);
                if (low is not null && (first is null || low.Value < first.Value)) { first = low; if (first == 0) return first; }
            }
            return first;
        }
        if (rectangles is IReadOnlyList<MapRectangle> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                double? low = RectangleContactSingle(x, y, dx, dy, list[i], padding);
                if (low is not null && (first is null || low.Value < first.Value)) { first = low; if (first == 0) return first; }
            }
            return first;
        }
        foreach (var rect in rectangles)
        {
            double? low = RectangleContactSingle(x, y, dx, dy, rect, padding);
            if (low is not null && (first is null || low.Value < first.Value)) { first = low; if (first == 0) return first; }
        }
        return first;
    }
    public static MapPoint Clamp(MapPoint point, MapRectangle bounds)
    {
        Finite(point.X, point.Y, bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
        return new(Math.Round(Math.Clamp(point.X, bounds.Left, bounds.Right), MidpointRounding.ToEven), Math.Round(Math.Clamp(point.Y, bounds.Top, bounds.Bottom), MidpointRounding.ToEven));
    }
    public static MapPoint ClipMotion(MapPoint start, MapPoint destination, MapRectangle bounds)
    {
        start = Clamp(start, bounds); Finite(destination.X, destination.Y); double fraction = 1;
        if (destination.X > bounds.Right) fraction = Math.Min(fraction, (bounds.Right - start.X) / (destination.X - start.X));
        else if (destination.X < bounds.Left) fraction = Math.Min(fraction, (bounds.Left - start.X) / (destination.X - start.X));
        if (destination.Y > bounds.Bottom) fraction = Math.Min(fraction, (bounds.Bottom - start.Y) / (destination.Y - start.Y));
        else if (destination.Y < bounds.Top) fraction = Math.Min(fraction, (bounds.Top - start.Y) / (destination.Y - start.Y));
        return Clamp(PointAt(start, destination, fraction), bounds);
    }
    public static MapPoint ClearLanding(MapPoint start, MapPoint destination, IReadOnlyList<MapRectangle> walls)
    {
        Finite(start.X, start.Y, destination.X, destination.Y);
        var dest = new MapPoint(Math.Round(destination.X, MidpointRounding.ToEven), Math.Round(destination.Y, MidpointRounding.ToEven));
        for (int i = 0; i < walls.Count; i++)
        {
            var blocked = walls.Where(r => RectangleContact(dest, dest, [r], MoveHalf - .001) is not null).ToArray();
            if (blocked.Length == 0) return dest;
            double fraction = blocked.Min(r => RectangleContact(start, dest, [r], MoveHalf) ?? throw new InvalidDataException("Landing contact missing."));
            if (fraction <= 0) return new(Math.Round(start.X, MidpointRounding.ToEven), Math.Round(start.Y, MidpointRounding.ToEven));
            var edge = PointAt(start, dest, fraction);
            double Toward(double value, double origin, double target) => target > origin ? Math.Floor(value) : target < origin ? Math.Ceiling(value) : Math.Round(value, MidpointRounding.ToEven);
            dest = new(Toward(edge.X, start.X, dest.X), Toward(edge.Y, start.Y, dest.Y));
        }
        return new(Math.Round(start.X, MidpointRounding.ToEven), Math.Round(start.Y, MidpointRounding.ToEven));
    }
}
