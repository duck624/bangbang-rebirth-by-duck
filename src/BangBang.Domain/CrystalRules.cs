namespace BangBang.Domain;

/// <summary>Crystal ownership, boards, craft, dismantle and exchange, ported from crystals.py.</summary>
public sealed class CrystalRules
{
    private readonly ISourceTables _tables;
    private readonly Dictionary<int, SourceRow> _crystals;
    private readonly Dictionary<int, int> _slots;
    private readonly Dictionary<int, (int Id, int Weight)[]> _drops;
    private readonly Dictionary<int, SourceRow> _recipes;
    public const int Pieces = 8000024;
    public CrystalRules(ISourceTables tables)
    {
        _tables = tables;
        _crystals = tables.Rows("ItemTemplate_table").GroupBy(r => r.Int("nItemId")).Select(g => g.Last())
            .Where(r => r.Int("nType") == 56 && r.Int("nItemId") % 10000 >= 100).ToDictionary(r => r.Int("nItemId"));
        if (_crystals.Count != 53) throw new InvalidDataException("Expected the approved 53 source crystals.");
        _slots = tables.Rows("CrystalSchemeTemplate_table").ToDictionary(r => r.Int("nPosId"), r => r.Int("nCrystalType"));
        _drops = new[] { 301, 311, 321, 331 }.ToDictionary(g => g, g => tables.Rows("SecondDropTemplate_table")
            .Where(r => r.Text("nID") == g.ToString(System.Globalization.CultureInfo.InvariantCulture) && r.Int("iDropRate") > 0).Select(r =>
            {
                if (!_crystals.ContainsKey(r.Int("nItemID")) || r.Int("iCountMin") != 1 || r.Int("iCountMax") != 1)
                    throw new InvalidDataException("Unexpected source crystal drop.");
                return (r.Int("nItemID"), r.Int("iDropRate"));
            }).ToArray());
        if (_drops.Any(g => g.Value.Sum(r => (long)r.Weight) != 10_000_000)) throw new InvalidDataException("Source crystal drop weights changed.");
        _recipes = tables.Rows("ItemConvertTemplate_table").Where(r => r.Int("nType") == 29 && _crystals.TryGetValue(r.Int("nNewItemId"), out var c)
            && c.Int("iReuseD") is 4 or 5).ToDictionary(r => r.Int("nId"));
    }
    private static Dictionary<int, int> Counts(IEnumerable<int> values) => values.Where(i => i != 0).GroupBy(i => i).ToDictionary(g => g.Key, g => g.Count());
    private static Dictionary<int, int> Owned(PlayerState state) => state.Bag(10).GroupBy(i => i.TemplateId).ToDictionary(g => g.Key, g => checked(g.Sum(i => i.Count)));
    public void ValidateBoard(PlayerState state, int[] values)
    {
        if (values.Length != 30) throw new ArgumentException("Bảng tinh thể cần đúng 30 ô.");
        for (int pos = 0; pos < values.Length; pos++)
            if (values[pos] != 0 && (!_crystals.TryGetValue(values[pos], out var item) || item.Int("iReuseA") != _slots[pos + 1]))
                throw new ArgumentException("Tinh thể không đúng loại ô.");
        var owned = Owned(state);
        if (Counts(values).Any(c => owned.GetValueOrDefault(c.Key) < c.Value)) throw new ArgumentException("Không đủ tinh thể sở hữu để lưu bảng.");
    }
    public void SaveBoard(PlayerState state, int id, int[] values)
    {
        if (!state.Boards.TryGetValue(id, out var board)) throw new ArgumentException("Bảng tinh thể chưa tồn tại.");
        ValidateBoard(state, values); board.Items = (int[])values.Clone();
    }
    public static void RenameBoard(PlayerState state, int id, string name)
    {
        if (name.EnumerateRunes().Count() > 32 || name.Any(c => c < 32)) throw new ArgumentException("Tên bảng tinh thể không hợp lệ.");
        if (!state.Boards.TryGetValue(id, out var board))
        {
            if (id != state.Boards.Count + 1 || id > 255) throw new ArgumentException("Không thể thêm bảng tinh thể này.");
            state.Boards[id] = board = new();
        }
        board.Name = name;
    }
    public static void EquipBoard(PlayerState state, string uuid, int id)
    {
        if (!state.Boards.ContainsKey(id)) throw new ArgumentException("Bảng tinh thể chưa tồn tại.");
        state.Tank(uuid).CrystalSchemeId = id;
    }
    public void ChangeItems(PlayerState state, int id, int delta, Func<string> nextUuid, uint now)
    {
        var template = SourceRules.Item(_tables, id);
        int container = template.Int("nContType"), maximum = template.Int("iStackMax");
        if (container is not (3 or 10) || maximum <= 0) throw new InvalidDataException("Unexpected source crystal container/stack.");
        var bag = state.Bag(container); var matches = bag.Where(i => i.TemplateId == id).ToArray();
        if (delta < 0)
        {
            long remaining = -(long)delta;
            if (matches.Sum(i => (long)i.Count) < remaining) throw new ArgumentException("Không đủ vật phẩm.");
            foreach (var item in matches) { int take = (int)Math.Min(item.Count, remaining); item.Count -= take; remaining -= take; }
            bag.RemoveAll(i => i.Count == 0); return;
        }
        foreach (var item in matches)
        {
            if (item.Count < 0 || item.Count > maximum) throw new InvalidDataException("Invalid stored crystal stack.");
            int take = Math.Min(maximum - item.Count, delta); item.Count += take; delta -= take;
        }
        int capacity = container == 3 ? 135 : 100;
        var occupied = bag.Select(i => (int)i.SlotNo).ToHashSet();
        while (delta > 0)
        {
            int slot = Enumerable.Range(0, capacity).FirstOrDefault(i => !occupied.Contains(i), -1);
            if (slot < 0) throw new ArgumentException("Túi đã đầy.");
            int take = Math.Min(maximum, delta);
            bag.Add(new() { Uuid = nextUuid(), TemplateId = id, Count = take, CreateTime = now, SlotNo = checked((short)slot), ExtFlag = 1 });
            occupied.Add(slot); delta -= take;
        }
    }
    public int[] Craft(PlayerState state, int kind, Func<int, int> draw, Func<string> uuid, uint now)
    {
        (int Index, int Count, int Price) package = kind switch
        { 5 => (0, 1, 10), 6 => (0, 5, 40), 3 => (1, 1, 20), 4 => (1, 5, 90), _ => throw new ArgumentException("Chỉ hỗ trợ các gói chế tạo bằng xu khóa đã mở.") };
        if (state.Currency[2] < package.Price) throw new ArgumentException("Không đủ xu khóa.");
        var ids = new List<int>();
        for (int i = 0; i < package.Count; i++)
        {
            state.CrystalRolls[package.Index] = checked(state.CrystalRolls[package.Index] + 1);
            int group = (package.Index == 0 ? 301 : 321) + (state.CrystalRolls[package.Index] % 5 == 0 ? 10 : 0);
            int roll = draw(10_000_000);
            if (roll is < 0 or >= 10_000_000) throw new InvalidDataException("Random draw out of bounds.");
            int id = 0;
            foreach (var entry in _drops[group]) { if (roll < entry.Weight) { id = entry.Id; break; } roll -= entry.Weight; }
            if (id == 0) throw new InvalidDataException("Unreachable crystal draw.");
            ChangeItems(state, id, 1, uuid, now); ids.Add(id);
        }
        state.Currency[2] -= package.Price; return ids.ToArray();
    }
    public void Dismantle(PlayerState state, int[] ids, Func<string> uuid, uint now)
    {
        if (ids.Length is < 1 or > 1000) throw new ArgumentException("Yêu cầu bán tinh thể không hợp lệ.");
        var reserved = new Dictionary<int, int>();
        foreach (var board in state.Boards.Values)
            foreach (var c in Counts(board.Items)) reserved[c.Key] = Math.Max(reserved.GetValueOrDefault(c.Key), c.Value);
        // A crystal can be reused in multiple saved boards: reserve MAX per board, not sum.
        var owned = Owned(state); var selling = Counts(ids); int pieces = 0;
        if (selling.Values.Sum() != ids.Length || selling.Any(c => !_crystals.ContainsKey(c.Key)
            || owned.GetValueOrDefault(c.Key) - reserved.GetValueOrDefault(c.Key) < c.Value))
            throw new ArgumentException("Tinh thể đang dùng trong bảng hoặc không đủ để bán.");
        foreach (var c in selling)
        {
            ChangeItems(state, c.Key, -c.Value, uuid, now);
            pieces = checked(pieces + 10 * _crystals[c.Key].Int("iReuseD") * c.Value);
        }
        ChangeItems(state, Pieces, pieces, uuid, now);
    }
    public int[] Exchange(PlayerState state, IReadOnlyList<(int Recipe, int Count)> requests, Func<string> uuid, uint now)
    {
        if (requests.Count is < 1 or > 100) throw new ArgumentException("Yêu cầu đổi tinh thể không hợp lệ.");
        var ids = new List<int>();
        foreach (var (id, count) in requests)
        {
            if (!_recipes.TryGetValue(id, out var recipe) || count is < 1 or > 999) throw new ArgumentException("Công thức đổi chưa được mở.");
            int output = recipe.Int("nNewItemId");
            ChangeItems(state, Pieces, checked(-recipe.Int("iCount1") * count), uuid, now);
            ChangeItems(state, output, count, uuid, now); ids.AddRange(Enumerable.Repeat(output, count));
        }
        return ids.ToArray();
    }
}
