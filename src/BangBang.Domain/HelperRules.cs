namespace BangBang.Domain;

/// <summary>Native boosters.py progression. PvE application remains a separate battle-entry concern.</summary>
public sealed class HelperRules
{
    private readonly ISourceTables _tables;
    private readonly Dictionary<int, SourceRow> _pets;
    private readonly Dictionary<int, int> _levels;
    private readonly Dictionary<(int Kind, int Level), SourceRow> _upgrades;
    public HelperRules(ISourceTables tables)
    {
        _tables = tables;
        _pets = tables.Rows("BoosterTemplate_table").ToDictionary(r => r.Int("nId"));
        _levels = tables.Rows("BoosterLevelTemplate_table").ToDictionary(r => r.Int("nLevel"), r => r.Int("iExp"));
        _upgrades = tables.Rows("ConsumeLevelTemplate_table").ToDictionary(r => (r.Int("nType"), r.Int("nLevel")));
    }
    public void InitializeStarter(PlayerState state, Func<string> uuid, uint now)
    {
        if (state.HelperStarterReceived) return;
        Grant(state, 4440004, 1, 1, uuid, now); Grant(state, 3700002, 10, 0, uuid, now); state.HelperStarterReceived = true;
    }
    private void Grant(PlayerState state, int id, int count, int level, Func<string> uuid, uint now)
    {
        var row = SourceRules.Item(_tables, id); var bag = state.Bag(row.Int("nContType")); int maximum = row.Int("iStackMax");
        if (maximum <= 0) throw new InvalidDataException("Invalid helper starter stack.");
        foreach (var item in bag.Where(i => i.TemplateId == id && i.Level == level))
        {
            int take = Math.Min(count, maximum - item.Count); item.Count += take; count -= take;
        }
        var occupied = bag.Select(i => (int)i.SlotNo).ToHashSet();
        while (count > 0)
        {
            int slot = Enumerable.Range(0, 135).FirstOrDefault(i => !occupied.Contains(i), -1);
            if (slot < 0) throw new ArgumentException("Túi trợ thủ/nguyên liệu đã đầy; chưa nhận quà khởi đầu.");
            int take = Math.Min(count, maximum); occupied.Add(slot); count -= take;
            bag.Add(new() { Uuid = uuid(), TemplateId = id, Count = take, Level = checked((byte)level), ExtFlag = 1, CreateTime = now, SlotNo = checked((short)slot) });
        }
    }
    public (BagItem Item, SourceRow Template) Pet(PlayerState state, int slot)
    {
        var item = state.Bag(5).SingleOrDefault(i => i.SlotNo == slot && i.Count == 1) ?? throw new ArgumentException("Trợ thủ không thuộc túi của bạn.");
        var template = SourceRules.Item(_tables, item.TemplateId);
        if (template.Int("nType") != 36 || !_pets.TryGetValue(template.Int("iReuseA"), out var pet)) throw new ArgumentException("Trợ thủ không có cấu hình hợp lệ.");
        return (item, pet);
    }
    public void Equip(PlayerState state, string uuid)
    {
        var item = state.Bag(5).SingleOrDefault(i => i.Uuid == uuid) ?? throw new ArgumentException("Trợ thủ không thuộc túi của bạn.");
        _ = Pet(state, item.SlotNo); state.ActiveCompanionUuid = state.ActiveCompanionUuid == uuid ? "" : uuid;
    }
    public (int Old, int New) Feed(PlayerState state, int slot, int expSlot)
    {
        var (pet, row) = Pet(state, slot); int cap = row.Int("iLevelLimit"), old = pet.Level;
        if (old >= cap) throw new ArgumentException("Trợ thủ đã đạt cấp tối đa; không tiêu chip.");
        var chip = state.Bag(3).SingleOrDefault(i => i.SlotNo == expSlot && i.Count > 0) ?? throw new ArgumentException("Hãy chọn chip EXP trong túi nguyên liệu.");
        var template = SourceRules.Item(_tables, chip.TemplateId);
        if (template.Int("nType") != 37 || template.Int("iReuseA") <= 0) throw new ArgumentException("Chip EXP không hợp lệ.");
        pet.Exp = checked(pet.Exp + template.Int("iReuseA"));
        while (pet.Level < cap)
        {
            int need = _levels.GetValueOrDefault(pet.Level);
            if (need <= 0) throw new ArgumentException("Thiếu cấu hình EXP; chưa tiêu chip.");
            if (pet.Exp < need) break;
            pet.Exp -= need; pet.Level = checked((byte)(pet.Level + 1));
        }
        if (pet.Level == cap) pet.Exp = 0;
        chip.Count--; state.Bag(3).RemoveAll(i => i.Count == 0); return (old, pet.Level);
    }
    private static void Consume(PlayerState state, Dictionary<int, int> costs)
    {
        var bag = state.Bag(3);
        foreach (var (id, count) in costs)
            if (count <= 0 || bag.Where(i => i.TemplateId == id).Sum(i => (long)i.Count) < count) throw new ArgumentException("Không đủ nguyên liệu trợ thủ.");
        foreach (var (id, count) in costs)
        {
            int remaining = count;
            foreach (var item in bag.Where(i => i.TemplateId == id).OrderBy(i => i.SlotNo))
            { int take = Math.Min(item.Count, remaining); item.Count -= take; remaining -= take; if (remaining == 0) break; }
        }
        bag.RemoveAll(i => i.Count == 0);
    }
    public (bool Success, int Old, int New) Upgrade(PlayerState state, int slot, int kind, int[] slots, Func<int, int> draw)
    {
        if (kind is not (1 or 2) || slots.Length > 3 || kind == 1 && slots.Length != 0) throw new ArgumentException("Yêu cầu nâng trợ thủ không hợp lệ.");
        var (pet, template) = Pet(state, slot); int old = kind == 1 ? pet.UpgradeLevel : pet.Rank, progress = kind == 1 ? pet.UpgradeCost : pet.RankCost;
        if (old >= template.Int(kind == 1 ? "iUpLevelLimit" : "iRankLimit")) throw new ArgumentException("Trợ thủ đã đạt giới hạn nâng.");
        if (!_upgrades.TryGetValue((kind, old + 1), out var row)) throw new ArgumentException("Thiếu cấu hình nâng trợ thủ.");
        int coin = row.Int("iCoin"), amount = row.Int("iItemCount"), rate = row.Int("iRate"), gain = row.Int("iCost"), maximum = row.Int("iCostMax");
        if (coin < 0 || amount <= 0 || gain <= 0 || maximum <= 0 || rate is < 0 or > 10_000_000) throw new InvalidDataException("Invalid helper upgrade configuration.");
        if (state.Currency[1] < coin) throw new ArgumentException("Không đủ bạc để nâng trợ thủ.");
        var bag = state.Bag(3).ToDictionary(i => (int)i.SlotNo); int qualified = 0; long extra = 0;
        foreach (var doses in slots.GroupBy(s => s))
        {
            if (!bag.TryGetValue(doses.Key, out var item) || item.Count < doses.Count()) throw new ArgumentException("Vật liệu tăng tỷ lệ không đủ.");
            var material = SourceRules.Item(_tables, item.TemplateId);
            if (material.Int("nType") != 39) throw new ArgumentException("Vật liệu tăng tỷ lệ không hợp lệ.");
            int tier = material.Int("iReuseB"), divisorPower = Math.Max(0, pet.Rank / 2 - tier);
            qualified += tier >= pet.Rank / 2 ? doses.Count() : 0;
            extra += (long)doses.Count() * (divisorPower >= 63 ? 0 : material.Int("iReuseA") / (1L << divisorPower));
        }
        extra += qualified switch { 2 => 2_000_000, 3 => 6_000_000, _ => 0 };
        // Validate combined doses and base recipe before consuming overlapping stacks.
        int baseId = row.Int("nItemId");
        if (state.Bag(3).Where(i => i.TemplateId == baseId).Sum(i => (long)i.Count) < (long)amount + slots.Count(s => bag[s].TemplateId == baseId))
            throw new ArgumentException("Không đủ nguyên liệu cho cả chi phí và vật liệu tăng tỷ lệ.");
        Consume(state, new() { [baseId] = amount });
        foreach (int dose in slots) bag[dose].Count--;
        if (bag.Values.Any(i => i.Count < 0)) throw new ArgumentException("Số lượng vật liệu không hợp lệ.");
        state.Bag(3).RemoveAll(i => i.Count == 0); state.Currency[1] -= coin;
        int roll = draw(10_000_000); if (roll is < 0 or >= 10_000_000) throw new InvalidDataException("Invalid helper random draw.");
        bool success = roll < Math.Min(10_000_000, rate + extra) || (long)progress + gain >= maximum;
        if (kind == 1) { pet.UpgradeLevel = checked((byte)(old + (success ? 1 : 0))); pet.UpgradeCost = success ? 0 : checked(progress + gain); }
        else { pet.Rank = checked((byte)(old + (success ? 1 : 0))); pet.RankCost = success ? 0 : checked(progress + gain); }
        return (success, old, old + (success ? 1 : 0));
    }
    public void Transfer(PlayerState state, int leftSlot, int rightSlot)
    {
        var (left, lt) = Pet(state, leftSlot); var (right, rt) = Pet(state, rightSlot);
        if (left.Uuid == right.Uuid) throw new ArgumentException("Hãy chọn hai trợ thủ khác nhau.");
        foreach (var (source, target) in new[] { (left, rt), (right, lt) })
        {
            foreach (var (value, partial, cap) in new[] { ((int)source.Level, source.Exp, target.Int("iLevelLimit")),
                ((int)source.UpgradeLevel, source.UpgradeCost, target.Int("iUpLevelLimit")), ((int)source.Rank, source.RankCost, target.Int("iRankLimit")) })
                if (value > cap || value == cap && partial != 0) throw new ArgumentException("Tiến trình chuyển vượt giới hạn trợ thủ nhận.");
        }
        int aptitude = Math.Max(lt.Int("nAptitude"), rt.Int("nAptitude"));
        int count = aptitude <= 10 ? 1 : aptitude <= 20 ? 10 : aptitude <= 50 ? aptitude / 5 - 1 : 10;
        Consume(state, new() { [4000001] = count });
        (left.Level, right.Level) = (right.Level, left.Level); (left.Exp, right.Exp) = (right.Exp, left.Exp);
        (left.UpgradeLevel, right.UpgradeLevel) = (right.UpgradeLevel, left.UpgradeLevel); (left.UpgradeCost, right.UpgradeCost) = (right.UpgradeCost, left.UpgradeCost);
        (left.Rank, right.Rank) = (right.Rank, left.Rank); (left.RankCost, right.RankCost) = (right.RankCost, left.RankCost);
    }
}
