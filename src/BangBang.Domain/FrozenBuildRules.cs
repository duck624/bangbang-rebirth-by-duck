namespace BangBang.Domain;

public sealed record FrozenAttribute(int Attribute, int ValueType, SourceDecimal Value);
public sealed record MilitaryBuild(int Stars, int Rank, string Name, IReadOnlyList<FrozenAttribute> Attributes);
public sealed record HelperAttributes(int Hp, int Attack, int Armor, int Penetration, int Score);

/// <summary>military_rank.py, boosters.attributes, crystals.battle_build: freeze before combat, no DB during ticks.</summary>
public sealed class FrozenBuildRules
{
    private readonly ISourceTables _tables;
    private readonly CrystalRules _crystals;
    private readonly HelperRules _helpers;
    private readonly IReadOnlyDictionary<int, FrozenAttribute[]> _attributeGroups;
    private readonly (int Stars, int Rank, string Name, FrozenAttribute[] Attrs)[] _ranks;
    private static readonly IReadOnlyDictionary<int, string[]> MilitaryFlat = new Dictionary<int, string[]>
    { [1] = ["iAttack", "iEgAtk"], [3] = ["iCentesis", "iEgCtsis"], [6] = ["iArmor"], [7] = ["iEgArmor"], [12] = ["iHp"] };
    private static readonly IReadOnlyDictionary<int, string[]> CrystalFlat = new Dictionary<int, string[]>
    { [2] = ["iArmor", "iEgArmor"], [4] = ["iAttack"], [5] = ["iEgAtk"], [6] = ["iArmor"], [7] = ["iEgArmor"], [8] = ["iCentesis"], [9] = ["iEgCtsis"], [12] = ["iHp"] };
    public FrozenBuildRules(ISourceTables tables, CrystalRules crystals, HelperRules helpers)
    {
        _tables = tables; _crystals = crystals; _helpers = helpers;
        _attributeGroups = tables.Rows("CrystalAttrTemplate_table").GroupBy(r => r.Int("nAttrGroupId")).ToDictionary(g => g.Key,
            g => g.Select(r => new FrozenAttribute(r.Int("nAttrType"), r.Int("nValueType"), SourceDecimal.Parse(r.Text("fAttrValue")))).ToArray());
        _ranks = tables.Rows("MilitaryRankTemplate_table").Select(r =>
        {
            var attrs = new[] { "nAttrGroupId", "nSpecAttrGroupId" }.Select(key => r.Int(key)).Where(id => id != 0)
                .SelectMany(id => _attributeGroups.GetValueOrDefault(id) ?? throw new InvalidDataException("Thiếu nhóm chỉ số quân hàm.")).ToArray();
            if (attrs.Any(a => !(a.ValueType == 1 && MilitaryFlat.ContainsKey(a.Attribute) || a.ValueType == 2 && a.Attribute == 14))) throw new InvalidDataException("Chỉ số quân hàm chưa được hỗ trợ.");
            return (Stars: r.Int("nTankStar"), Rank: r.Int("nRankId"), Name: r.Text("szRankName"), Attrs: attrs);
        }).OrderBy(r => r.Stars).ToArray();
        if (_ranks.Length == 0 || _ranks[0].Stars != 0 || _ranks.Select(r => r.Stars).Distinct().Count() != _ranks.Length) throw new InvalidDataException("Mốc quân hàm không hợp lệ.");
    }
    public static int CountStars(IEnumerable<OwnedTank> tanks)
    {
        var records = tanks.Where(t => t.ContainerType == 0).ToArray();
        if (records.Any(t => t.Level is < 1 or > 6)) throw new ArgumentException("Cấp tank không hợp lệ để tính sao.");
        return records.GroupBy(t => t.TankId).Sum(g => g.Max(t => t.Level) - 1);
    }
    public MilitaryBuild Military(int stars)
    {
        int rank = 1; string name = ""; var totals = new Dictionary<(int, int), SourceDecimal>();
        foreach (var row in _ranks)
        {
            if (row.Stars > stars) break; rank = row.Rank; name = row.Name;
            if (row.Stars == 0) continue;
            foreach (var a in row.Attrs) totals[(a.Attribute, a.ValueType)] = totals.GetValueOrDefault((a.Attribute, a.ValueType)) + a.Value;
        }
        return new(stars, rank, name, Array.AsReadOnly(totals.OrderBy(p => p.Key.Item1).ThenBy(p => p.Key.Item2).Select(p => new FrozenAttribute(p.Key.Item1, p.Key.Item2, p.Value)).ToArray()));
    }
    public MilitaryBuild MaximumMilitary() => Military(_ranks[^1].Stars);
    public IReadOnlyList<FrozenAttribute> Crystals(PlayerState state, OwnedTank tank)
    {
        int id = tank.CrystalSchemeId == 0 ? 1 : tank.CrystalSchemeId;
        if (!state.Boards.TryGetValue(id, out var board)) return [];
        _crystals.ValidateBoard(state, board.Items);
        // Native crystal bonuses use iReuseC on ItemTemplate, not the display ID.
        var result = new List<FrozenAttribute>();
        foreach (int item in board.Items.Where(i => i != 0))
        {
            var row = SourceRules.Item(_tables, item); int group = row.Int("iReuseC");
            if (!_attributeGroups.TryGetValue(group, out var attrs)) throw new InvalidDataException("Thiếu nhóm chỉ số tinh thể."); result.AddRange(attrs);
        }
        return result.AsReadOnly();
    }
    public HelperAttributes Helper(PlayerState state, BagItem item)
    {
        var (owned, row) = _helpers.Pet(state, item.SlotNo);
        if (owned.Uuid != item.Uuid) throw new ArgumentException("Trợ thủ không thuộc slot này.");
        SourceDecimal Progress(int kind, int level, int consumed)
        {
            var cost = SourceRules.Find(_tables, "ConsumeLevelTemplate_table", ("nType", kind), ("nLevel", level + 1)); int maximum = cost?.Int("iCostMax") ?? 0;
            return maximum == 0 ? level : level + (SourceDecimal)((SourceDecimal)consumed / maximum * 100).TruncateInt64() / 100;
        }
        var rank = Progress(2, item.Rank, item.RankCost); var up = Progress(1, item.UpgradeLevel, item.UpgradeCost);
        var level = 1 + (SourceDecimal)item.Level * SourceDecimal.Parse(".05");
        int Attribute(int attr, string field)
        {
            var basis = SourceDecimal.Parse(row.Text(field)) * level; SourceDecimal extra = 0;
            foreach (string suffix in new[] { "A", "B" }) if (attr == row.Int("nType" + suffix))
                { extra = basis * (up * SourceDecimal.Parse(row.Text("iAdd" + suffix)) + SourceDecimal.Parse(row.Text("iValue" + suffix))) / 10_000_000; break; }
            return checked((int)(basis + extra + basis * (rank * rank / 120 + rank / 12)).TruncateInt64());
        }
        int score = checked((int)(1000 * level * (1 + (SourceDecimal)row.Int("nAptitude") * 4 / 50) *
            (SourceDecimal.Parse("1.025") + rank * rank / 120 + rank / 12 + SourceDecimal.Parse(".0125") * up)).TruncateInt64());
        return new(Attribute(4, "iHp"), Attribute(1, "iAttack"), Attribute(3, "iArmor"), Attribute(2, "iCtsis"), score);
    }
    /// <summary>Freeze đúng trợ thủ đang trang bị; dùng cùng snapshot cho combat và điểm M29.</summary>
    public SourcePveHelperBuild? PveHelper(PlayerState state, int mapId)
    {
        if (SourcePveCatalog.Resolve(mapId).LayoutId != mapId) throw new ArgumentException("Build trợ thủ dùng ID layout phụ bản.");
        if (string.IsNullOrEmpty(state.ActiveCompanionUuid)) return null;
        var item = state.Bag(5).SingleOrDefault(i => i.Uuid == state.ActiveCompanionUuid)
            ?? throw new ArgumentException("Trợ thủ đang trang bị không thuộc túi của bạn.");
        var attrs = Helper(state, item);
        var build = new SourcePveHelperBuild(1, mapId, item.Uuid, item.TemplateId, item.Level, item.Rank,
            item.UpgradeLevel, item.UpgradeCost, item.RankCost, attrs);
        build.Validate(mapId); return build;
    }
    private static void ApplyFlat(IDictionary<string, SourceDecimal> stats, IEnumerable<FrozenAttribute> attributes, IReadOnlyDictionary<int, string[]> fields)
    {
        foreach (var a in attributes.Where(a => a.ValueType == 1))
            foreach (string field in fields.GetValueOrDefault(a.Attribute) ?? []) stats[field] += a.Value;
    }
    public static void ApplyMilitary(IDictionary<string, SourceDecimal> stats, MilitaryBuild build) => ApplyFlat(stats, build.Attributes, MilitaryFlat);
    public static void ApplyCrystals(IDictionary<string, SourceDecimal> stats, IReadOnlyList<FrozenAttribute> build) => ApplyFlat(stats, build, CrystalFlat);
}
