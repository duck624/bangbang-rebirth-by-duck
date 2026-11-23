using System.Text.Json;
using BangBang.Domain;

static class GeometryChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests", "fixtures", "python-geometry-golden.json")));
        var data = file.RootElement;
        MapPoint Point(JsonElement item) => new(item[0].GetDouble(), item[1].GetDouble());
        MapRectangle Rect(JsonElement item) => new(item[0].GetDouble(), item[1].GetDouble(), item[2].GetDouble(), item[3].GetDouble());
        bool Close(double? actual, JsonElement expected) => expected.ValueKind == JsonValueKind.Null ? actual is null : actual is not null && Math.Abs(actual.Value - expected.GetDouble()) < 1e-11;
        var walls = data.GetProperty("walls").EnumerateArray().Select(Rect).ToArray(); var bounds = Rect(data.GetProperty("bounds")); int count = 0;
        foreach (var item in data.GetProperty("cases").EnumerateArray())
        {
            var start = Point(item.GetProperty("start")); var end = Point(item.GetProperty("end"));
            if (!Close(SourceGeometry.CircleContact(start, end, Point(item.GetProperty("centerStart")), Point(item.GetProperty("centerEnd")), item.GetProperty("radius").GetDouble()), item.GetProperty("circle"))) throw new Exception("Python moving-circle golden differs at " + count);
            if (!Close(SourceGeometry.RectangleContact(start, end, walls, item.GetProperty("padding").GetDouble()), item.GetProperty("rect"))) throw new Exception("Python rect golden differs at " + count);
            if (SourceGeometry.ClipMotion(start, end, bounds) != Point(item.GetProperty("clip"))) throw new Exception("Python clip golden differs at " + count);
            if (SourceGeometry.ClearLanding(start, end, walls) != Point(item.GetProperty("landing"))) throw new Exception("Python landing golden differs at " + count);
            count++;
        }
        check(count == 500, "500 Python geometry vectors: moving targets, walls, ray clipping and landing match");
        check(SourceGeometry.RectangleContact(new(0, 0), new(10, 0), [new(10, -1, 20, 1)]) == 1, "source collision preserves inclusive edge contact");
        check(SourceGeometry.Clamp(new(252.5, 108.5), bounds) == new MapPoint(252, 108), "source map positions preserve Python ties-to-even rounding");
    }
}
