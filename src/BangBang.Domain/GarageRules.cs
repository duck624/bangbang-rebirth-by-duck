using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace BangBang.Domain;

/// <summary>Source modules tank_upgrade, tank_skins (level looks), tank_halos, player_settings.</summary>
public static class GarageRules
{
    public static Dictionary<int, int> Costs(SourceRow row)
    {
        var costs = new Dictionary<int, int>();
        for (int i = 1; i <= 5; i++)
        {
            int item = row.Int("nItemId" + i), count = row.Int("iItemCount" + i);
            if (item != 0 && count != 0)
            {
                if (item < 0 || count < 0) throw new InvalidDataException("Công thức nâng cấp không hợp lệ.");
                costs[item] = checked(costs.GetValueOrDefault(item) + count);
            }
        }
        return costs;
    }
    public static void Upgrade(PlayerState state, ISourceTables tables, string uuid, bool strengthen)
    {
        var tank = state.Tank(uuid);
        var next = SourceRules.Find(tables, "TankStrengthenTemplate_table", ("nTankId", tank.TankId),
            ("nTankLevel", tank.Level), ("nLevel", tank.StrengthenLevel + 1));
        SourceRow recipe;
        if (strengthen) recipe = next ?? throw new ArgumentException("Tank đã cường hóa tối đa ở cấp này.");
        else
        {
            if (next is not null) throw new ArgumentException("Cần cường hóa hết cấp hiện tại trước.");
            if (tank.Level >= 6) throw new ArgumentException("Tank đã đạt cấp 6.");
            _ = SourceRules.Require(tables, "TankUpTemplate_table", ("nTankId", tank.TankId), ("nLevel", tank.Level + 1));
            recipe = SourceRules.Require(tables, "TankUpTemplate_table", ("nTankId", tank.TankId), ("nLevel", tank.Level));
        }
        if (recipe.Int("nWinRate1") != 100) throw new ArgumentException("Tỉ lệ nâng cấp này chưa được xác minh.");
        var required = Costs(recipe);
        if (required.Count == 0) throw new ArgumentException("Thiếu công thức nâng cấp.");
        foreach (var (id, count) in required)
            if (state.Bags.Values.SelectMany(b => b).Where(i => i.TemplateId == id).Sum(i => (long)i.Count) < count)
                throw new ArgumentException("Không đủ nguyên liệu " + id + ".");
        foreach (var (id, amount) in required)
        {
            int remaining = amount;
            foreach (var bag in state.Bags.Values)
            {
                foreach (var item in bag.Where(i => i.TemplateId == id))
                {
                    int take = Math.Min(item.Count, remaining); item.Count -= take; remaining -= take;
                }
                bag.RemoveAll(i => i.Count == 0);
            }
        }
        if (strengthen) tank.StrengthenLevel++;
        else { tank.Level++; tank.StrengthenLevel = 0; tank.StrengthenCount = 0; tank.Exp = 0; }
    }
    public static void EquipLevelLook(PlayerState state, string uuid, string token)
    {
        var tank = state.Tank(uuid);
        if (token.Length == 0) { tank.ExternalId = 0; return; }
        (int External, int Level)[] choices = tank.TankId switch
        {
            10000094 => [(761, 1), (762, 4), (763, 5)],
            10000097 => [(791, 1), (792, 4), (793, 5)],
            10000113 => [(892, 1), (893, 4), (894, 5)],
            _ => []
        };
        var choice = choices.SingleOrDefault(c => token == "level-look:" + c.External);
        if (choice.External == 0) throw new ArgumentException("Ngoại hình theo cấp không thuộc tank này.");
        if (tank.Level < choice.Level) throw new ArgumentException("Ngoại hình này cần tank cấp " + choice.Level + ".");
        tank.ExternalId = choice.External;
    }
    public static void EquipHalo(PlayerState state, ISourceTables tables, string uuid, int halo)
    {
        var tank = state.Tank(uuid);
        if (halo != 0)
        {
            if (halo is not (5500002 or 5500004 or 5500005 or 5500006 or 5500007))
                throw new ArgumentException("Vòng sáng này chưa đủ tài nguyên gốc để sử dụng.");
            if (!state.Bag(9).Any(i => i.TemplateId == halo && i.Count > 0 && i.LifeTime == 0))
                throw new ArgumentException("Bạn chưa sở hữu vòng sáng vĩnh viễn này.");
            var item = SourceRules.Item(tables, halo);
            if (item.Int("nType") != 55 || item.Int("nContType") != 9) throw new ArgumentException("Dữ liệu vòng sáng không hợp lệ.");
        }
        tank.HaloId = halo;
    }
    public static void SaveOptions(PlayerState state, JsonObject changes)
    {
        var merged = (JsonObject)state.Options.DeepClone();
        foreach (var pair in changes)
        {
            if (pair.Key is not ("skillSlot" or "keyBoardSet")) throw new ArgumentException("Thiết lập không được hỗ trợ.");
            if (pair.Value is not JsonArray) throw new ArgumentException("Thiết lập phím cần là một danh sách.");
            merged[pair.Key] = pair.Value.DeepClone();
        }
        if (Encoding.UTF8.GetByteCount(merged.ToJsonString()) > 16384) throw new ArgumentException("Thiết lập quá dài.");
        state.Options = merged; // An explicit [] remains empty, never replaced with first-login defaults.
    }
    public static string NormalizeName(string input)
    {
        string name = input.Normalize(NormalizationForm.FormC).Trim();
        var runes = name.EnumerateRunes().ToArray();
        if (runes.Length is < 1 or > 12 || runes.Any(c => Rune.GetUnicodeCategory(c) is
            UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.Surrogate or UnicodeCategory.OtherNotAssigned
            or UnicodeCategory.PrivateUse || c.Value is '<' or '>' or '&'))
            throw new ArgumentException("Tên cần từ 1–12 ký tự, không chứa ký tự điều khiển hoặc < > &.");
        return name;
    }
    public static void Rename(PlayerState state, string input)
    {
        string name = NormalizeName(input);
        if (name == state.Name) return; // Retry/no-op must not consume another card.
        var cards = state.Bag(2).Where(i => i.TemplateId == 2600002 && i.Count > 0 && i.LifeTime == 0).OrderBy(i => i.SlotNo).ToArray();
        if (cards.Length == 0) throw new ArgumentException("Cần 1 Thẻ Đổi Tên để đổi tên nhân vật.");
        cards[0].Count--; state.Bag(2).RemoveAll(i => i.Count == 0); state.Name = name;
    }
}
