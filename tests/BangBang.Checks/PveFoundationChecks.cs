using System.Text.Json;
using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class PveFoundationChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        var tables = new SourceTables(Path.Combine(root, "content/templates"));
        var data = new SourceCombatData(tables);
        var maps = new SourceMaps(Path.Combine(root, "client/reference/battle-maps-source.json"), tables);
        var inventory = new SourceMapInventory(Path.Combine(root, "content/maps/source-map-catalog.json"));
        var settings = SourcePveBalanceConfig.Read(Path.Combine(root, "content/maps/pve-balance-source.json"));
        using var raw = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "client/reference/battle-maps-source.json")));
        using var fixtures = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests/fixtures/pve-foundation-source.json")));
        foreach (var hash in fixtures.RootElement.GetProperty("tableSha256").EnumerateObject())
            check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(Path.Combine(root, "content/templates", hash.Name + ".json"))))
                .Equals(hash.Value.GetString(), StringComparison.OrdinalIgnoreCase), "PvE source balance static table pin " + hash.Name);
        check(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(Path.Combine(root, "content/maps/pve-balance-source.json")))).Equals(
            fixtures.RootElement.GetProperty("sourceSha256").GetProperty("pve_balance_config.json").GetString(), StringComparison.OrdinalIgnoreCase), "PvE source balance config bytes remain exact");
        check(SourcePveCatalog.Stages.Count == 49 && SourcePveCatalog.RequestIds.Count == 93, "PvE catalog preserves49layouts44hard aliases");
        check(!NativeBattleSession.MapIds.Intersect(SourcePveCatalog.RequestIds).Any(), "PvE foundation never silently enables unfinished native controllers");
        // Combat factories are internal building blocks, not permission to enter an unfinished public mode.
        foreach (int mapId in SourcePveCatalog.RequestIds.Append(40002))
        {
            var room = new MatchRoom(888888, "PvE closed guard", mapId, 3, 4, 1);
            room.Add(new RoomPlayer(1, "Guard A", 0, new() { TankId = 10000064, Level = 6 }, 0), 1);
            room.Add(new RoomPlayer(2, "Guard B", 0, new() { TankId = 10000077, Level = 6 }, 0), 2);
            bool rejected = false;
            try { NativeBattleSession.Preflight(room); }
            catch (InvalidOperationException) { rejected = true; }
            check(rejected, $"PvE public preflight rejects pending request{mapId} even with two valid tank owners");
        }
        foreach (var stage in SourcePveCatalog.Stages)
        {
            var entry = inventory.Resolve(stage.MapId);
            var pve = maps.Get(stage.MapId).Script!.Pve!;
            var r = raw.RootElement.GetProperty("maps").GetProperty(stage.MapId.ToString(System.Globalization.CultureInfo.InvariantCulture));
            int Count(string name) => r.TryGetProperty(name, out var a) ? a.GetArrayLength() : 0;
            check(entry.Family == "pve" && entry.Name == stage.Name && entry.CityId == stage.CityId && stage.Chapter is >= 1 and <= 9,
                $"PvE{stage.MapId}: exact source name/city/chapter");
            check(pve.Spawns.Count == Count("pve_spawns") && pve.Waves.Count == Count("pve_waves") && pve.Zones.Count == Count("pve_zones") &&
                pve.Props.Count == Count("pve_props") && pve.Barriers.Count == Count("pve_barriers") && pve.Respawns.Count == Count("pve_respawns") && pve.Paths.Count == Count("pve_paths"),
                $"PvE{stage.MapId}: all authored rule collections loaded without dropping records");
            var records = r.GetProperty("pve_spawns").EnumerateArray().ToArray();
            check(pve.Spawns.Select((s, i) => s.Point == records[i].GetProperty("point").GetInt32() && s.DelaySeconds == records[i].GetProperty("delay").GetInt32() &&
                s.IntervalSeconds == records[i].GetProperty("interval").GetInt32() && s.Templates.SequenceEqual(records[i].GetProperty("templates").EnumerateArray().Select(v => v.GetInt32()))).All(x => x),
                $"PvE{stage.MapId}: source spawn ordering, negative trigger delays and templates retained");
            check(pve.Zones.All(z => double.IsFinite(z.Area.Left) && z.Area.Right >= z.Area.Left && z.Area.Bottom >= z.Area.Top) &&
                (stage.MapId == 201 ? pve.AmbushArea is not null && pve.Routes.Count == 1 : pve.Routes.Count == Count("pve_logics")),
                $"PvE{stage.MapId}: trigger rectangle dimensions and routes preserved");
        }
        int npcRows = 0;
        foreach (var c in fixtures.RootElement.GetProperty("cases").EnumerateArray())
        {
            int request = c.GetProperty("request").GetInt32(); var balance = new SourcePveBalance(data, request, settings);
            var entry = inventory.Resolve(request);
            check(balance.Request.LayoutId == entry.LayoutId && balance.Request.Difficulty == entry.Difficulty && balance.Quality == c.GetProperty("quality").GetInt32() &&
                balance.RecommendedPower == c.GetProperty("recommended").GetInt32() && balance.MinimumPower == c.GetProperty("minimum").GetInt32(),
                $"PvE request{request}: exact canonical request, quality and source helper recommendation");
            foreach (var n in c.GetProperty("npcs").EnumerateArray())
            {
                int template = n.GetProperty("template").GetInt32(), camp = n.GetProperty("camp").GetInt32();
                var stats = balance.Stats(template, camp);
                check(n.GetProperty("stats").EnumerateObject().All(p => stats[p.Name] == SourceDecimal.Parse(p.Value.GetString()!)) &&
                    balance.ArmorConstant(template) == SourceDecimal.Parse(n.GetProperty("armor").GetString()!) &&
                    balance.EnemyMultiplier(template, camp, true) == SourceDecimal.Parse(n.GetProperty("outgoing").GetString()!),
                    $"PvE request{request} NPC{template} camp{camp}: all stats/iK/outgoing match unmodified Python");
                npcRows++;
            }
        }
        check(npcRows > 1000, "PvE balance covers every spawned template for normal/hard and hostile/friendly camps");
        foreach (int invalid in new[] { 0, 101, 40002, 5201, 999999 })
        {
            bool rejected = false; try { SourcePveCatalog.Resolve(invalid); } catch (ArgumentException) { rejected = true; }
            check(rejected, $"PvE rejects unknown or special request{invalid}; world boss is not solo fallback");
        }
        foreach (var invalid in new[] { settings with { Hp = 0 }, settings with { EnemyDamage = 17 }, settings with { Version = 3 }, settings with { BombPuzzlesVersion = 0 } })
        {
            bool rejected = false; try { new SourcePveBalance(data, 201, invalid); } catch (ArgumentException) { rejected = true; }
            check(rejected, "PvE rejects unsupported frozen config before constructing a run");
        }
        check(SourcePkRules.Maps.All(id => maps.Get(id).Script!.Pve is null), "PvE typed loader leaves PvP script scope intact");
    }
}
