using System.Text.Json;
using BangBang.Application;
using BangBang.Domain;
using BangBang.Infrastructure;

static class BattleWireChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests", "fixtures", "python-battle-wire-golden.json")));
        int count = 0;
        foreach (var vector in fixture.RootElement.GetProperty("vectors").EnumerateArray())
        {
            var x = vector.GetProperty("input"); int N(string key) => x.GetProperty(key).GetInt32();
            MapPoint P(string key) => new(x.GetProperty(key)[0].GetDouble(), x.GetProperty(key)[1].GetDouble());
            byte[] actual = vector.GetProperty("kind").GetString() switch
            {
                "props" => NativeCombatWire.Props(new(N("skill"), N("slot"), N("count"), x.GetProperty("end").GetUInt64(), x.GetProperty("next_charge").GetUInt64())),
                "move" => NativeCombatWire.Move(N("owner"), P("position"), N("speed"), N("kind")),
                "skill" => NativeCombatWire.Skill(N("owner"), N("skill"), P("start"), P("dest"), N("target"), N("ready")),
                "actor" => NativeCombatWire.Actor(new(N("obj_id"), N("acct_id"), x.GetProperty("name").GetString()!, N("level"), N("camp"), P("position"),
                    N("hp"), N("max_hp"), N("mp"), N("max_mp"), N("shield"), N("battle_level"), N("battle_exp"), N("lives"))),
                "scene" => Scene(),
                _ => throw new Exception("Unknown native battle vector")
            };
            byte[] Scene()
            {
                var a = x.GetProperty("vectors").EnumerateArray().Select(v => v.EnumerateArray().Select(r => Convert.FromHexString(r.GetString()!)).ToArray()).ToArray();
                return NativeCombatWire.Scene(a[0], a[1], a[2], a[3], a[4], a[5], a[6], a[7], a[8]).Payload;
            }
            if (!actual.SequenceEqual(Convert.FromHexString(vector.GetProperty("hex").GetString()!))) throw new Exception("Native battle wire differs at vector " + count); count++;
        }
        check(count == 67, "67 Python battle wire vectors: scene ordering, level6 rings, signed charge counts, uint64 clocks and half-even coordinates");
        var snapshot = new NativeActorSnapshot(1, 20, "Test", 6, 1, new(444, 612), 100, 100, 0, 0);
        var packets = NativeCombatWire.Self(snapshot, 100000, 175, []);
        check(packets.Select(p => p.MessageId).SequenceEqual(new ushort[] { 1550, 1560 }), "out-of-range native fire interval retains lossless S1560 correction after int16 self snapshot");
        var tables = new SourceTables(Path.Combine(root, "content", "templates")); var data = new SourceCombatData(tables); data.Preload();
        var catalog = new FileCatalog(Path.Combine(root, "content", "catalog.json"));
        foreach (var tank in catalog.Catalog.Tanks)
        {
            var stats = data.TankStats(tank.Id, 6); stats["iHp"] = "0";
            if (data.TankStats(tank.Id, 6)["iHp"] == "0") throw new Exception("Caller mutated source stats cache");
        }
        check(true, "all91source tank-stat snapshots are detached and cannot corrupt cached templates");
        var duplicate = tables.Rows("SkillTemplate_table").Where(r => int.TryParse(r.Text("nId"), out _)).GroupBy(r => r.Int("nId")).First(g => g.Count() > 1);
        check(ReferenceEquals(data.Row("SkillTemplate_table", ("nId", duplicate.Key)), duplicate.Last()), "native Skill last-wins duplicate policy preserved");
    }
}
