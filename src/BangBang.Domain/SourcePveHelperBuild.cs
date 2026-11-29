namespace BangBang.Domain;

/// <summary>Snapshot trợ thủ khi bắt đầu lượt, không tham chiếu BagItem mutable.</summary>
public sealed record SourcePveHelperBuild(int Version, int MapId, string Uuid, int TemplateId,
    int Level, int Rank, int UpgradeLevel, int UpgradeCost, int RankCost, HelperAttributes Attributes)
{
    public void Validate(int mapId)
    {
        if (Version != 1 || MapId != mapId || SourcePveCatalog.Resolve(mapId).LayoutId != mapId ||
            string.IsNullOrWhiteSpace(Uuid) || TemplateId <= 0 || Level is < 1 or > 255 || Rank is < 0 or > 255 ||
            UpgradeLevel is < 0 or > 255 || UpgradeCost < 0 || RankCost < 0 ||
            new[] { Attributes.Hp, Attributes.Attack, Attributes.Armor, Attributes.Penetration, Attributes.Score }.Any(v => v < 0))
            throw new ArgumentException("Build trợ thủ phụ bản không hợp lệ.");
    }
    internal void Apply(IDictionary<string, SourceDecimal> stats, int mapId)
    {
        Validate(mapId);
        stats["iHp"] += Attributes.Hp;
        foreach (string key in new[] { "iAttack", "iEgAtk" }) stats[key] += Attributes.Attack;
        foreach (string key in new[] { "iArmor", "iEgArmor" }) stats[key] += Attributes.Armor;
        foreach (string key in new[] { "iCentesis", "iEgCtsis" }) stats[key] += Attributes.Penetration;
    }
}
