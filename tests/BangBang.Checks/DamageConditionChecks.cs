using System.Text.Json;
using BangBang.Domain;

static class DamageConditionChecks
{
    public static void Run(string root, Action<bool, string> check)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests", "fixtures", "python-damage-conditions-golden.json")));
        static SourceDecimal D(JsonElement e) => SourceDecimal.Parse(e.ValueKind == JsonValueKind.String ? e.GetString()! : e.GetRawText());
        static DamageParticipant Actor(JsonElement e)
        {
            var values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(e.GetRawText())!;
            SourceDecimal N(string key) => D(values[key]);
            return new()
            {
                Id = values["id"].GetInt32(), TankId = values["tankId"].GetInt32(), Hp = N("hp"), MaxHp = N("maxHp"), Mp = values["mp"].GetInt32(),
                Buffs = values["buffs"].EnumerateArray().Select(x => x.GetInt32()).ToHashSet(),
                Stacks = JsonSerializer.Deserialize<Dictionary<int, int>>(values["stacks"])!, Sources = JsonSerializer.Deserialize<Dictionary<int, int>>(values["sources"])!,
                BurningCount = values["burningCount"].GetInt32(), SkillDamageMultiplier = N("skillDamageMultiplier"), EscortedBombCart = values["escortedBombCart"].GetBoolean(),
                Armor = N("armor"), EnergyArmor = N("energyArmor"), Penetration = N("penetration"), EnergyPenetration = N("energyPenetration"),
                PercentPenetration = N("percentPenetration"), DamageBonus = N("damageBonus"), PveArmorConstant = N("pveArmorConstant"),
                DamageImmune = values["damageImmune"].GetBoolean(), SpawnSafeUntil = values["spawnSafeUntil"].GetInt64(), PortalSafeUntil = values["portalSafeUntil"].GetInt64()
            };
        }
        int count = 0;
        foreach (var vector in doc.RootElement.GetProperty("vectors").EnumerateArray())
        {
            var x = vector.GetProperty("input"); var e = vector.GetProperty("expected"); bool B(string key) => x.GetProperty(key).GetBoolean();
            var actual = SourceDamageConditions.Options(Actor(vector.GetProperty("source")), Actor(vector.GetProperty("target")), x.GetProperty("school").GetString()!,
                B("basic"), 1000, B("periodic"), B("ignore_armor"), B("inverse_armor"), B("ignore_reductions"));
            // Source's coefficient stage runs in Python's ambient28 context; arithmetic kernel is60.
            // Compare nonterminating intermediate coefficients to24decimal places and final HP packet EXACTLY.
            void Eq(SourceDecimal a, string key)
            { if (a.Quantize(24) != D(e.GetProperty(key)).Quantize(24)) throw new Exception($"Damage condition{count} {key}: {a} != {e.GetProperty(key)}"); }
            Eq(actual.Armor, "armor"); Eq(actual.ArmorConstant, "armor_constant"); Eq(actual.ReductionPercent, "reduction_pct"); Eq(actual.PenetrationFlat, "penetration_flat");
            Eq(actual.PenetrationPercent, "penetration_pct"); Eq(actual.SourceConditionMultiplier, "source_condition_multiplier"); Eq(actual.IncomingBonus, "incoming_bonus");
            var reductions = e.GetProperty("reductions").EnumerateArray().Select(D).ToArray();
            if (actual.Immune != e.GetProperty("immune").GetBoolean() || actual.Reductions.Count != reductions.Length ||
                actual.Reductions.Where((a, i) => a.Quantize(24) != reductions[i].Quantize(24)).Any()) throw new Exception("Damage reduction order/provenance mismatch at " + count);
            if (SourceCombatMath.Damage(SourceDecimal.Parse("123.456"), actual) != D(vector.GetProperty("damage"))) throw new Exception("Final damage packet mismatch at " + count);
            count++;
        }
        check(count == 1500, "1500 Python damage-condition vectors preserve ordered buff reductions, owner provenance, armor bypass and immunity; final damage exact");
    }
}
