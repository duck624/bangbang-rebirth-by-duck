using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BalanceOverrideChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        static bool Throws<T>(Action action) where T : Exception
        {
            try { action(); return false; }
            catch (T) { return true; }
        }

        // 1. Policy validation: reject non-whitelisted tables, graphic/asset columns, and invalid numbers.
        check(
            Throws<ArgumentException>(() => BalanceOverridePolicy.RequireTable("TankBaseTemplate_table")),
            "balance overrides: rejects non-whitelisted table TankBaseTemplate_table");
        check(
            Throws<ArgumentException>(() => BalanceOverridePolicy.ValidatePatch("TankUpTemplate_table", new Dictionary<string, string> { ["nExternal"] = "999" })),
            "balance overrides: rejects graphic/M6 column nExternal");
        check(
            Throws<ArgumentException>(() => BalanceOverridePolicy.ValidatePatch("TankUpTemplate_table", new Dictionary<string, string> { ["iHp"] = "0" })),
            "balance overrides: rejects iHp < 1");
        check(
            Throws<ArgumentException>(() => BalanceOverridePolicy.ValidatePatch("TankUpTemplate_table", new Dictionary<string, string> { ["iFireInterv"] = "10" })),
            "balance overrides: rejects iFireInterv < 50ms");
        check(
            Throws<ArgumentException>(() => BalanceOverridePolicy.ValidatePatch("TankUpTemplate_table", new Dictionary<string, string> { ["iAttack"] = "NaN" })),
            "balance overrides: rejects non-finite numeric values");
        check(
            BalanceOverridePolicy.ParseRowKey("TankUpTemplate_table", "nLevel=6; nTankId=10000077").CanonicalKey == "nTankId=10000077;nLevel=6",
            "balance overrides: canonicalizes rowKey column order");

        // 2. SQLite store + SourceTables + SourceCombatData hot-reload + real battle actor stats.
        string tempDb = Path.Combine(Path.GetTempPath(), $"bb-balance-test-{Guid.NewGuid():N}.sqlite3");
        try
        {
            var store = new SqliteBalanceOverrideStore(tempDb);
            store.Initialize();
            var tables = new SourceTables(Path.Combine(root, "content", "templates"), store);
            var data = new SourceCombatData(tables);
            tables.Reload();
            data.Preload();

            var baseZoro = data.TankStats(10000077, 6);
            string origHp = baseZoro["iHp"];
            string origAtk = baseZoro["iAttack"];
            int origCd = data.Row("SkillTemplate_table", ("nId", 351201)).Int("iCoolTime");

            store.Upsert("TankUpTemplate_table", "nTankId=10000077;nLevel=6", new Dictionary<string, string>
            {
                ["iHp"] = "9999",
                ["iAttack"] = "777"
            }, "qa-admin");
            store.Upsert("SkillTemplate_table", "nId=351201", new Dictionary<string, string>
            {
                ["iCoolTime"] = "4200"
            }, "qa-admin");
            store.Upsert("BuffTemplate_table", "nBuffId=351401", new Dictionary<string, string>
            {
                ["iPersistTime"] = "3500"
            }, "qa-admin");

            int loaded = tables.Reload();
            data.Reload();

            var modZoro = data.TankStats(10000077, 6);
            check(
                loaded == 3 && modZoro["iHp"] == "9999" && modZoro["iAttack"] == "777",
                "balance overrides: TankStats reflects DB overrides after Reload()");
            check(
                data.Row("SkillTemplate_table", ("nId", 351201)).Int("iCoolTime") == 4200 &&
                data.Row("BuffTemplate_table", ("nBuffId", 351401)).Int("iPersistTime") == 3500,
                "balance overrides: SkillTemplate and BuffTemplate reflect DB overrides after Reload()");

            // Real SourceBattleArena actor spawned using overridden DB stats!
            var maps = new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables);
            var map = new SourceBattleMap(maps.Get(19));
            var arena = new SourceBattleArena(
                map,
                data,
                [
                    new SourceActorInfo(1, 1001, "ZoroDb", 10000077, 6, 1, map.Spawn(1, 0)),
                    new SourceActorInfo(2, 1002, "Enemy", 10000064, 6, 2, map.Spawn(2, 0), Human: false)
                ],
                1000,
                a => SourceKitRegistry.Create(a),
                () => 0.5,
                a => new SourcePkController(a));
            var zoroActor = arena.Actor(1)!;
            check(
                zoroActor.MaxHp == 9999 && zoroActor.Stat("iAttack", arena.Now) == 777,
                "balance overrides: live SourceBattleArena actor spawns with DB-overridden HP and Attack");

            // Delete overrides -> restores exact baseline JSON stats.
            check(store.Delete("TankUpTemplate_table", "nTankId=10000077;nLevel=6"), "balance overrides: Delete removes TankUp override");
            check(store.Delete("SkillTemplate_table", "nId=351201"), "balance overrides: Delete removes Skill override");
            check(store.Delete("BuffTemplate_table", "nBuffId=351401"), "balance overrides: Delete removes Buff override");
            int afterDelete = tables.Reload();
            data.Reload();
            var restoredZoro = data.TankStats(10000077, 6);
            check(
                afterDelete == 0 &&
                restoredZoro["iHp"] == origHp &&
                restoredZoro["iAttack"] == origAtk &&
                data.Row("SkillTemplate_table", ("nId", 351201)).Int("iCoolTime") == origCd,
                "balance overrides: deleting overrides restores exact JSON baseline");
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (File.Exists(tempDb)) File.Delete(tempDb);
        }
    }
}
