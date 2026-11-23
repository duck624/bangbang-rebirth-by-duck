using System.Text.Json;
using BangBang.Domain;
using BangBang.Infrastructure;

static class ZoroDuelChecks
{
    // Reuse only immutable source tables/indexes, never actors, clocks, RNG or arena state.
    // Hundreds of independent traces otherwise reparse the same template files each time.
    private static readonly Dictionary<string, (SourceCombatData Data, SourceMaps Maps)> Content = new(StringComparer.OrdinalIgnoreCase);
    private static (SourceCombatData Data, SourceMaps Maps) References(string root)
    {
        if (Content.TryGetValue(root, out var cached)) return cached;
        var tables = new SourceTables(Path.Combine(root, "content", "templates"));
        return Content[root] = (new SourceCombatData(tables), new SourceMaps(Path.Combine(root, "client", "reference", "battle-maps-source.json"), tables));
    }
    public static void Run(string root, Action<bool, string> check, string kit = "zoro", bool withBuilds = false, bool edge = false)
    {
        var (data, maps) = References(root); var map = new SourceBattleMap(maps.Get(101));
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests", "fixtures", "python-" + kit + (edge ? "-edge" : "") + (withBuilds ? "-builds" : "") + "-duel-golden.json"))); int count = 0;
        FrozenAttribute Attr(JsonElement a) => new(a[0].GetInt32(), a[1].GetInt32(), SourceDecimal.Parse(a[2].GetString()!));
        var build = withBuilds ? doc.RootElement.GetProperty("build") : default;
        var crystals = withBuilds ? build.GetProperty("crystals").EnumerateArray().Select(Attr).ToArray() : null;
        var military = withBuilds ? new MilitaryBuild(455, build.GetProperty("military").GetProperty("rank").GetInt32(), "", build.GetProperty("military").GetProperty("attributes").EnumerateArray().Select(Attr).ToArray()) : null;
        int TankId(string name) => name switch { "zoro" => 10000077, "ichigo" => 10000064, "gundam" => 10000019, "ironman" => 10000001, "panda" => 10000003, "chopper" => 10000029, "teddy" => 10000032, "pea" => 10000033, "captain" => 10000031, "groot" => 10000002, "spider" => 10000008, "ghost" => 10000038, "thor" => 10000039, "pikachu" => 10000047, "legolas" => 10000041, "giong" => 10000043, "assassin" => 10000048, "sontinh" => 10000051, "thachsanh" => 10000063, "panther" => 10000100, "sponge" => 10000045, "scorpion" => 10000069, "starlord" => 10000089, "natsu" => 10000090, "mermaid" => 10000065, "ox" => 10000103, "hikari" => 10000107, "firegod" => 10000105, "chudu" => 10000112, "hulu" => 10000037, "athena" => 10000085, "hulk" => 10000034, "baymax" => 10000073, "timehunter" => 10000050, "pegasus" => 10000035, "phoenix" => 10000059, "transformer" => 10000049, "diaochan" => 10000074, "thuytinh" => 10000079, "superman" => 10000053, "medusa" => 10000058, "joker" => 10000071, "fox" => 10000086, "falcon" => 10000104, "wukong" => 10000036, "luffy" => 10000046, "edwina" => 10000066, "zhaoyun" => 10000067, "lubu" => 10000075, "mikasa" => 10000078, "gilgamesh" => 10000088, "kirito" => 10000096, "mulan" => 10000099, "sniper" => 10000101, "saitama" => 10000102, "songoku" => 10000042, "swordgod" => 10000081, "minion" => 10000060, "optimus" => 10000062, "nezha" => 10000082, "naruto" => 10000044, "angel" => 10000061, "deadpool" => 10000070, "kaneki" => 10000076, "hades" => 10000092, "sasuke" => 10000093, "pumpkin" => 10000052, "kurumi" => 10000095, "darkknight" => 10000030, "wolf" => 10000040, "shadowblade" => 10000108, "stonegod" => 10000109, "aquaman" => 10000110, "nightwing" => 10000114, "apocalypse" => 10000072, "strange" => 10000083, "simayi" => 10000098, "elsa" => 10000106, "tsubasa" => 10000111, "laclongquan" => 10000094, "magneto" => 10000097, "timegoddess" => 10000113, "erlang" => 10000087, "quanvu" => 10000056, "zhuge" => 10000084, "noel" => 10000054, "dracula" => 10000057, "doraemon" => 10000080, "caocao" => 10000091, "daredevil" => 10000115, "kakashi" => 10000055, _ => throw new ArgumentException("Unknown fixture kit") };
        var actorKits = doc.RootElement.TryGetProperty("actor_kits", out var names) ? names.EnumerateArray().Select(n => n.GetString()!).ToArray() : [kit, kit];
        var info = new[] { 1, 2 }.Select(id => new SourceActorInfo(id, 30000000 + id, kit + " " + id, TankId(actorKits[id - 1]), 6, doc.RootElement.TryGetProperty("actor_camps", out var camps) ? camps[id - 1].GetInt32() : id, doc.RootElement.TryGetProperty("actor_spawns", out var spawns) && spawns.ValueKind == JsonValueKind.Array ? new MapPoint(spawns[id - 1][0].GetDouble(), spawns[id - 1][1].GetDouble()) : map.Spawn(id), Crystals: crystals, Military: military)).ToArray();
        double[] tape = doc.RootElement.TryGetProperty("random_values", out var randomValues) && randomValues.ValueKind == JsonValueKind.Array
            ? randomValues.EnumerateArray().Select(v => v.GetDouble()).ToArray() : [.5]; int randomCalls = 0;
        var arena = new SourceBattleArena(map, data, info, 1000, SourceKitRegistry.Create,
            () => tape[randomCalls++ % tape.Length]);
        foreach (var vector in doc.RootElement.GetProperty("traces").EnumerateArray())
        {
            long now = vector.GetProperty("time").GetInt64(); int owner = vector.GetProperty("actor").GetInt32(); int slot = vector.GetProperty("slot").GetInt32();
            var aim = vector.GetProperty("aim"); int targetId = vector.TryGetProperty("target", out var target) ? target.GetInt32() : 3 - owner;
            string operation = vector.TryGetProperty("operation", out var op) ? op.GetString()! : "cast";
            if (operation == "cast") arena.Cast(owner, slot, new(aim[0].GetDouble(), aim[1].GetDouble()), targetId, now);
            else
            {
                arena.Advance(now); var actor = arena.Actor(owner)!; var enemy = arena.Actor(3 - owner)!; var value = vector.GetProperty("value");
                switch (operation)
                {
                    case "interrupt": actor.Kit.Interrupt(now); break;
                    case "aim": actor.Kit.CacheAim(new(value[0].GetDouble(), value[1].GetDouble()), now); break;
                    case "damage": enemy.Damage(actor, SourceDecimal.Parse(value.GetProperty("raw").GetString()!), now, school: value.GetProperty("school").GetString()!); break;
                    case "buff": enemy.Buff(value.GetInt32(), now, actor); break;
                    case "move": arena.Move(owner, actor.PositionAt(now), value.GetInt32(), now); break;
                    case "remove": actor.RemoveBuff(value.GetInt32(), now); break;
                    case "place": actor.Position = new(value[0].GetDouble(), value[1].GetDouble()); actor.Motion = null; break;
                    case "motion": var dest = value.GetProperty("dest"); actor.SetMotion(actor.PositionAt(now), new(dest[0].GetDouble(), dest[1].GetDouble()), value.GetProperty("speed").GetInt32(), now, 0); break;
                    case "advance": break;
                    default: throw new Exception("Unknown source scenario operation");
                }
            }
            foreach (var e in vector.GetProperty("expected").EnumerateArray())
            {
                var a = arena.Actor(e.GetProperty("id").GetInt32())!; string state = $"trace{count}, time{now}, actor{a.Id}";
                void Equal(bool condition, string field) { if (!condition) throw new Exception($"{kit} {state}: {field}"); }
                Equal(a.Hp == SourceDecimal.Parse(e.GetProperty("hp").GetString()!), $"HP actual{a.Hp} expected{e.GetProperty("hp")}");
                Equal(a.Generation == e.GetProperty("generation").GetInt32(), "generation");
                var position = e.GetProperty("position"); Equal(a.PositionAt(now) == new MapPoint(position[0].GetDouble(), position[1].GetDouble()), "position");
                Equal(a.Speed(now) == e.GetProperty("speed").GetInt32() && a.FireInterval(now) == e.GetProperty("interval").GetInt32(),
                    $"speed/fire interval actual{a.Speed(now)}/{a.FireInterval(now)}, expected{e.GetProperty("speed")}/{e.GetProperty("interval")}; buffs:{string.Join(',', a.Buffs.Active(now).Select(b => b.Template + ":" + b.End))}");
                foreach (var cooldown in e.GetProperty("cooldowns").EnumerateObject())
                    Equal(a.Cooldowns[int.Parse(cooldown.Name, System.Globalization.CultureInfo.InvariantCulture)] == cooldown.Value.GetInt64(), $"cooldown {cooldown.Name} actual{a.Cooldowns[int.Parse(cooldown.Name)]} expected{cooldown.Value.GetInt64()}");
                var props = a.Kit.Status(a.Info.TankId is 10000077 or 10000048 or 10000069 or 10000074 ? 2 : a.Info.TankId is 10000029 or 10000008 or 10000047 or 10000103 or 10000085 or 10000035 or 10000049 or 10000076 or 10000040 or 10000114 or 10000106 or 10000056 ? 10 : 1, now); Equal(props.Count == e.GetProperty("charges").GetInt32() && props.NextCharge == e.GetProperty("nextCharge").GetInt64(), "charges/refill");
                if (e.TryGetProperty("mp", out var mp)) Equal(a.Mp == mp.GetInt32() && a.Hidden == e.GetProperty("hidden").GetBoolean() && a.Immune == e.GetProperty("immune").GetBoolean(), "MP/form protection");
                if (e.TryGetProperty("shields", out var shields))
                {
                    var expectedShields = shields.EnumerateArray().ToArray(); Equal(a.Shields.Count == expectedShields.Length, "shield count");
                    for (int i = 0; i < expectedShields.Length; i++)
                        Equal(a.Shields[i].Id == expectedShields[i].GetProperty("template").GetString() && a.Shields[i].Remaining == SourceDecimal.Parse(expectedShields[i].GetProperty("remaining").GetString()!) &&
                            a.Shields[i].ExpiresMs == expectedShields[i].GetProperty("end").GetInt64(), "shield amount/lifetime");
                }
                if (e.TryGetProperty("max_hp", out var maximumHp)) Equal(a.MaxHp == SourceDecimal.Parse(maximumHp.GetString()!), "max HP/form health pool");
                if (e.TryGetProperty("stats", out var stats))
                    foreach (var stat in stats.EnumerateObject()) Equal(a.Stat(stat.Name, now) == SourceDecimal.Parse(stat.Value.GetString()!), $"stat {stat.Name} actual{a.Stat(stat.Name, now)} expected{stat.Value}");
                if (e.TryGetProperty("hotbar", out var hotbar)) foreach (var h in hotbar.EnumerateArray()) { var actual = a.Kit.Status(h[1].GetInt32(), now); Equal(actual == new SkillStatus(h[0].GetInt32(), h[1].GetInt32(), h[2].GetInt32(), h[3].GetInt64(), h[4].GetInt64()), $"hotbar slot{actual.Slot} actual{actual} expected{h}"); }
                var buffs = a.Buffs.Active(now).OrderBy(b => b.Template).ToArray(); var expectedBuffs = e.GetProperty("buffs").EnumerateArray().ToArray();
                Equal(buffs.Length == expectedBuffs.Length, $"buff count {buffs.Length}/{expectedBuffs.Length} actual:{string.Join(',', buffs.Select(b => b.Template))} expected:{string.Join(',', expectedBuffs.Select(b => b.GetProperty("template")))}");
                for (int i = 0; i < buffs.Length; i++)
                    Equal(buffs[i].Template == expectedBuffs[i].GetProperty("template").GetInt32() && buffs[i].End == expectedBuffs[i].GetProperty("end").GetInt64() &&
                        buffs[i].Stacks == expectedBuffs[i].GetProperty("stacks").GetInt32() && buffs[i].Caster == expectedBuffs[i].GetProperty("caster").GetInt32(), $"buff actual{buffs[i]} expected{expectedBuffs[i]}");
            }
            if (vector.TryGetProperty("npcs", out var npcs))
            {
                var liveNpcs = arena.Actors.Where(a => a.Alive && a.Info.Summon is not null).ToArray(); var expectedNpcs = npcs.EnumerateArray().ToArray();
                if (liveNpcs.Length != expectedNpcs.Length) throw new Exception($"{kit} trace{count}: NPC count {liveNpcs.Length}/{expectedNpcs.Length}");
                for (int i = 0; i < liveNpcs.Length; i++)
                {
                    var a = liveNpcs[i]; var e = expectedNpcs[i]; var pos = e.GetProperty("position");
                    if (a.Info.Summon!.Template != e.GetProperty("template").GetInt32() || a.Info.Summon.Owner != e.GetProperty("owner").GetInt32() || a.Camp != e.GetProperty("camp").GetInt32() || a.Hp != SourceDecimal.Parse(e.GetProperty("hp").GetString()!) || a.MaxHp != SourceDecimal.Parse(e.GetProperty("max_hp").GetString()!) || a.PositionAt(now) != new MapPoint(pos[0].GetDouble(), pos[1].GetDouble())) throw new Exception($"{kit} trace{count}: NPC state actualHP{a.Hp} expected{e.GetProperty("hp")}");
                    foreach (var stat in e.GetProperty("stats").EnumerateObject()) if (a.Stat(stat.Name, now) != SourceDecimal.Parse(stat.Value.GetString()!)) throw new Exception($"{kit} trace{count}: NPC stat {stat.Name}");
                    var buffs = a.Buffs.Active(now).OrderBy(b => b.Template).ToArray(); var expected = e.GetProperty("buffs").EnumerateArray().ToArray();
                    if (buffs.Length != expected.Length) throw new Exception($"{kit} trace{count}: NPC buffs count");
                    for (int b = 0; b < buffs.Length; b++) if (buffs[b].Template != expected[b].GetProperty("template").GetInt32() || buffs[b].End != expected[b].GetProperty("end").GetInt64() || buffs[b].Stacks != expected[b].GetProperty("stacks").GetInt32() || (buffs[b].Caster == a.Id ? 0 : buffs[b].Caster) != expected[b].GetProperty("caster").GetInt32()) throw new Exception($"{kit} trace{count}: NPC buff {buffs[b].Template}");
                }
            }
            if (vector.TryGetProperty("objects", out var objects))
            {
                var live = arena.Objects.Values.OrderBy(o => o.Template).ThenBy(o => o.Owner).ThenBy(o => o.Position.X).ThenBy(o => o.Position.Y).ToArray();
                var expectedObjects = objects.EnumerateArray().ToArray();
                if (live.Length != expectedObjects.Length) throw new Exception($"{kit} trace{count}: live object count {live.Length}/{expectedObjects.Length}");
                for (int i = 0; i < live.Length; i++)
                {
                    var expected = expectedObjects[i]; var pos = expected.GetProperty("position");
                    if (live[i].Template != expected.GetProperty("template").GetInt32() || live[i].Owner != expected.GetProperty("owner").GetInt32() || live[i].Camp != expected.GetProperty("camp").GetInt32() || live[i].Position != new MapPoint(pos[0].GetDouble(), pos[1].GetDouble()))
                        throw new Exception($"{kit} trace{count}: object identity/position/camp");
                }
            }
            if (vector.TryGetProperty("random_calls", out var calls) && calls.GetInt32() != randomCalls) throw new Exception($"{kit} trace{count}: RNG consumption {randomCalls}/{calls.GetInt32()}");
            if (vector.TryGetProperty("ready", out var ready))
                for (int i = 0; i < info.Length; i++) if (arena.Actors[i].Kit.CastLocked != ready[i].GetBoolean()) throw new Exception($"{kit} trace{count}: windup");
            arena.Drain(); count++;
        }
        check(count == (doc.RootElement.TryGetProperty("borrow_fixture", out var bf) && bf.GetBoolean() ? 69 : edge && new[] { "laclongquan", "magneto", "timegoddess", "quanvu", "zhuge", "erlang", "noel", "dracula", "doraemon", "caocao", "daredevil", "kakashi" }.Contains(kit) ? 30 : edge && new[] { "nezha", "naruto", "angel", "deadpool", "kaneki", "hades", "sasuke", "pumpkin", "kurumi", "darkknight", "wolf", "shadowblade", "stonegod", "aquaman", "nightwing", "apocalypse", "strange", "simayi", "elsa", "tsubasa" }.Contains(kit) ? kit switch { "nezha" => 36, "naruto" => 40, "angel" => 40, "deadpool" => 37, "kaneki" => 36, "hades" => 40, "sasuke" => 37, "pumpkin" => 39, "kurumi" => 38, "darkknight" => 38, "wolf" => 38, "shadowblade" => 37, "stonegod" => 37, "aquaman" => 42, "nightwing" => 38, "apocalypse" => 40, "strange" => 39, "simayi" => 36, "elsa" => 41, "tsubasa" => 37, _ => throw new Exception("Missing batch79 scenario count") } : edge && new[] { "mikasa", "gilgamesh", "kirito", "mulan", "sniper", "saitama", "songoku", "swordgod", "minion", "optimus" }.Contains(kit) ? kit switch { "mikasa" => 23, "gilgamesh" => 23, "kirito" => 24, "mulan" => 24, "sniper" => 25, "saitama" => 24, "songoku" => 24, "swordgod" => 24, "minion" => 23, _ => 45 } : edge && new[] { "superman", "medusa", "joker", "fox", "falcon", "wukong", "luffy", "edwina", "zhaoyun", "lubu" }.Contains(kit) ? kit switch { "superman" => 21, "medusa" => 24, "joker" => 21, "fox" => 23, "falcon" => 25, "wukong" => 22, "luffy" => 23, "edwina" => 22, "zhaoyun" => 24, _ => 22 } : kit is "hulu-summons" or "joker-summons" or "minion-summons" ? 20 : edge ? kit == "ironman" ? 15 : kit == "pea" ? 17 : kit == "groot" ? 21 : kit == "spider" ? 23 : kit is "ghost" or "thor" or "pikachu" ? 25 : kit == "legolas" ? 24 : kit == "giong" ? 24 : kit == "assassin" ? 26 : kit == "sontinh" ? 28 : kit == "thachsanh" ? 24 : kit == "panther" ? 20 : kit == "sponge" ? 18 : kit == "scorpion" ? 16 : kit is "starlord" or "natsu" ? 19 : kit == "mermaid" ? 19 : kit == "ox" ? 20 : kit == "hikari" ? 18 : kit == "firegod" ? 22 : kit == "chudu" ? 21 : kit == "hulu" ? 20 : kit == "athena" ? 21 : kit == "hulk" ? 19 : kit == "baymax" ? 19 : kit == "timehunter" ? 24 : kit == "pegasus" ? 20 : kit == "phoenix" ? 20 : kit == "transformer" ? 18 : kit == "diaochan" ? 18 : kit == "thuytinh" ? 20 : kit is "chopper" or "teddy" ? 12 : 14 : kit == "zoro" ? 252 : 324), $"{count} actual Python {kit}{(edge ? " interruption/shield/death/aim" : " duel")} checkpoints {(withBuilds ? "with frozen military/crystal/regen/vamp" : "without builds")} match HP, motion, charges, cooldowns, buffs and lifetimes");
    }
}
