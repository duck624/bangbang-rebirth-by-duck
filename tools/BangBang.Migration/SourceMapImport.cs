using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;

internal static class SourceMapImport
{
    public static void Run(string sourceDirectory, string projectDirectory)
    {
        string source = Path.GetFullPath(sourceDirectory), project = Path.GetFullPath(projectDirectory);
        if (!File.Exists(Path.Combine(project, "BangBang.sln")) || source == project) throw new ArgumentException("Use the separate C# project.");
        string target = Path.Combine(project, "client", "reference", "battle-maps-source.json");
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = Path.Combine(source, "data", "bangbang.sqlite3"), Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        db.Open(); using var transaction = db.BeginTransaction(deferred: true); using var command = db.CreateCommand(); command.Transaction = transaction;
        // Strict static key namespace only. Never select personal settings, accounts, sessions, saves or captured packets.
        command.CommandText = "SELECT name,value FROM settings WHERE name GLOB 'battle_map_[0-9]*' OR name='map101_walls' ORDER BY name";
        var maps = new JsonObject(); var hashes = new JsonObject();
        JsonArray? map101 = null;
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                string name = reader.GetString(0);
                if (name == "map101_walls") { map101 = JsonNode.Parse(reader.GetString(1))!.AsArray(); continue; }
                string id = name[11..];
                if (!int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out int map) || map <= 0 || id != map.ToString(CultureInfo.InvariantCulture))
                    throw new InvalidDataException("Non-static map key refused.");
                string raw = reader.GetString(1); using var doc = JsonDocument.Parse(raw); var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object || root.GetProperty("width").GetInt32() is < 1 or > 32000 || root.GetProperty("height").GetInt32() is < 1 or > 32000 ||
                    root.GetProperty("walls").ValueKind != JsonValueKind.Array || root.GetProperty("movement_walls").ValueKind != JsonValueKind.Array)
                    throw new InvalidDataException("Invalid source map geometry.");
                maps.Add(id, JsonNode.Parse(raw)); hashes.Add(id, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(raw))));
            }
        }
        if (map101 is not null)
        {
            var rectangles = map101.Select(n => n!.AsArray().Select(x => x!.GetValue<double>()).ToArray()).ToArray();
            double left = rectangles.Where(r => r[0] == 0 && r[1] == 0 && r[3] == 936).Max(r => r[2]);
            double right = rectangles.Where(r => r[2] == 1440 && r[1] == 0 && r[3] == 936).Min(r => r[0]);
            double top = rectangles.Where(r => r[1] == 0 && r[0] <= left && r[2] >= right).Max(r => r[3]);
            double bottom = rectangles.Where(r => r[3] == 936 && r[0] <= left && r[2] >= right).Min(r => r[1]);
            var definition = new JsonObject { ["width"] = 1440, ["height"] = 936, ["bounds"] = new JsonArray(left + 36, top + 36, right - 36, bottom - 36),
                ["walls"] = map101.DeepClone(), ["movement_walls"] = map101.DeepClone(),
                ["spawns"] = JsonNode.Parse("{\"1\":[[444,612]],\"2\":[[780,804]]}"), ["respawns"] = JsonNode.Parse("{\"1\":[[444,612]],\"2\":[[780,804]]}"),
                ["npcs"] = new JsonArray(), ["robos"] = new JsonArray() };
            maps["101"] = definition;
            hashes["101"] = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(map101.ToJsonString())));
        }
        if (maps.Count == 0) throw new InvalidDataException("No source map definitions found.");
        var result = new JsonObject { ["schema"] = 1, ["source"] = "settings/battle_map_<id>; static geometry only", ["sourceValueSha256"] = hashes, ["maps"] = maps };
        string staging = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        File.WriteAllText(staging, result.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        File.Move(staging, target, true); transaction.Commit();
        Console.WriteLine($"Imported {maps.Count} static source map definitions; no player data or source writes.");
    }
}
