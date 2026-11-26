using System.Globalization;

namespace BangBang.Domain;

public sealed record BalanceOverrideEntry(
    string TableName,
    string RowKey,
    IReadOnlyDictionary<string, string> Patch,
    string UpdatedBy,
    string UpdatedUtc);

public interface IBalanceOverrideStore
{
    IReadOnlyList<BalanceOverrideEntry> ListAll();
    BalanceOverrideEntry Upsert(string tableName, string rowKey, IReadOnlyDictionary<string, string> patch, string updatedBy);
    bool Delete(string tableName, string rowKey);
}

public sealed record BalanceTableRule(
    string TableName,
    string[] KeyColumns,
    IReadOnlySet<string> EditableColumns);

/// <summary>
/// Strict allowlist of combat/balance columns that may be overridden from the database.
/// Graphic, icon, externalId, and manifest-pinned columns are intentionally excluded.
/// </summary>
public static class BalanceOverridePolicy
{
    public static readonly IReadOnlyDictionary<string, BalanceTableRule> Rules =
        new Dictionary<string, BalanceTableRule>(StringComparer.Ordinal)
        {
            ["TankUpTemplate_table"] = new(
                "TankUpTemplate_table",
                ["nTankId", "nLevel"],
                new HashSet<string>(StringComparer.Ordinal)
                {
                    "iHp", "iMp", "iAttack", "iEgAtk", "iArmor", "iEgArmor",
                    "iCentesis", "iEgCtsis", "iSpeed", "iFireInterv", "nFireRange"
                }),
            ["SkillTemplate_table"] = new(
                "SkillTemplate_table",
                ["nId"],
                new HashSet<string>(StringComparer.Ordinal)
                {
                    "iCoolTime", "iStackCount", "iStackCoolTime", "iRange",
                    "iFlyRange", "iLifeTime", "iReadyTime", "iCostMp", "iMp", "iWidth"
                }),
            ["EffectTemplate_table"] = new(
                "EffectTemplate_table",
                ["nId"],
                new HashSet<string>(StringComparer.Ordinal)
                {
                    "fEffectVal", "nBuildingAmend", "iRecursionVal", "nNextRate"
                }),
            ["BuffTemplate_table"] = new(
                "BuffTemplate_table",
                ["nBuffId"],
                new HashSet<string>(StringComparer.Ordinal)
                {
                    "iPersistTime", "fEffectValA", "iStackAdd", "fTimeEffectValA",
                    "iStackCount", "iCoolTime"
                }),
            ["TankStrengthenTemplate_table"] = new(
                "TankStrengthenTemplate_table",
                ["nTankId", "nTankLevel", "nLevel"],
                new HashSet<string>(StringComparer.Ordinal)
                {
                    "nHpValue", "nAttackValue"
                }),
        };

    public static BalanceTableRule RequireTable(string tableName)
    {
        if (string.IsNullOrWhiteSpace(tableName) || !Rules.TryGetValue(tableName, out var rule))
            throw new ArgumentException($"Bảng '{tableName}' không thuộc danh sách được phép chỉnh cân bằng.");
        return rule;
    }

    public static (string CanonicalKey, IReadOnlyDictionary<string, string> KeyValues) ParseRowKey(string tableName, string rowKey)
    {
        var rule = RequireTable(tableName);
        if (string.IsNullOrWhiteSpace(rowKey) || rowKey.Length > 128)
            throw new ArgumentException("Khóa dòng không hợp lệ.");

        var parts = rowKey.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != rule.KeyColumns.Length)
            throw new ArgumentException($"Khóa dòng cho {tableName} phải gồm đúng: {string.Join(';', rule.KeyColumns.Select(c => c + "=<số>"))}.");

        var parsed = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string part in parts)
        {
            int eq = part.IndexOf('=');
            if (eq <= 0 || eq == part.Length - 1)
                throw new ArgumentException($"Định dạng khóa '{part}' không hợp lệ.");
            string col = part[..eq].Trim();
            string val = part[(eq + 1)..].Trim();
            if (!int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out int num) || num < 0)
                throw new ArgumentException($"Giá trị khóa '{col}={val}' phải là số nguyên không âm.");
            if (!parsed.TryAdd(col, num.ToString(CultureInfo.InvariantCulture)))
                throw new ArgumentException($"Trùng cột khóa '{col}'.");
        }

        foreach (string required in rule.KeyColumns)
            if (!parsed.ContainsKey(required))
                throw new ArgumentException($"Thiếu cột khóa '{required}' cho bảng {tableName}.");

        string canonical = string.Join(';', rule.KeyColumns.Select(c => $"{c}={parsed[c]}"));
        return (canonical, parsed);
    }

    public static string BuildRowKey(BalanceTableRule rule, SourceRow row) =>
        string.Join(';', rule.KeyColumns.Select(c => $"{c}={row.Text(c)}"));

    public static Dictionary<string, string> ValidatePatch(string tableName, IReadOnlyDictionary<string, string> patch)
    {
        var rule = RequireTable(tableName);
        if (patch is null || patch.Count == 0)
            throw new ArgumentException("Bản ghi đè phải có ít nhất 1 cột chỉ số.");

        var clean = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (col, raw) in patch)
        {
            if (!rule.EditableColumns.Contains(col))
                throw new ArgumentException($"Cột '{col}' của bảng {tableName} không được phép chỉnh sửa.");
            if (string.IsNullOrWhiteSpace(raw) || raw.Length > 32)
                throw new ArgumentException($"Giá trị của cột '{col}' không hợp lệ.");
            string trimmed = raw.Trim();
            if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) || !double.IsFinite(d))
                throw new ArgumentException($"Giá trị '{col}={raw}' phải là số hữu hạn.");

            // Columns that can legitimately be negative (e.g. debuff slow/armor shred or iStackCount = -1).
            bool allowNegative = col is "fEffectValA" or "iStackAdd" or "fTimeEffectValA" or "fEffectVal" or "iStackCount" or "iPersistTime";
            if (!allowNegative && d < 0)
                throw new ArgumentException($"Giá trị '{col}={raw}' không được âm.");
            if (col == "iFireInterv" && d < 50)
                throw new ArgumentException("iFireInterv phải >= 50 ms.");
            if (col == "iHp" && d < 1)
                throw new ArgumentException("iHp phải >= 1.");

            clean[col] = trimmed;
        }
        return clean;
    }
}
