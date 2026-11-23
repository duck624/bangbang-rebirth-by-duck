using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BangBang.Domain;

public interface ISourceTables
{
    IReadOnlyList<SourceRow> Rows(string table);
}
public sealed record SourceRow(IReadOnlyDictionary<string, string> Values)
{
    public int Int(string key, int fallback = 0) => Values.TryGetValue(key, out var value) && value.Length > 0
        ? int.Parse(value, CultureInfo.InvariantCulture) : fallback;
    public string Text(string key) => Values.GetValueOrDefault(key, "");
}
public sealed class PlayerState
{
    public long Revision { get; set; }
    public string Name { get; set; } = "";
    public int SelectedTankId { get; set; }
    public int AvatarId { get; set; }
    public int DecorateId { get; set; }
    // Native currency order, NOT a client supplied price: cash, golden, gift, honor, crystal, presentPoint.
    public int[] Currency { get; set; } = new int[6];
    public uint SettingFlag { get; set; }
    public JsonObject Options { get; set; } = new() { ["skillSlot"] = new JsonArray(10, 1, 2, 4), ["keyBoardSet"] = new JsonArray() };
    public List<OwnedTank> Tanks { get; set; } = [];
    public Dictionary<int, List<BagItem>> Bags { get; set; } = [];
    public Dictionary<int, CrystalBoard> Boards { get; set; } = new() { [1] = new(), [2] = new() };
    public int[] CrystalRolls { get; set; } = new int[2];
    public bool HelperStarterReceived { get; set; }
    public string ActiveCompanionUuid { get; set; } = "";
    public int GroceryCapacity { get; set; } = 45;
    public BotSetup BotSetup { get; set; } = new();
    public OwnedTank Tank(string uuid) => Tanks.SingleOrDefault(t => t.Uuid == uuid && t.ContainerType == 0)
        ?? throw new ArgumentException("Tank không thuộc sở hữu của bạn.");
    public List<BagItem> Bag(int container)
    {
        if (!Bags.TryGetValue(container, out var bag)) Bags[container] = bag = [];
        return bag;
    }
    public int Stars => Tanks.Where(t => t.ContainerType == 0).GroupBy(t => t.TankId).Sum(g => g.Max(t => t.Level) - 1);
    public PlayerState Clone() => JsonSerializer.Deserialize<PlayerState>(JsonSerializer.Serialize(this, CatalogJson.Options), CatalogJson.Options)!;
}
public sealed class OwnedTank
{
    public string Uuid { get; set; } = "";
    public int TankId { get; set; }
    public int Level { get; set; } = 6;
    public int StrengthenLevel { get; set; }
    public int StrengthenCount { get; set; }
    public int Exp { get; set; }
    public int ExternalId { get; set; }
    public int ContainerType { get; set; }
    public int HaloId { get; set; }
    public int CrystalSchemeId { get; set; }
    public int CommonSkillId { get; set; }
}
public sealed class BagItem
{
    public string Uuid { get; set; } = "";
    public int TemplateId { get; set; }
    public uint LifeTime { get; set; }
    public uint ExtFlag { get; set; }
    public int Count { get; set; }
    public byte Level { get; set; }
    public byte UpgradeLevel { get; set; }
    public int Exp { get; set; }
    public byte Rank { get; set; }
    public int UpgradeCost { get; set; }
    public int RankCost { get; set; }
    public uint CreateTime { get; set; }
    public short SlotNo { get; set; }
}
public sealed class CrystalBoard
{
    public string Name { get; set; } = "";
    public int[] Items { get; set; } = new int[30];
}
public static class SourceRules
{
    // Python table_row rejects ambiguity, except explicitly last-wins maps such as ItemTemplate.
    public static SourceRow? Find(ISourceTables tables, string table, params (string Key, int Value)[] keys)
    {
        var matches = tables.Rows(table).Where(r => keys.All(k => r.Text(k.Key) == k.Value.ToString(CultureInfo.InvariantCulture))).Take(2).ToArray();
        if (matches.Length > 1) throw new InvalidDataException("Bảng nguồn có khóa trùng: " + table);
        return matches.SingleOrDefault();
    }
    public static SourceRow Require(ISourceTables tables, string table, params (string Key, int Value)[] keys) =>
        Find(tables, table, keys) ?? throw new ArgumentException("Thiếu cấu hình nguồn: " + table);
    public static SourceRow Item(ISourceTables tables, int id) => tables.Rows("ItemTemplate_table").LastOrDefault(r => r.Int("nItemId") == id)
        ?? throw new ArgumentException("Không có cấu hình vật phẩm.");
}
