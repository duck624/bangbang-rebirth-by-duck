using System.Text.Json;
using BangBang.Domain;

static class CombatMathChecks
{
    private static SourceDecimal D(JsonElement value) => SourceDecimal.Parse(value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText());
    private static SourceDecimal P(JsonElement value, string key) => D(value.GetProperty(key));
    private static SourceDecimal[] Array(JsonElement value, string key) => value.GetProperty(key).EnumerateArray().Select(D).ToArray();
    public static void Run(string root, Action<bool, string> check)
    {
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tests", "fixtures", "python-combat-math-golden.json")));
        int total = 0;
        foreach (var vector in fixture.RootElement.GetProperty("vectors").EnumerateArray())
        {
            var x = vector.GetProperty("input"); var e = vector.GetProperty("expected");
            void Eq(SourceDecimal actual, JsonElement expected) { if (actual != D(expected)) throw new Exception($"Math vector {total}: {actual} != {expected}"); }
            switch (vector.GetProperty("kind").GetString())
            {
                case "damage":
                    Eq(SourceCombatMath.Damage(P(x, "raw"), new()
                    {
                        School = x.GetProperty("school").GetString()!, Armor = P(x, "armor"), ReductionPercent = P(x, "reduction_pct"),
                        ReductionFlat = P(x, "reduction_flat"), PenetrationPercent = P(x, "penetration_pct"), PenetrationFlat = P(x, "penetration_flat"),
                        SourceConditionMultiplier = P(x, "source_condition_multiplier"), TargetClassMultiplier = P(x, "target_class_multiplier"),
                        OutgoingBonus = P(x, "outgoing_bonus"), IncomingBonus = P(x, "incoming_bonus"), Reductions = Array(x, "reductions"),
                        CanCritical = true, Critical = x.GetProperty("critical").GetBoolean(), Immune = x.GetProperty("immune").GetBoolean(),
                        InverseArmor = x.GetProperty("inverse_armor").GetBoolean(), ArmorConstant = P(x, "armor_constant")
                    }), e); break;
                case "heal":
                    {
                        var actual = SourceCombatMath.Heal(P(x, "raw"), P(x, "hp"), P(x, "max_hp"), P(x, "outgoing_bonus"), P(x, "incoming_bonus"), Array(x, "wound_reductions"));
                        Eq(actual.Potential, e.GetProperty("potential_heal")); Eq(actual.Effective, e.GetProperty("effective_heal"));
                        Eq(actual.HpAfter, e.GetProperty("hp_after")); Eq(actual.Overheal, e.GetProperty("overheal")); break;
                    }
                case "hit":
                    {
                        SourceShield Shield(JsonElement s) => new(s.GetProperty("shield_id").GetString()!, P(s, "remaining"), s.GetProperty("school").GetString()!, s.GetProperty("expires_ms").GetInt64());
                        var actual = SourceCombatMath.ApplyDamage(P(x, "amount"), P(x, "hp"), x.GetProperty("shields").EnumerateArray().Select(Shield), x.GetProperty("school").GetString()!, x.GetProperty("now_ms").GetInt64());
                        Eq(actual.Potential, e.GetProperty("potential_damage")); Eq(actual.Absorbed, e.GetProperty("shield_absorbed")); Eq(actual.HpLoss, e.GetProperty("hp_loss"));
                        Eq(actual.HpAfter, e.GetProperty("hp_after")); Eq(actual.Overkill, e.GetProperty("overkill"));
                        if (actual.Killed != e.GetProperty("killed").GetBoolean() || !actual.Shields.SequenceEqual(e.GetProperty("shields").EnumerateArray().Select(Shield)) ||
                            !actual.Broken.SequenceEqual(e.GetProperty("broken_shield_ids").EnumerateArray().Select(s => s.GetString()!))) throw new Exception("Shield ordering/result differs at vector " + total);
                        break;
                    }
                case "charges":
                    {
                        int maximum = x.GetProperty("maximum").GetInt32();
                        var actual = new SourceCharges(maximum, maximum, x.GetProperty("recharge").GetInt64()).Spend(x.GetProperty("gap").GetInt64()).Advance(x.GetProperty("elapsed").GetInt64());
                        long? remaining = e.GetProperty("remaining_ms").ValueKind == JsonValueKind.Null ? null : e.GetProperty("remaining_ms").GetInt64();
                        if (actual.Available != e.GetProperty("available").GetInt32() || actual.RemainingMs != remaining || actual.GapMs != e.GetProperty("gap_remaining_ms").GetInt64()) throw new Exception("Charge vector differs " + total);
                        break;
                    }
                case "decimal":
                    { var a = P(x, "a"); var b = P(x, "b"); Eq(a + b, e.GetProperty("add")); Eq(a * b, e.GetProperty("mul")); Eq(a / b, e.GetProperty("div")); break; }
                default: throw new Exception("Unknown math vector");
            }
            total++;
        }
        check(total == 706, "706 Python arithmetic vectors: 60-digit operations, armor/damage, ordered shields, healing and charges");
        check(SourceDecimal.Parse("-1.0005").Quantize() == SourceDecimal.Parse("-1.001") && SourceDecimal.Parse("1.0005").Quantize() == SourceDecimal.Parse("1.001"), "source rounding uses half-up for both signs");
        check(SourceCombatMath.SplitTotal(SourceDecimal.Parse("1.001"), 3).SequenceEqual(new[] { ".334", ".334", ".333" }.Select(SourceDecimal.Parse)), "split damage preserves rounded total without losing milli-HP");
        check(SourceCombatMath.SplitTotal(SourceDecimal.Parse("1e40"), 3).Aggregate((SourceDecimal)0, (a, b) => a + b) == SourceDecimal.Parse("1e40"), "large source damage allocation does not truncate to Int64");
        check(SourceCombatMath.Cooldown(999, [SourceDecimal.Parse(".333")]) == 667 && SourceCombatMath.FireInterval(1000, [10]) == 334,
            "source cooldown/attack speed caps and ceiling rounding");
        check(SourceCombatMath.Heal(500, 0, 1000).HpAfter == 0 && SourceCombatMath.HealConversion(100, SourceDecimal.Parse("1.25")) == 125,
            "healing cannot revive and lifesteal may exceed 100 percent when declared");
        var types = SourceCombatMath.ActiveSkinTypes("tank", new[] { 2, 3, 4, 5 }.Select(q => new OwnedSourceSkin("tank", q, true, true)));
        check(types.SetEquals([1, 2, 3, 4, 11, 12, 13, 14]), "all source skin tiers and collection thresholds");
        var bonus = SourceCombatMath.SkinBonuses("tank", types, [new("tank", 11, 1, "stat_modifier", 1, 1, 50), new("tank", 12, 2, "stat_modifier", 1, 2, SourceDecimal.Parse(".1")), new("tank", 13, 3, "born_buff_reference", BuffId: "10")]);
        check(bonus.Flat[1] == 50 && bonus.Percent[1] == SourceDecimal.Parse(".1") && bonus.Buffs.SequenceEqual(["10"]), "source skin bonuses count each active row once");
        bool blocked = false; try { SourceCombatMath.Damage(100, new() { School = "true", Critical = true, CanCritical = true }); } catch (ArgumentException) { blocked = true; }
        check(blocked, "true damage cannot accidentally receive critical or armor stage");
    }
}
