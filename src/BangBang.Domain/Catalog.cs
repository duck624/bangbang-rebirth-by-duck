using System.Text.Json;

namespace BangBang.Domain;

public sealed record TankStats(decimal Hp, decimal Attack, decimal Armor, decimal Penetration,
    decimal Speed, decimal Range, int FireIntervalMs);
public sealed record SkillReference(int Id, string Name, string Description, int? CooldownMs, string PortStatus);
public sealed record TankDefinition(int Id, string Name, int Level, TankStats Stats, string? Icon,
    bool TrainingEnabled, IReadOnlyList<SkillReference> Skills);
public sealed record ContentCatalog(int SchemaVersion, string Source, string SourceCommit, DateTimeOffset ImportedAt,
    IReadOnlyList<TankDefinition> Tanks, IReadOnlyList<string> PendingModules);
public sealed record SourceRect(float X, float Y, float Width, float Height);
public sealed record TrainingArena(int Width, int Height, IReadOnlyList<SourceRect> Walls)
{
    // Deliberate empty lab geometry. Native map art/layout is imported separately,
    // but NEVER treated as a playable original map before collision validation.
    public static TrainingArena Lab { get; } = new(1280, 720, []);
}

public static class CombatMath
{
    // Matches combat_math.py V1 K300 for this narrowly scoped baseline only.
    // Decimal has ~28 digits versus Python's 60; do not claim universal parity.
    public static decimal PhysicalDamage(decimal raw, decimal armor, decimal penetration)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(raw);
        ArgumentOutOfRangeException.ThrowIfNegative(penetration);
        decimal effective = armor < 0 ? armor : Math.Max(0, armor - penetration);
        decimal factor = effective >= 0 ? 300m / (300m + effective) : 2m - 300m / (300m - effective);
        return Math.Round(raw * factor, 3, MidpointRounding.AwayFromZero);
    }
}

public static class CatalogJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web) { WriteIndented = true };
}
