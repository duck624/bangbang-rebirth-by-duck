using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BattleMapChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates"));
        var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests", "fixtures", "python-battle-map-golden.json")));
        var instances = maps.Ids.ToDictionary(id => id, id => new SourceBattleMap(maps.Get(id)));
        static MapPoint Point(JsonElement x) => new(x[0].GetDouble(), x[1].GetDouble());
        int count = 0;
        foreach (var v in fixture.RootElement.GetProperty("vectors").EnumerateArray())
        {
            var m = instances[v.GetProperty("map").GetInt32()]; var a = Point(v.GetProperty("start")); var b = Point(v.GetProperty("end"));
            void Equal(bool value, string field) { if (value != v.GetProperty(field).GetBoolean()) throw new Exception($"Map{m.Id} vector{count}: {field}"); }
            void Pos(MapPoint value, string field) { if (value != Point(v.GetProperty(field))) throw new Exception($"Map{m.Id} vector{count}: {field} {value} != {v.GetProperty(field)}"); }
            void Fraction(double? value, string field)
            { var expected = v.GetProperty(field); if (expected.ValueKind == JsonValueKind.Null ? value.HasValue : !value.HasValue || Math.Abs(value.Value - expected.GetDouble()) > 1e-10) throw new Exception($"Map{m.Id} vector{count}: {field}"); }
            Equal(m.CanWalkTo(a), "walkable"); Equal(m.CanWalkStep(a, b), "walk_step"); Pos(m.WalkEnd(a, b), "walk_end"); Pos(m.ClipMotion(a, b), "clip");
            Fraction(m.WallContact(a, b), "wall"); Fraction(m.WallContact(a, b, 35.999), "movement_wall"); count++;
        }
        check(maps.Ids.Count == 73 && instances.ContainsKey(40002) && count > 1000, $"all72source map geometries match {count} Python vectors for grid walking, collision layers, clipping and spawns");
        var source = maps.Get(101); var first = new SourceBattleMap(source); var second = new SourceBattleMap(source);
        var rectangle = source.Walls[0]; int initial = second.Walls.Count; first.RemoveObjects([rectangle]);
        check(first.Walls.Count == initial - 1 && second.Walls.Count == initial && source.Walls.Count == initial, "destructible map objects never mutate another arena or cached source definition");
    }
}
