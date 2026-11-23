using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;

namespace BangBang.Domain;

/// <summary>combat_data.py cache/ambiguity policy. Call Preload before accepting battle inputs.</summary>
public sealed class SourceCombatData(ISourceTables source)
{
    private readonly ConcurrentDictionary<(string Table, string Field), IReadOnlyDictionary<string, SourceRow[]>> _indexes = new();
    private readonly ConcurrentDictionary<string, SourceRow> _matches = new(StringComparer.Ordinal);
    public void Preload()
    {
        foreach (string name in new[] { "TankBase", "TankUp", "TankStrengthen", "Skill", "Effect", "Buff", "AINpc", "AINpcArms", "AINpcLevel" })
            _ = source.Rows(name + "Template_table");
    }
    public SourceRow Row(string table, params (string Field, int Value)[] keys)
    {
        if (table.EndsWith(".xml", StringComparison.Ordinal)) table = table[..^4];
        var ordered = keys.OrderBy(k => k.Field, StringComparer.Ordinal).ToArray();
        string cacheKey = table + ":" + string.Join(';', ordered.Select(k => k.Field + "=" + k.Value.ToString(CultureInfo.InvariantCulture)));
        string name = table;
        return _matches.GetOrAdd(cacheKey, _ =>
        {
            IEnumerable<SourceRow> candidates;
            if (ordered.Length == 0) candidates = source.Rows(name);
            else
            {
                string field = ordered[0].Field;
                var index = _indexes.GetOrAdd((name, field), key => source.Rows(key.Table).GroupBy(r => r.Text(key.Field), StringComparer.Ordinal)
                    .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal));
                candidates = index.GetValueOrDefault(ordered[0].Value.ToString(CultureInfo.InvariantCulture)) ?? [];
            }
            var matches = candidates.Where(r => ordered.All(k => r.Text(k.Field) == k.Value.ToString(CultureInfo.InvariantCulture))).ToArray();
            if (matches.Length == 0) throw new ArgumentException("Thiếu cấu hình chiến đấu: " + name);
            if (matches.Length > 1 && name is not ("SkillTemplate_table" or "BulletExhibit_table")) throw new InvalidDataException("Khóa cấu hình chiến đấu trùng chưa có quy tắc xử lý: " + name);
            return matches[^1];
        });
    }
    public IReadOnlySet<int> BuffEffectTypes(IEnumerable<int> templates) => templates.Select(id => Row("BuffTemplate_table", ("nBuffId", id)).Int("nEffectType")).ToHashSet();
    public Dictionary<string, string> TankStats(int tank, int level, int strength = 0)
    {
        var stats = new Dictionary<string, string>(Row("TankUpTemplate_table", ("nTankId", tank), ("nLevel", level)).Values, StringComparer.Ordinal);
        if (strength != 0)
        {
            var row = Row("TankStrengthenTemplate_table", ("nTankId", tank), ("nTankLevel", level), ("nLevel", strength));
            foreach (var (stat, bonus) in new[] { ("iHp", "nHpValue"), ("iAttack", "nAttackValue"), ("iEgAtk", "nAttackValue") })
                stats[stat] = (BigInteger.Parse(stats.GetValueOrDefault(stat, "0"), CultureInfo.InvariantCulture) +
                    BigInteger.Parse(row.Text(bonus) is "" ? "0" : row.Text(bonus), CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture);
        }
        return stats;
    }
}
