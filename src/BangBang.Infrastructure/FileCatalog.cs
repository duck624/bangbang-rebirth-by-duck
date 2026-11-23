using System.Text.Json;
using BangBang.Application;
using BangBang.Domain;

namespace BangBang.Infrastructure;

public sealed class FileCatalog : IContentRepository
{
    public ContentCatalog Catalog { get; }
    private readonly Dictionary<int, TankDefinition> _tanks;
    public FileCatalog(string path)
    {
        Catalog = JsonSerializer.Deserialize<ContentCatalog>(File.ReadAllText(path), CatalogJson.Options)
            ?? throw new InvalidDataException("Empty content catalog.");
        if (Catalog.SchemaVersion != 1) throw new InvalidDataException("Unsupported catalog schema.");
        _tanks = Catalog.Tanks.ToDictionary(t => t.Id);
        if (_tanks.Count == 0 || _tanks.Values.Any(t => t.Level != 6 || t.Stats.Hp <= 0 || t.Stats.Attack <= 0 ||
            t.Stats.Speed <= 0 || t.Stats.Range <= 0 || t.Stats.FireIntervalMs <= 0))
            throw new InvalidDataException("Invalid imported level-6 stats.");
    }
    public TankDefinition GetTank(int tankId) => _tanks.TryGetValue(tankId, out var tank) ? tank : throw new KeyNotFoundException("Tank not found.");
}
