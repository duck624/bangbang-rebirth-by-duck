using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Text.Json;
using BangBang.Domain;

namespace BangBang.Infrastructure;

/// <summary>
/// Static template tables layered with optional database balance overrides, cached in RAM.
/// Never queries PostgreSQL or SQLite during a combat tick; call Reload() only on startup or admin save.
/// </summary>
public sealed class SourceTables : ISourceTables
{
    private readonly string _directory;
    private readonly IBalanceOverrideStore? _overrideStore;
    private readonly ConcurrentDictionary<string, IReadOnlyList<SourceRow>> _baseCache = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, IReadOnlyList<SourceRow>> _effectiveCache = new(StringComparer.Ordinal);
    private volatile IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>> _overrides =
        new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>>(StringComparer.Ordinal);

    public SourceTables(string directory, IBalanceOverrideStore? overrideStore = null)
    {
        _directory = directory;
        _overrideStore = overrideStore;
    }

    public IReadOnlyList<SourceRow> BaseRows(string table)
    {
        if (table.Length > 100 || table.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
            throw new ArgumentException("Invalid table key.");
        return _baseCache.GetOrAdd(table, name =>
        {
            var rows = JsonSerializer.Deserialize<List<Dictionary<string, string>>>(File.ReadAllText(Path.Combine(_directory, name + ".json")))
                ?? throw new InvalidDataException("Empty source table.");
            var source = Array.AsReadOnly(rows.Select(r => new SourceRow(new ReadOnlyDictionary<string, string>(r))).ToArray());
            return name == "ItemTemplate_table" ? SourceItemOverlay.Apply(this, source) : source;
        });
    }

    public IReadOnlyList<SourceRow> Rows(string table)
    {
        if (table.Length > 100 || table.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
            throw new ArgumentException("Invalid table key.");
        return _effectiveCache.GetOrAdd(table, name =>
        {
            var baseRows = BaseRows(name);
            var snapshot = _overrides;
            if (!snapshot.TryGetValue(name, out var tableOverrides) || tableOverrides.Count == 0 ||
                !BalanceOverridePolicy.Rules.TryGetValue(name, out var rule))
            {
                return baseRows;
            }

            var merged = new SourceRow[baseRows.Count];
            for (int i = 0; i < baseRows.Count; i++)
            {
                var row = baseRows[i];
                string key = BalanceOverridePolicy.BuildRowKey(rule, row);
                if (!tableOverrides.TryGetValue(key, out var patch) || patch.Count == 0)
                {
                    merged[i] = row;
                    continue;
                }
                var copy = new Dictionary<string, string>(row.Values, StringComparer.Ordinal);
                foreach (var (col, val) in patch)
                    copy[col] = val;
                merged[i] = new SourceRow(new ReadOnlyDictionary<string, string>(copy));
            }
            return Array.AsReadOnly(merged);
        });
    }

    /// <summary>Loads all balance overrides from the configured store into RAM and rebuilds effective table views.</summary>
    public int Reload()
    {
        if (_overrideStore is null)
        {
            _overrides = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>>(StringComparer.Ordinal);
            _effectiveCache.Clear();
            return 0;
        }

        var entries = _overrideStore.ListAll();
        var grouped = new Dictionary<string, Dictionary<string, IReadOnlyDictionary<string, string>>>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            if (!BalanceOverridePolicy.Rules.ContainsKey(entry.TableName)) continue;
            var (canonical, _) = BalanceOverridePolicy.ParseRowKey(entry.TableName, entry.RowKey);
            var cleanPatch = BalanceOverridePolicy.ValidatePatch(entry.TableName, entry.Patch);
            if (!grouped.TryGetValue(entry.TableName, out var byKey))
                grouped[entry.TableName] = byKey = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
            byKey[canonical] = cleanPatch;
        }

        var frozen = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>>(grouped.Count, StringComparer.Ordinal);
        foreach (var (table, byKey) in grouped)
            frozen[table] = byKey;

        _overrides = frozen;
        _effectiveCache.Clear();
        return entries.Count;
    }
}
