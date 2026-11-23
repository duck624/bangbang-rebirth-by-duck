using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class FrozenBuildChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content", "templates"));
        var rules = new FrozenBuildRules(tables, new(tables), new(tables));
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests", "fixtures", "python-frozen-build-golden.json")));
        int count = 0;
        foreach (var v in doc.RootElement.GetProperty("helper").EnumerateArray())
        {
            var x = v.GetProperty("input"); var e = v.GetProperty("expected");
            var pet = new BagItem { Uuid = "helper-test", TemplateId = x.GetProperty("template_id").GetInt32(), Level = x.GetProperty("level").GetByte(), Count = 1,
                Rank = x.GetProperty("rank").GetByte(), UpgradeLevel = x.GetProperty("up_level").GetByte(), RankCost = x.GetProperty("rank_cost").GetInt32(), UpgradeCost = x.GetProperty("up_cost").GetInt32() };
            var state = new PlayerState(); state.Bag(5).Add(pet); var a = rules.Helper(state, pet);
            if (a != new HelperAttributes(e.GetProperty("hp").GetInt32(), e.GetProperty("attack").GetInt32(), e.GetProperty("armor").GetInt32(), e.GetProperty("penetration").GetInt32(), e.GetProperty("score").GetInt32()))
                throw new Exception($"Helper vector{count} differs: {a} expected{e}"); count++;
        }
        check(count > 0, $"{count} Python helper attribute/score vectors include partial rank and strengthening consumption");
        count = 0;
        foreach (var v in doc.RootElement.GetProperty("military").EnumerateArray())
        {
            var e = v.GetProperty("expected"); var a = rules.Military(v.GetProperty("stars").GetInt32());
            var attrs = e.GetProperty("attributes").EnumerateArray().Select(x => new FrozenAttribute(x[0].GetInt32(), x[1].GetInt32(), SourceDecimal.Parse(x[2].GetString()!)));
            if (a.Rank != e.GetProperty("rank").GetInt32() || !a.Attributes.SequenceEqual(attrs)) throw new Exception("Military rank vector differs " + count); count++;
        }
        check(count > 0, $"{count} Python cumulative military rank vectors match all source thresholds");
    }
}
