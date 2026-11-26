using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;

namespace BangBang.Domain;

/// <summary>combat_data.py cache/ambiguity policy. Call Preload before accepting battle inputs.</summary>
public sealed class SourceCombatData(ISourceTables source)
{
    private static readonly IReadOnlySet<int> EmptyIntSet = new HashSet<int>();
    private readonly ConcurrentDictionary<(string Table, string Field), IReadOnlyDictionary<string, SourceRow[]>> _indexes = new();
    private readonly ConcurrentDictionary<string, SourceRow> _matches = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(string Table, string Field, int Value), SourceRow> _singleMatches = new();
    private readonly ConcurrentDictionary<(string Table, string F1, int V1, string F2, int V2), SourceRow> _pairMatches = new();
    private readonly ConcurrentDictionary<int, int> _buffEffectTypes = new();
    public void Preload()
    {
        foreach (string name in new[] { "TankBase", "TankUp", "TankStrengthen", "Skill", "Effect", "Buff", "AINpc", "AINpcArms", "AINpcLevel" })
            _ = source.Rows(name + "Template_table");
    }
    /// <summary>Clears cached lookups after database balance overrides are updated; never call during an active match tick.</summary>
    public void Reload()
    {
        _indexes.Clear();
        _matches.Clear();
        _singleMatches.Clear();
        _pairMatches.Clear();
        _buffEffectTypes.Clear();
        Preload();
    }
    public SourceRow Row(string table, (string Field, int Value) key)
    {
        if (table.EndsWith(".xml", StringComparison.Ordinal)) table = table[..^4];
        return _singleMatches.GetOrAdd((table, key.Field, key.Value), k => Row(k.Table, new[] { (k.Field, k.Value) }));
    }
    public SourceRow Row(string table, (string Field, int Value) key1, (string Field, int Value) key2)
    {
        if (table.EndsWith(".xml", StringComparison.Ordinal)) table = table[..^4];
        return _pairMatches.GetOrAdd((table, key1.Field, key1.Value, key2.Field, key2.Value),
            k => Row(k.Table, new[] { (k.F1, k.V1), (k.F2, k.V2) }));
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
    internal int BuffEffectType(int id) =>
        _buffEffectTypes.GetOrAdd(id, buffId => Row("BuffTemplate_table", ("nBuffId", buffId)).Int("nEffectType"));
    public IReadOnlySet<int> BuffEffectTypes(IEnumerable<int> templates)
    {
        if (templates is IReadOnlyCollection<int> { Count: 0 }) return EmptyIntSet;
        HashSet<int>? set = null;
        foreach (int id in templates) { set ??= []; set.Add(BuffEffectType(id)); }
        return set ?? EmptyIntSet;
    }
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
