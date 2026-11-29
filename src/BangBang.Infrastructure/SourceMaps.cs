using System.Globalization;
using System.Text.Json;
using BangBang.Application;
using BangBang.Domain;

namespace BangBang.Infrastructure;

/// <summary>Static geometry only; exported once, never opens the Python database during play.</summary>
public sealed partial class SourceMaps : ISourceMaps
{
    private readonly IReadOnlyDictionary<int, SourceMapDefinition> _maps;
    public IReadOnlyList<int> Ids { get; }
    public SourceMaps(string path, ISourceTables tables)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var mapData = document.RootElement.GetProperty("maps").EnumerateObject().ToDictionary(p => int.Parse(p.Name, CultureInfo.InvariantCulture), p => p.Value.Clone());
        string bossPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, "../../content/maps/world-boss-40002.json"));
        if (File.Exists(bossPath))
        {
            byte[] bytes = File.ReadAllBytes(bossPath);
            if (!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).Equals("030a19ca33a817ec503061c457787807c7be6f8de4d360e34be4509eec7f795b", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("World Boss geometry SHA differs from source pin.");
            using var boss = JsonDocument.Parse(bytes); mapData.Add(40002, boss.RootElement.Clone());
        }
        var maps = new Dictionary<int, SourceMapDefinition>();
        static MapRectangle Rectangle(JsonElement value)
        { var a = value.EnumerateArray().Select(x => x.GetDouble()).ToArray(); if (a.Length != 4 || a.Any(v => !double.IsFinite(v)) || a[2] < a[0] || a[3] < a[1]) throw new InvalidDataException("Invalid map rectangle."); return new(a[0], a[1], a[2], a[3]); }
        static IReadOnlyDictionary<int, IReadOnlyList<MapPoint>> Points(JsonElement value) => value.EnumerateObject().ToDictionary(p => int.Parse(p.Name, CultureInfo.InvariantCulture),
            p => (IReadOnlyList<MapPoint>)Array.AsReadOnly(p.Value.EnumerateArray().Select(a => new MapPoint(a[0].GetDouble(), a[1].GetDouble())).ToArray()));
        static MapPoint Point(JsonElement v) => new(v[0].GetDouble(), v[1].GetDouble());
        static IReadOnlyList<SourceRobotDefinition> Robots(JsonElement map, string key, bool wave) => Array.AsReadOnly(map.TryGetProperty(key, out var rows) ? rows.EnumerateArray().Select(r => new SourceRobotDefinition(
            r.GetProperty("template").GetInt32(), r.GetProperty("camp").GetInt32(), Point(r.GetProperty("position")), r.GetProperty("point").GetInt32(),
            Array.AsReadOnly(r.GetProperty("paths").EnumerateArray().Select(e => new SourceRouteEdge(e.GetProperty("ends")[0].GetInt32(), e.GetProperty("ends")[1].GetInt32(), Array.AsReadOnly(e.GetProperty("points").EnumerateArray().Select(Point).ToArray()))).ToArray()),
            Array.AsReadOnly(r.GetProperty("logic").EnumerateArray().Select(n => new SourceRouteNode(n.GetProperty("id").GetInt32(), Array.AsReadOnly(n.GetProperty("next").EnumerateArray().Select(i => i.GetInt32()).ToArray()))).ToArray()), wave,
            wave ? r.GetProperty("begin_seconds").GetInt32() : 0, wave ? r.GetProperty("interval_seconds").GetInt32() : 0)).ToArray() : []);
        foreach (var property in mapData)
        {
            int id = property.Key; var m = property.Value; var objects = new List<MapRectangle>(); var npcs = new List<SourceMapNpc>();
            foreach (var npc in m.GetProperty("npcs").EnumerateArray())
            {
                bool scriptOnly = npc.TryGetProperty("script_only", out var script) && script.GetBoolean();
                var row = SourceRules.Require(tables, "NpcTemplate_table", ("nTemplateId", npc.GetProperty("template").GetInt32()));
                int type = row.Int("iType"), width = row.Int("iWidth"), height = row.Int("iHeight");
                double x = npc.GetProperty("x").GetDouble(), y = npc.GetProperty("y").GetDouble();
                var rect = new MapRectangle(x - width / 2d, y - height / 2d, x + width / 2d, y + height / 2d);
                bool Flag(string key) => npc.TryGetProperty(key, out var v) && v.GetBoolean();
                IReadOnlyList<int> List(string key) => Array.AsReadOnly(npc.TryGetProperty(key, out var v) ? v.EnumerateArray().Select(e => e.GetInt32()).ToArray() : []);
                SourceMapExplosion? explosion = npc.TryGetProperty("explosion", out var ex) ? new(SourceDecimal.Parse(ex.GetProperty("damage").GetRawText()), ex.GetProperty("radius").GetDouble()) : null;
                npcs.Add(new(npc.GetProperty("instance").GetInt32(), npc.GetProperty("template").GetInt32(), new(x, y), npc.GetProperty("camp").GetInt32(), npc.GetProperty("hp").GetInt32(), type, rect,
                    Flag("base"), scriptOnly, Flag("pve_gate"), Flag("pve_ambush"), npc.TryGetProperty("spider_nest", out var nest) ? nest.GetInt32() : 0, explosion,
                    npc.TryGetProperty("skill_damage_multiplier", out var multiplier) ? SourceDecimal.Parse(multiplier.GetRawText()) : 1, List("removes"), List("unlocks"), ReadPveCommands(npc, "pve_scripts")));
                if (id == 70 && scriptOnly || type is 51 or 52 or 53 || width == 0 || height == 0) continue;
                objects.Add(rect);
            }
            if (m.TryGetProperty("pve_barriers", out var barriers)) objects.AddRange(barriers.EnumerateArray().Select(b => Rectangle(b.GetProperty("rect"))));
            var definition = new SourceMapDefinition(id, m.GetProperty("width").GetInt32(), m.GetProperty("height").GetInt32(), Rectangle(m.GetProperty("bounds")),
                Array.AsReadOnly(m.GetProperty("walls").EnumerateArray().Select(Rectangle).ToArray()),
                Array.AsReadOnly(m.GetProperty("movement_walls").EnumerateArray().Select(Rectangle).ToArray()), Array.AsReadOnly(objects.ToArray()),
                Points(m.GetProperty("spawns")), Points(m.GetProperty("respawns")), new(Array.AsReadOnly(npcs.ToArray()),
                    Array.AsReadOnly(m.TryGetProperty("flags", out var flags) ? flags.EnumerateArray().Select(f => new SourceFlagDefinition(f.GetProperty("index").GetInt32(), new(f.GetProperty("position")[0].GetDouble(), f.GetProperty("position")[1].GetDouble()), f.GetProperty("camp").GetInt32(), f.GetProperty("locked").GetInt32(), f.GetProperty("capture_ms").GetInt32(), f.GetProperty("score").GetInt32())).ToArray() : []),
                    Array.AsReadOnly(m.TryGetProperty("portals", out var portals) ? portals.EnumerateArray().Select(p => new SourcePortalDefinition(p.GetProperty("index").GetInt32(), new(p.GetProperty("position")[0].GetDouble(), p.GetProperty("position")[1].GetDouble()), p.GetProperty("radius").GetInt32(), p.GetProperty("state").GetInt32(), p.GetProperty("cooldown_ms").GetInt32(), Array.AsReadOnly(p.GetProperty("destinations").EnumerateArray().Select(d => d.GetInt32()).ToArray()))).ToArray() : []),
                    Array.AsReadOnly(m.TryGetProperty("air_drops", out var drops) ? drops.EnumerateArray().Select(p => new MapPoint(p[0].GetDouble(), p[1].GetDouble())).ToArray() : []),
                    Array.AsReadOnly(new[] { ("totems", SourceObjectiveKind.Totem), ("barns", SourceObjectiveKind.Barn), ("cows", SourceObjectiveKind.Cow), ("energy_towers", SourceObjectiveKind.Energy), ("electric_towers", SourceObjectiveKind.Electric), ("bomb_carts", SourceObjectiveKind.BombCart) }.SelectMany(pair => m.TryGetProperty(pair.Item1, out var values) ? values.EnumerateArray().Select(v => new SourceObjectiveDefinition(pair.Item2, v.GetProperty("template").GetInt32(), v.GetProperty("camp").GetInt32(), new(v.GetProperty("position")[0].GetDouble(), v.GetProperty("position")[1].GetDouble()), Array.AsReadOnly(v.TryGetProperty("route", out var route) ? route.EnumerateArray().Select(p => new MapPoint(p[0].GetDouble(), p[1].GetDouble())).ToArray() : []), v.TryGetProperty("barn_camp", out var barn) ? barn.GetInt32() : 0)) : Enumerable.Empty<SourceObjectiveDefinition>()).ToArray())));
            definition = definition with
            {
                Script = definition.Script! with
                {
                    Pve = ReadPve(m),
                    Robots = Array.AsReadOnly(Robots(m, "robos", false).Select(r => id == 1 ? r with { Role = SourceRobotRole.Chief } : r).ToArray()),
                    Mascots = Array.AsReadOnly(Robots(m, "mascots", false).Select(r => r with { Role = SourceRobotRole.Mascot }).ToArray()),
                    SpiderNests = Array.AsReadOnly(Robots(m, "spider_nests", false).Select(r => r with { Role = SourceRobotRole.Spider }).ToArray()),
                    Bushes = m.TryGetProperty("bushes", out var bushes) ? bushes.EnumerateObject().ToDictionary(p => int.Parse(p.Name, CultureInfo.InvariantCulture), p => p.Value.GetInt32()) : new Dictionary<int, int>(),
                    BaseWaves = Robots(m, "base_waves", true),
                    Winds = Array.AsReadOnly(m.TryGetProperty("tornadoes", out var winds) ? winds.EnumerateArray().Select(w => new SourceWindDefinition(w.GetProperty("template").GetInt32(), Point(w.GetProperty("position")), w.GetProperty("spawn_ms").GetInt32(), Array.AsReadOnly(w.GetProperty("route").EnumerateArray().Select(Point).ToArray()))).ToArray() : [])
                }
            };
            maps.Add(id, definition);
        }
        _maps = new System.Collections.ObjectModel.ReadOnlyDictionary<int, SourceMapDefinition>(maps); Ids = Array.AsReadOnly(maps.Keys.Order().ToArray());
    }
    public SourceMapDefinition Get(int id) => _maps.GetValueOrDefault(id) ?? throw new ArgumentException("Thiếu cấu hình geometry nguồn cho map này.");
}
