using System.Text.Json;
using BangBang.Domain;

namespace BangBang.Infrastructure;

public sealed partial class SourceMaps
{
    private static IReadOnlyList<SourcePveCommand> ReadPveCommands(JsonElement row, string key) =>
        Array.AsReadOnly(row.TryGetProperty(key, out var scripts) ? scripts.EnumerateArray().Select(c =>
            new SourcePveCommand(c[0].GetInt32(), c[1].GetInt32(), c[2].GetDouble(), c[3].GetString()!)).ToArray() : []);
    private static SourcePveDefinition? ReadPve(JsonElement map)
    {
        if (!map.TryGetProperty("pve_spawns", out var spawns)) return null;
        static IReadOnlyList<T> Rows<T>(JsonElement owner, string key, Func<JsonElement, T> read) =>
            Array.AsReadOnly(owner.TryGetProperty(key, out var rows) ? rows.EnumerateArray().Select(read).ToArray() : []);
        static IReadOnlyList<int> Ints(JsonElement row) => Array.AsReadOnly(row.EnumerateArray().Select(x => x.GetInt32()).ToArray());
        static MapPoint Point(JsonElement row) => new(row[0].GetDouble(), row[1].GetDouble());
        static int Int(JsonElement row, string key, int fallback) => row.TryGetProperty(key, out var v) ? v.GetInt32() : fallback;
        static MapRectangle Rect(JsonElement row) => new(row[0].GetDouble(), row[1].GetDouble(), row[2].GetDouble(), row[3].GetDouble());
        static IReadOnlyList<SourcePveCommand> Commands(JsonElement row) => Rows(row, "scripts", c =>
            new SourcePveCommand(c[0].GetInt32(), c[1].GetInt32(), c[2].GetDouble(), c[3].GetString()!));
        var records = spawns.EnumerateArray().Select((r, index) => new SourcePveSpawn(
            Int(r, "index", index), r.GetProperty("point").GetInt32(), r.GetProperty("wave").GetInt32(),
            r.GetProperty("delay").GetInt32(), r.GetProperty("interval").GetInt32(), Int(r, "repeat", 0),
            Int(r, "logic", 1), Int(r, "camp", 0), Point(r.GetProperty("position")), Ints(r.GetProperty("templates")))).ToArray();
        if (records.Select(r => r.Index).Distinct().Count() != records.Length || records.Where((r, i) => r.Index != i).Any())
            throw new InvalidDataException("Chỉ mục xuất hiện NPC phụ bản không liên tục.");
        var routes = Rows(map, "pve_logics", r => new SourcePveRoute(r.GetProperty("id").GetInt32(),
            Rows(r, "points", p => new SourceRouteNode(p.GetProperty("id").GetInt32(), Ints(p.GetProperty("next"))))));
        if (routes.Count == 0 && map.TryGetProperty("pve_logic", out var logic))
            routes = Array.AsReadOnly(new[] { new SourcePveRoute(1, Array.AsReadOnly(logic.EnumerateArray().Select(p =>
                new SourceRouteNode(p.GetProperty("id").GetInt32(), Ints(p.GetProperty("next")))).ToArray())) });
        MapRectangle? ambush = null;
        if (map.TryGetProperty("pve_ambush_zone", out var a))
            ambush = new(a[0].GetDouble(), a[1].GetDouble(), a[0].GetDouble() + a[2].GetDouble(), a[1].GetDouble() + a[3].GetDouble());
        return new(Array.AsReadOnly(records),
            Rows(map, "pve_waves", r => new SourcePveWave(r.GetProperty("fields").GetInt32(), Commands(r))),
            Rows(map, "pve_zones", r => { var f = r.GetProperty("fields"); return new SourcePveZone(f[0].GetInt32(),
                new(f[1].GetDouble(), f[2].GetDouble(), f[1].GetDouble() + f[3].GetDouble(), f[2].GetDouble() + f[4].GetDouble()), Commands(r)); }),
            routes, Rows(map, "pve_paths", r => new SourceRouteEdge(r.GetProperty("ends")[0].GetInt32(),
                r.GetProperty("ends")[1].GetInt32(), Rows(r, "points", Point))),
            Rows(map, "pve_barriers", r => new SourcePveBarrier(r.GetProperty("point").GetInt32(), Rect(r.GetProperty("rect")))),
            Rows(map, "pve_props", r => new SourcePveProp(Ints(r))),
            Rows(map, "pve_respawns", r => new SourcePveRespawn(r[0].GetInt32(), new(r[1].GetDouble(), r[2].GetDouble()), r[3].GetInt32())), ambush);
    }
}

public static class SourcePveBalanceConfig
{
    public static SourcePveBalanceSettings Read(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path)); var r = doc.RootElement;
        if (r.GetProperty("schema").GetInt32() != 1 || r.GetProperty("npc_armor_curve").GetString() != "source_iK_target_only_v1")
            throw new InvalidDataException("Chính sách cân bằng phụ bản không được hỗ trợ.");
        foreach (var group in r.EnumerateObject().GroupBy(p => p.Name))
            if (group.Count() != 1) throw new InvalidDataException("Cấu hình cân bằng phụ bản trùng khóa.");
        SourceDecimal Read(string key) => SourceDecimal.Parse(r.GetProperty(key).GetString()!);
        int version = r.GetProperty("version").GetInt32();
        var settings = new SourcePveBalanceSettings(version, Read("hp_multiplier"), Read("attack_multiplier"),
            Read("armor_multiplier"), Read("penetration_multiplier"), version == 2 ? Read("enemy_hp_multiplier") : 1,
            version == 2 ? Read("enemy_damage_multiplier") : 1, version == 2 ? r.GetProperty("bomb_puzzles_version").GetInt32() : 0);
        settings.Validate(); return settings;
    }
}
