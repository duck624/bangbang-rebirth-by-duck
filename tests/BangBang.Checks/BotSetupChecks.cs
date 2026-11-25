using System.Text.Json;
using BangBang.Domain;

static class BotSetupChecks
{
    public static void Run(Action<bool, string> check)
    {
        var old = JsonSerializer.Deserialize<BotSetup>(
            """
            {
              "mode": "pk_robo",
              "allies": [],
              "enemies": [6]
            }
            """,
            CatalogJson.Options)!;

        old.Validate();

        check(
            old.AllyTankIds.Length == 0 &&
            old.EnemyTankIds.Length == 0,
            "old bot settings retain random selection");

        var fixedBot = new BotSetup
        {
            Mode = "pk_robo",
            Allies = [],
            Enemies = [6],
            EnemyTankIds = [10000077]
        };

        fixedBot.Validate();

        string json = JsonSerializer.Serialize(
            fixedBot, CatalogJson.Options);

        using var document = JsonDocument.Parse(json);

        check(
            document.RootElement
                .GetProperty("enemy_tank_ids")[0].GetInt32() == 10000077,
            "bot tank IDs use the frontend JSON field");

        var restored = JsonSerializer.Deserialize<BotSetup>(
            json, CatalogJson.Options)!;

        restored.Validate();

        check(
            restored.Enemies.SequenceEqual(new[] { 6 }) &&
            restored.EnemyTankIds.SequenceEqual(new[] { 10000077 }),
            "bot tank and level survive JSON roundtrip");

        fixedBot.EnemyTankIds = [10000064];
        fixedBot.Validate();

        check(
            fixedBot.EnemyTankIds[0] == 10000064,
            "fixed selection accepts Ichigo");

        check(
            Rejects(new BotSetup
            {
                Allies = [],
                Enemies = [6, 6],
                EnemyTankIds = [10000077]
            }),
            "reject mismatched bot counts and tank IDs");

        check(
            Rejects(new BotSetup
            {
                Allies = [],
                Enemies = [6],
                EnemyTankIds = [123]
            }),
            "reject unsupported fixed bot tank");

        check(
            Rejects(new BotSetup
            {
                Allies = [],
                Enemies = [6, 6],
                EnemyTankIds = [10000077, 10000077]
            }),
            "reject duplicate fixed bot tanks in one camp");

        check(
            Rejects(new BotSetup
            {
                Allies = [],
                Enemies = [6],
                EnemyTankIds = null!
            }),
            "reject null bot tank ID array");

        check(
            Rejects(new BotSetup
            {
                Allies = [],
                Enemies = [],
                EnemyTankIds = [10000077]
            }),
            "reject fixed tank without a corresponding bot");

        check(
            Rejects(new BotSetup
            {
                Allies = [],
                Enemies = [7],
                EnemyTankIds = [10000077]
            }),
            "fixed selection still enforces bot level bounds");
    }

    private static bool Rejects(BotSetup setup)
    {
        try
        {
            setup.Validate();
            return false;
        }
        catch (ArgumentException)
        {
            return true;
        }
    }
}