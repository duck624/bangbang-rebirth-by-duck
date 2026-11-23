using System.Globalization;
using System.Text.Json;
using BangBang.Application;
using BangBang.Domain;

namespace BangBang.Infrastructure;

/// <summary>Static geometry only; exported once, never opens the Python database during play.</summary>
public sealed class SourceMaps : ISourceMaps
{
    private readonly IReadOnlyDictionary<int, SourceMapDefinition> _maps;
    public IReadOnlyList<int> Ids { get; }
    public SourceMaps(string path, ISourceTables tables)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var mapData = document.RootElement.GetProperty("maps").EnumerateObject().ToDictionary(p=>int.Parse(p.Name,CultureInfo.InvariantCulture),p=>p.Value.Clone());
        string bossPath=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!,"../../content/maps/world-boss-40002.json"));
        if(File.Exists(bossPath))
        {
            byte[] bytes=File.ReadAllBytes(bossPath);
            if(!Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).Equals("030a19ca33a817ec503061c457787807c7be6f8de4d360e34be4509eec7f795b",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("World Boss geometry SHA differs from source pin.");
            using var boss=JsonDocument.Parse(bytes);mapData.Add(40002,boss.RootElement.Clone());
        }
        var maps = new Dictionary<int, SourceMapDefinition>();
        static MapRectangle Rectangle(JsonElement value)
        { var a = value.EnumerateArray().Select(x => x.GetDouble()).ToArray(); if (a.Length != 4 || a.Any(v => !double.IsFinite(v)) || a[2] < a[0] || a[3] < a[1]) throw new InvalidDataException("Invalid map rectangle."); return new(a[0], a[1], a[2], a[3]); }
        static IReadOnlyDictionary<int, IReadOnlyList<MapPoint>> Points(JsonElement value) => value.EnumerateObject().ToDictionary(p => int.Parse(p.Name, CultureInfo.InvariantCulture),
            p => (IReadOnlyList<MapPoint>)Array.AsReadOnly(p.Value.EnumerateArray().Select(a => new MapPoint(a[0].GetDouble(), a[1].GetDouble())).ToArray()));
        foreach (var property in mapData)
        {
            int id = property.Key; var m = property.Value; var objects = new List<MapRectangle>();var npcs=new List<SourceMapNpc>();
            foreach (var npc in m.GetProperty("npcs").EnumerateArray())
            {
                bool scriptOnly=npc.TryGetProperty("script_only",out var script)&&script.GetBoolean();
                var row = SourceRules.Require(tables, "NpcTemplate_table", ("nTemplateId", npc.GetProperty("template").GetInt32()));
                int type = row.Int("iType"), width = row.Int("iWidth"), height = row.Int("iHeight");
                double x = npc.GetProperty("x").GetDouble(), y = npc.GetProperty("y").GetDouble();
                var rect=new MapRectangle(x-width/2d,y-height/2d,x+width/2d,y+height/2d);
                bool Flag(string key)=>npc.TryGetProperty(key,out var v)&&v.GetBoolean();
                IReadOnlyList<int> List(string key)=>Array.AsReadOnly(npc.TryGetProperty(key,out var v)?v.EnumerateArray().Select(e=>e.GetInt32()).ToArray():[]);
                SourceMapExplosion? explosion=npc.TryGetProperty("explosion",out var ex)?new(SourceDecimal.Parse(ex.GetProperty("damage").GetRawText()),ex.GetProperty("radius").GetDouble()):null;
                npcs.Add(new(npc.GetProperty("instance").GetInt32(),npc.GetProperty("template").GetInt32(),new(x,y),npc.GetProperty("camp").GetInt32(),npc.GetProperty("hp").GetInt32(),type,rect,
                    Flag("base"),scriptOnly,Flag("pve_gate"),Flag("pve_ambush"),npc.TryGetProperty("spider_nest",out var nest)?nest.GetInt32():0,explosion,
                    npc.TryGetProperty("skill_damage_multiplier",out var multiplier)?SourceDecimal.Parse(multiplier.GetRawText()):1,List("removes"),List("unlocks")));
                if(id==70&&scriptOnly||type is 51 or 52 or 53||width==0||height==0)continue;
                objects.Add(rect);
            }
            if (m.TryGetProperty("pve_barriers", out var barriers)) objects.AddRange(barriers.EnumerateArray().Select(b => Rectangle(b.GetProperty("rect"))));
            var definition = new SourceMapDefinition(id, m.GetProperty("width").GetInt32(), m.GetProperty("height").GetInt32(), Rectangle(m.GetProperty("bounds")),
                Array.AsReadOnly(m.GetProperty("walls").EnumerateArray().Select(Rectangle).ToArray()),
                Array.AsReadOnly(m.GetProperty("movement_walls").EnumerateArray().Select(Rectangle).ToArray()), Array.AsReadOnly(objects.ToArray()),
                Points(m.GetProperty("spawns")), Points(m.GetProperty("respawns")),new(Array.AsReadOnly(npcs.ToArray()),
                    Array.AsReadOnly(m.TryGetProperty("flags",out var flags)?flags.EnumerateArray().Select(f=>new SourceFlagDefinition(f.GetProperty("index").GetInt32(),new(f.GetProperty("position")[0].GetDouble(),f.GetProperty("position")[1].GetDouble()),f.GetProperty("camp").GetInt32(),f.GetProperty("locked").GetInt32(),f.GetProperty("capture_ms").GetInt32(),f.GetProperty("score").GetInt32())).ToArray():[]),
                    Array.AsReadOnly(m.TryGetProperty("portals",out var portals)?portals.EnumerateArray().Select(p=>new SourcePortalDefinition(p.GetProperty("index").GetInt32(),new(p.GetProperty("position")[0].GetDouble(),p.GetProperty("position")[1].GetDouble()),p.GetProperty("radius").GetInt32(),p.GetProperty("state").GetInt32(),p.GetProperty("cooldown_ms").GetInt32(),Array.AsReadOnly(p.GetProperty("destinations").EnumerateArray().Select(d=>d.GetInt32()).ToArray()))).ToArray():[]),
                    Array.AsReadOnly(m.TryGetProperty("air_drops",out var drops)?drops.EnumerateArray().Select(p=>new MapPoint(p[0].GetDouble(),p[1].GetDouble())).ToArray():[])));
            maps.Add(id, definition);
        }
        _maps = new System.Collections.ObjectModel.ReadOnlyDictionary<int, SourceMapDefinition>(maps); Ids = Array.AsReadOnly(maps.Keys.Order().ToArray());
    }
    public SourceMapDefinition Get(int id) => _maps.GetValueOrDefault(id) ?? throw new ArgumentException("Thiếu cấu hình geometry nguồn cho map này.");
}
