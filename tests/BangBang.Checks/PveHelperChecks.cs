using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class PveHelperChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates")); var data = new SourceCombatData(tables);
        var builds = new FrozenBuildRules(tables, new(tables), new(tables));
        var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        var balance = new SourcePveBalance(data, 201, SourcePveBalanceConfig.Read(Path.Combine(root, "content/maps/pve-balance-source.json")));
        var grading = SourcePveGradingProfile.Freeze(balance, 0, 180);
        SourceActorInfo human = new(1, 30000001, "Player", 10000019, 6, 1, new(684, 2316));
        var world = SourceBattleArena.CreatePve201(new(maps.Get(201)), data, human, 1000, a => new GundamSourceKit(a), () => .9, balance, grading);
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures/pve-helper-source.json")));
        SourcePveHelperBuild? first = null;
        int count = 0;
        foreach (var c in fixture.RootElement.GetProperty("cases").EnumerateArray())
        {
            var x = c.GetProperty("item"); var expected = c.GetProperty("attrs");
            var state = new PlayerState { ActiveCompanionUuid = "fixture-helper" };
            var item = new BagItem { Uuid = state.ActiveCompanionUuid, TemplateId = x.GetProperty("template_id").GetInt32(), Count = 1,
                Level = x.GetProperty("level").GetByte(), Rank = x.GetProperty("rank").GetByte(), UpgradeLevel = x.GetProperty("up_level").GetByte(),
                RankCost = x.GetProperty("rank_cost").GetInt32(), UpgradeCost = x.GetProperty("up_cost").GetInt32(), SlotNo = 0 };
            state.Bag(5).Add(item); var helper = builds.PveHelper(state, 201)!; first ??= helper;
            check(helper.Attributes == new HelperAttributes(expected.GetProperty("hp").GetInt32(), expected.GetProperty("attack").GetInt32(),
                expected.GetProperty("armor").GetInt32(), expected.GetProperty("penetration").GetInt32(), expected.GetProperty("score").GetInt32()),
                $"PvE helper{count}: actual source frozen attributes/score");
            var actor = new SourceActorState(world, human with { PveHelper = helper });
            check(c.GetProperty("stats").EnumerateObject().All(p => actor.BaseStat(p.Name) == SourceDecimal.Parse(p.Value.GetString()!)) &&
                actor.Hp == actor.BaseStat("iHp") && actor.MaxHp == actor.BaseStat("iHp"), $"PvE helper{count}: seven actual source combat stats and initial HP");
            item.Level = 100; item.UpgradeLevel = 100; item.Rank = 100; state.ActiveCompanionUuid = "";
            check(helper.Level == x.GetProperty("level").GetInt32() && helper.Rank == x.GetProperty("rank").GetInt32() &&
                helper.UpgradeLevel == x.GetProperty("up_level").GetInt32() && helper.Uuid == "fixture-helper",
                $"PvE helper{count}: later inventory edits do not mutate frozen build");
            count++;
        }
        check(first is not null && count == 3830, "PvE helper complete static source profile matrix");
        var hp = first!;
        var builtWorld = SourceBattleArena.CreatePve201(new(maps.Get(201)), data, human with { PveHelper = hp }, 1000,
            a => new GundamSourceKit(a), () => .9, balance, grading with { HelperPower = hp.Attributes.Score });
        check(builtWorld.Actor(1)!.MaxHp == data.TankStats(10000019, 6).Where(p => p.Key == "iHp").Select(p => SourceDecimal.Parse(p.Value)).Single() + hp.Attributes.Hp,
            "PvE helper primary solo actor receives actual helper HP");
        var pvp = new SourceBattleArena(new(maps.Get(101)), data,
            [human with { Spawn = new(600, 600), PveHelper = hp }, human with { ObjectId = 2, AccountId = 30000002, Camp = 2, Spawn = new(800, 600) }],
            1000, a => new GundamSourceKit(a), () => .9);
        check(pvp.Actor(1)!.MaxHp == SourceDecimal.Parse(data.TankStats(10000019, 6)["iHp"]), "PvE helper cannot leak into PvP or ordinary arenas");
        bool rejected = false;
        try { _ = SourceBattleArena.CreatePve201(new(maps.Get(201)), data, human with { PveHelper = hp }, 1000, a => new GundamSourceKit(a), () => .9, balance, grading); }
        catch (ArgumentException) { rejected = true; }
        check(rejected, "PvE grading cannot use a different helper power than the combat snapshot");
        check(builds.PveHelper(new PlayerState(), 201) is null, "PvE no equipped helper means no build or stat bonus");
    }
}
