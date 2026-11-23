using System.Text.Json;
using BangBang.Domain;

static class ProjectileChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests", "fixtures", "python-projectile-golden.json"))); int count = 0;
        static MapPoint P(JsonElement e) => new(e[0].GetDouble(), e[1].GetDouble());
        foreach (var vector in doc.RootElement.GetProperty("vectors").EnumerateArray())
        {
            var x = vector.GetProperty("input"); var d = vector.GetProperty("definition"); var e = vector.GetProperty("expected");
            var actual = SourceProjectileRules.Launch(new(x.GetProperty("template").GetInt32(), d.GetProperty("life").GetInt32(), d.GetProperty("range").GetInt32()),
                P(x.GetProperty("start")), P(x.GetProperty("aim")), x.GetProperty("now").GetInt64(), x.GetProperty("target").GetBoolean() ? new ActorLife(2, 1) : null,
                x.GetProperty("speedMultiplier").GetDouble(), SourceDecimal.Parse(x.GetProperty("bonus").GetString()!), SourceDecimal.Parse(x.GetProperty("rangeMultiplier").GetString()!), x.GetProperty("fixed").GetBoolean());
            if (actual is null || actual.Destination != P(e.GetProperty("end")) || actual.Finish - actual.Begin != e.GetProperty("duration").GetInt32() || actual.Speed != e.GetProperty("speed").GetInt32())
                throw new Exception($"Projectile vector{count} differs: {actual}, expected{e}"); count++;
        }
        check(count == 1200, "1200 Python launch vectors preserve fixed/homing/free aim, speed buffs, lifetime, integer speed and range extension");
        var map = new SourceBattleMap(new(101, 2000, 2000, new(0, 0, 2000, 2000), [], [], [], new Dictionary<int, IReadOnlyList<MapPoint>>(), new Dictionary<int, IReadOnlyList<MapPoint>>()));
        var flight = new SourceProjectilePath(351100, new(100, 100), new(200, 100), 1000, 1100, 1000, 1000, new(100, 100));
        SourceFlightActor Actor(int id, double x) => new(new(id, 1), 2, true, new(x, 100), new(x, 100));
        var trace = SourceProjectileRules.Trace(flight, 1, 1100, [Actor(4, 180), Actor(2, 150), Actor(3, 150)], map);
        check(trace.Contacts.Count == 1 && trace.Contacts[0].Target.ObjectId == 2 && Math.Abs(trace.Contacts[0].Fraction - .14) < 1e-9,
            "projectiles choose earliest moving-body contact with stable ID tie break");
        var pierced = SourceProjectileRules.Trace(flight, 1, 1100, [Actor(4, 180), Actor(2, 150), Actor(3, 150)], map, new HashSet<ActorLife> { new(2, 1) }, true);
        check(pierced.Contacts.Select(c => c.Target.ObjectId).SequenceEqual([3, 4]), "shared scatter/piercing hit ledger excludes exactly the same actor life");
        var homing = flight with { Target = new(2, 1) };
        var changedLife = SourceProjectileRules.Trace(homing, 1, 1020, [Actor(2, 150) with { Life = new(2, 2) }], map);
        check(changedLife.TargetExpired, "homing projectile cannot hit a respawned replacement life");
        var wall = new MapRectangle(170, 80, 190, 120);
        var wallMap = new SourceBattleMap(new(101, 2000, 2000, new(0, 0, 2000, 2000), [wall], [wall], [], new Dictionary<int, IReadOnlyList<MapPoint>>(), new Dictionary<int, IReadOnlyList<MapPoint>>()));
        var obstacle = new SourceFlightActor(new(5, 1), 2, true, new(180, 100), new(180, 100), MapRectangle: wall);
        var obstacleTrace = SourceProjectileRules.Trace(flight, 1, 1100, [obstacle], wallMap);
        check(obstacleTrace.Contacts.Count == 1 && obstacleTrace.Contacts[0].Fraction < obstacleTrace.Wall, "map NPC hit uses source tie bias before its own blocking rectangle");
        long? stop = SourceProjectileRules.WaterStopTime(flight, 1100, [new(150, 50, 170, 150)]);
        check(stop == 1050 && SourceProjectileRules.WaterStopTime(flight with { Template = 352501 }, 1100, [wall]) is null,
            "water cancels at actual contact before endpoint; Mikasa retains its own wall executor");
        check(SourceProjectileRules.Launch(new(1, 100, 100), new(100, 100), new(100, 100), 0) is null,
            "zero-direction displaced windup never fires an invented arbitrary shot");
    }
}
