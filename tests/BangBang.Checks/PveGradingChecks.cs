using System.Text.Json;
using BangBang.Domain;

static class PveGradingChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures/pve-grading-source.json")));
        int count = 0;
        foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
        {
            int request = c.GetProperty("request").GetInt32(); var r = SourcePveCatalog.Resolve(request);
            var p = new SourcePveGradingProfile(r.LayoutId, request, r.Difficulty,
                c.GetProperty("helper").GetInt64(), c.TryGetProperty("recommendation", out var rec) ? rec.GetInt64() : 500, 180);
            var result = SourcePveGrading.Evaluate(p, c.GetProperty("won").GetBoolean(), SourceDecimal.Parse(c.GetProperty("damage").GetString()!),
                SourceDecimal.Parse(c.GetProperty("total").GetString()!), c.GetProperty("deaths").GetInt32(), c.GetProperty("elapsed").GetInt32());
            var expected = c.GetProperty("result"); var parts = expected.GetProperty("component_points");
            check(result.Grades.SequenceEqual(expected.GetProperty("grades").EnumerateArray().Select(x => x.GetInt32())) &&
                result.Points == expected.GetProperty("points").GetInt32() && result.EligibleSss == expected.GetProperty("eligible_sss").GetBoolean() &&
                result.Damage == SourceDecimal.Parse(expected.GetProperty("effective_damage").GetString()!) && result.TotalHp == SourceDecimal.Parse(expected.GetProperty("eligible_hp").GetString()!) &&
                result.HelperPoints == parts.GetProperty("helper").GetInt32() && result.HarmPoints == parts.GetProperty("harm").GetInt32() &&
                result.DeadPoints == parts.GetProperty("dead").GetInt32() && result.TimePoints == parts.GetProperty("time").GetInt32(),
                $"PvE grading: original M29 boundary/result case{count++}");
        }
        var ledger = new SourcePveHpLedger();
        var actors = new Dictionary<int, (SourceDecimal Hp, SourceDecimal Max, bool Eligible)>();
        int step = 0;
        foreach (var c in doc.RootElement.GetProperty("ledger").EnumerateArray())
        {
            int id = c.GetProperty("id").GetInt32();
            switch (c.GetProperty("kind").GetString())
            {
                case "spawn":
                    var max = SourceDecimal.Parse(c.GetProperty("hp").GetString()!);
                    bool eligible = c.GetProperty("camp").GetInt32() != 1 && !c.GetProperty("flags").EnumerateObject().Any(p => p.Value.GetBoolean());
                    actors[id] = (max, max, eligible); break;
                case "remove": actors.Remove(id); break;
                case "hit":
                    var a = actors[id]; var after = SourceDecimal.Parse(c.GetProperty("after").GetString()!);
                    ledger.Record(id, a.Max, a.Hp, after, c.GetProperty("credited").GetBoolean(), a.Eligible);
                    actors[id] = (after, a.Max, a.Eligible); break;
                default: throw new InvalidDataException("Thao tác ledger không hợp lệ.");
            }
            foreach (var a in actors) ledger.Include(a.Key, a.Value.Max, a.Value.Hp, a.Value.Eligible);
            var totals = ledger.Totals();
            check(totals.Damage == SourceDecimal.Parse(c.GetProperty("damage").GetString()!) && totals.Total == SourceDecimal.Parse(c.GetProperty("total").GetString()!),
                $"PvE grading: fresh HP budget matches source step{step++}; healed/uncredited/loop/hostage/allied/removed actors retain rules");
        }
        foreach (var p in new[] { new SourcePveGradingProfile(201, 5211, 0, 0, 1, 180),
            new(201, 201, 0, -1, 1, 180), new(201, 201, 0, 0, 0, 180), new(201, 201, 0, 0, 1, 901) })
        {
            bool rejected = false; try { p.Validate(); } catch (ArgumentException) { rejected = true; }
            check(rejected, "PvE grading rejects mismatched identity or invalid frozen inputs");
        }
    }
}
