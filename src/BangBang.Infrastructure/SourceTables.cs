using System.Collections.Concurrent;
using System.Text.Json;
using BangBang.Domain;

namespace BangBang.Infrastructure;

/// <summary>Immutable static tables, cached before use. Never used to read SQLite during a combat tick.</summary>
public sealed class SourceTables(string directory) : ISourceTables
{
    private readonly ConcurrentDictionary<string, IReadOnlyList<SourceRow>> _cache = new(StringComparer.Ordinal);
    public IReadOnlyList<SourceRow> Rows(string table)
    {
        if (table.Length > 100 || table.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_')) throw new ArgumentException("Invalid table key.");
        return _cache.GetOrAdd(table, name =>
        {
            var rows = JsonSerializer.Deserialize<List<Dictionary<string, string>>>(File.ReadAllText(Path.Combine(directory, name + ".json")))
                ?? throw new InvalidDataException("Empty source table.");
            var source = Array.AsReadOnly(rows.Select(r => new SourceRow(new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(r))).ToArray());
            return name == "ItemTemplate_table" ? SourceItemOverlay.Apply(this, source) : source;
        });
    }
}
