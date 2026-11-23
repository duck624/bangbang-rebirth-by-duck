using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BangBang.Domain;

public static class CanonicalJson
{
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public static string Text(JsonNode? value) => value switch
    {
        JsonObject obj => "{" + string.Join(",", obj.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => JsonSerializer.Serialize(p.Key, Options) + ":" + Text(p.Value))) + "}",
        JsonArray arr => "[" + string.Join(",", arr.Select(Text)) + "]",
        null => "null",
        _ => value.ToJsonString(Options)
    };
    public static string Hash(JsonNode? value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Text(value))));
}
public interface IShopCatalog { JsonObject Source { get; } }
public sealed record PlannedPurchase(string Outcome, PlayerState State, JsonArray Rewards);
public sealed record ShopPlan(JsonObject Quote, IReadOnlyList<PlannedPurchase> Outcomes);

/// <summary>Source-priced purchases, fixed/random boxes and source reward stacking. Pure planning; no draw or writes.</summary>
public sealed class ShopRules(IShopCatalog catalog, ISourceTables tables)
{
    private readonly JsonObject _source = catalog.Source;
    private JsonObject Source => _source;
    private JsonObject Rewards => (JsonObject)Source["rewards"]!;
    private JsonObject Boxes => (JsonObject)Source["boxes"]!;
    private static string Str(JsonNode? node) => node?.GetValue<string>() ?? throw new ArgumentException("Thiếu chuỗi trong dữ liệu shop.");
    private static int Int(JsonNode? node) => node?.GetValue<int>() ?? throw new ArgumentException("Thiếu số nguyên trong dữ liệu shop.");
    private static bool Bool(JsonNode? node) => node?.GetValue<bool>() ?? false;
    private static void Exact(JsonObject obj, params string[] keys)
    { if (!obj.Select(p => p.Key).ToHashSet(StringComparer.Ordinal).SetEquals(keys)) throw new ArgumentException("Thao tác shop chứa trường ngoài hợp đồng."); }
    public static JsonObject Intent(JsonObject intent)
    {
        string kind = Str(intent["kind"]);
        if (kind == "buy")
        {
            Exact(intent, "kind", "goods_id", "payment", "quantity");
            if (Int(intent["goods_id"]) < 1 || Str(intent["payment"]) is not ("primary" or "alternate") || Int(intent["quantity"]) is < 1 or > 99)
                throw new ArgumentException("Mã hàng, cách trả hoặc số lượng mua không hợp lệ.");
        }
        else if (kind == "open_box")
        {
            Exact(intent, "kind", "item");
            var item = intent["item"] as JsonObject ?? throw new ArgumentException("Thiếu vật phẩm mở hộp.");
            Exact(item, "container", "uuid", "template_id", "count", "slot_no");
            string uuid = Str(item["uuid"]);
            if (Int(item["container"]) != 2 || Int(item["template_id"]) < 1 || Int(item["count"]) < 1 || Int(item["slot_no"]) is < 0 or > 32767
                || Encoding.UTF8.GetByteCount(uuid) is < 1 or > 128 || uuid.Any(c => c < 32)) throw new ArgumentException("Vật phẩm mở hộp không hợp lệ.");
        }
        else throw new ArgumentException("Thao tác shop chưa được hỗ trợ.");
        return (JsonObject)intent.DeepClone();
    }
    private JsonObject Descriptor(JsonObject reward)
    {
        string kind = Str(reward["kind"]), key = kind + ":" + (kind == "currency" ? Str(reward["id"]) : Int(reward["id"]).ToString(System.Globalization.CultureInfo.InvariantCulture));
        return Rewards[key] as JsonObject ?? throw new ArgumentException("Phần thưởng chưa được runtime hỗ trợ.");
    }
    private JsonObject PublicReward(JsonObject reward)
    {
        var row = Descriptor(reward); string kind = Str(row["kind"]);
        JsonNode id = kind == "currency" ? JsonValue.Create(Str(row["id"]) switch { "cash" => 1, "golden" => 2, "gift" => 3, _ => throw new InvalidDataException("Unknown reward currency.") })! : row["id"]!.DeepClone();
        var result = new JsonObject { ["kind"] = kind, ["id"] = id, ["name"] = row["name"]!.DeepClone(), ["quantity"] = reward["quantity"]!.DeepClone(), ["category"] = row["category"]!.DeepClone() };
        if (row.ContainsKey("container")) result["container"] = row["container"]!.DeepClone(); return result;
    }
    private JsonArray PublicRewards(JsonArray rewards) => new(rewards.Cast<JsonObject>().Select(r => (JsonNode)PublicReward(r)).ToArray());
    private JsonObject PublicBox(JsonObject box)
    {
        var result = new JsonObject();
        foreach (string key in new[] { "itemId", "name", "mode", "main_percent", "material_percent", "duplicate_policy" })
            if (box.ContainsKey(key)) result[key] = box[key]!.DeepClone();
        foreach (string key in new[] { "main_rewards", "material_rewards", "fixed_rewards" })
            if (box[key] is JsonArray rewards) result[key] = PublicRewards(rewards);
        return result;
    }
    public JsonObject PublicCatalog() => new()
    {
        ["v"] = 1,
        ["revision"] = Source["revision"]!.DeepClone(),
        ["tabs"] = Source["tabs"]!.DeepClone(),
        ["offers"] = Source["offers"]!.DeepClone(),
        ["boxes"] = new JsonObject(Boxes.Select(p => KeyValuePair.Create<string, JsonNode?>(p.Key, PublicBox((JsonObject)p.Value!))))
    };
    public ShopPlan Plan(PlayerState state, long accountId, JsonObject rawIntent, Func<string> nextUuid, uint now)
    {
        JsonObject intent = Intent(rawIntent); string kind = Str(intent["kind"]);
        if (kind == "buy")
        {
            var offer = ((JsonArray)Source["offers"]!).Cast<JsonObject>().SingleOrDefault(o => Int(o["goodsId"]) == Int(intent["goods_id"]))
                ?? throw new ArgumentException("Mặt hàng chưa được bán hoặc chưa được runtime hỗ trợ.");
            var payment = ((JsonArray)offer["payments"]!).Cast<JsonObject>().SingleOrDefault(p => Str(p["key"]) == Str(intent["payment"]))
                ?? throw new ArgumentException("Cách trả không có trong mặt hàng hiện tại.");
            int quantity = Int(intent["quantity"]);
            if (quantity > Int(offer["maxCount"]) || !Bool(offer["available"])) throw new ArgumentException("Số lượng hoặc mặt hàng không hợp lệ.");
            int cost = checked(Int(payment["price"]) * quantity), count = checked(Int(payment["quantity"]) * quantity), item = Int(offer["itemId"]);
            if (cost <= 0 || count <= 0) throw new ArgumentException("Tổng giá hoặc số lượng không hợp lệ.");
            string grantKind = Str(offer["grantKind"]) == "tank" ? "tank" : "item";
            JsonArray grants = [new JsonObject { ["kind"] = grantKind, ["id"] = item, ["quantity"] = count }];
            var box = Boxes[item.ToString(System.Globalization.CultureInfo.InvariantCulture)] as JsonObject;
            if (box is not null) RequireUsableMain(state, box);
            if (Bool(offer["autoUse"]))
            {
                if (box is null || Str(box["mode"]) != "fixed") throw new ArgumentException("Hộp dùng ngay chưa được hỗ trợ.");
                grants = (JsonArray)box["fixed_rewards"]!.DeepClone();
                foreach (JsonObject grant in grants.Cast<JsonObject>()) grant["quantity"] = checked(Int(grant["quantity"]) * count);
            }
            var next = state.Clone(); Grant(next, grants, nextUuid, now);
            int index = Int(payment["coinType"]) switch { 1 => 0, 2 => 1, 3 => 2, _ => throw new InvalidDataException("Unknown payment.") };
            if (next.Currency[index] < cost) throw new ArgumentException("Không đủ tiền; chưa mua."); next.Currency[index] -= cost;
            var quote = new JsonObject
            {
                ["kind"] = "buy",
                ["profile_id"] = accountId,
                ["policy"] = "all_or_nothing",
                ["goods_id"] = offer["goodsId"]!.DeepClone(),
                ["item_id"] = item,
                ["name"] = offer["name"]!.DeepClone(),
                ["quantity"] = quantity,
                ["payment"] = payment["key"]!.DeepClone(),
                ["coin_type"] = payment["coinType"]!.DeepClone(),
                ["unit_price"] = payment["price"]!.DeepClone(),
                ["total_price"] = cost,
                ["rewards"] = PublicRewards(grants)
            };
            return new(quote, [new("purchase", next, PublicRewards(grants))]);
        }
        var reference = (JsonObject)intent["item"]!; int itemId = Int(reference["template_id"]);
        var sourceBox = Boxes[itemId.ToString(System.Globalization.CultureInfo.InvariantCulture)] as JsonObject ?? throw new ArgumentException("Vật phẩm chưa có cơ chế mở hộp.");
        _ = Lookup(state, reference);
        var outcomes = new List<PlannedPurchase>();
        foreach (var (outcome, rewards) in Outcomes(sourceBox))
        {
            if (rewards.Cast<JsonObject>().Any(r => Str(r["kind"]) == "item" && Int(Descriptor(r)["container"]) == 2))
                throw new ArgumentException("Hộp có phần thưởng cùng ngăn chưa được kiểm tra.");
            var next = state.Clone(); Grant(next, rewards, nextUuid, now); // Preflight EVERY branch before selecting. No free rerolls.
            var owned = Lookup(next, reference); owned.Count--; next.Bag(2).RemoveAll(i => i.Count == 0);
            outcomes.Add(new(outcome, next, PublicRewards(rewards)));
        }
        var boxQuote = new JsonObject
        {
            ["kind"] = "open_box",
            ["profile_id"] = accountId,
            ["policy"] = "all_or_nothing",
            ["item_id"] = itemId,
            ["name"] = sourceBox["name"]!.DeepClone(),
            ["quantity"] = 1,
            ["box"] = PublicBox(sourceBox)
        };
        return new(boxQuote, outcomes);
    }
    private static BagItem Lookup(PlayerState state, JsonObject reference)
    {
        var item = state.Bag(2).SingleOrDefault(i => i.Uuid == Str(reference["uuid"]) && i.TemplateId == Int(reference["template_id"])
            && i.Count == Int(reference["count"]) && i.SlotNo == Int(reference["slot_no"])) ?? throw new ArgumentException("Vật phẩm đã thay đổi; hãy chọn lại.");
        if (state.Bags.Values.SelectMany(b => b).Count(i => i.Uuid == item.Uuid) != 1 || state.Bag(2).Count(i => i.SlotNo == item.SlotNo) != 1)
            throw new ArgumentException("Vật phẩm bị trùng UUID hoặc ô túi; chưa tiêu vật phẩm.");
        if (item.LifeTime != 0 || (item.ExtFlag & ~17u) != 0) throw new ArgumentException("Vật phẩm có thời hạn hoặc đang dùng không thể mở.");
        return item;
    }
    private void RequireUsableMain(PlayerState state, JsonObject box)
    {
        if (Str(box["mode"]) != "random") return;
        foreach (var reward in ((JsonArray)box["main_rewards"]!).Cast<JsonObject>())
        {
            var desc = Descriptor(reward);
            if (Bool(desc["unique"]) && IsOwned(state, desc)) throw new ArgumentException("Đã sở hữu phần thưởng vĩnh viễn trong hộp; chưa trừ tiền.");
        }
    }
    private static bool IsOwned(PlayerState state, JsonObject desc) => Str(desc["kind"]) == "tank"
        ? state.Tanks.Any(t => t.TankId == Int(desc["id"]) && t.ContainerType == 0)
        : state.Bag(Int(desc["container"])).Any(i => i.TemplateId == Int(desc["id"]) && i.Count > 0 && i.LifeTime == 0);
    public static IReadOnlyList<(string Outcome, JsonArray Rewards)> Outcomes(JsonObject box)
    {
        if (Str(box["mode"]) == "fixed") return [("fixed", (JsonArray)box["fixed_rewards"]!.DeepClone())];
        if (Str(box["mode"]) != "random" || Int(box["main_percent"]) != 10 || Int(box["material_percent"]) != 90 || Str(box["duplicate_policy"]) != "reject_owned_unique_main")
            throw new ArgumentException("Hộp chưa có cấu hình phần thưởng đã kiểm tra.");
        var rows = new List<(string, JsonArray)>();
        foreach (string key in new[] { "main", "material" })
            foreach (JsonObject reward in ((JsonArray)box[key + "_rewards"]!).Cast<JsonObject>()) rows.Add((key, new JsonArray(reward.DeepClone())));
        if (!rows.Any(r => r.Item1 == "main") || !rows.Any(r => r.Item1 == "material")) throw new InvalidDataException("Empty box pool.");
        return rows;
    }
    public static PlannedPurchase Select(IReadOnlyList<PlannedPurchase> values, Func<int, int> draw)
    {
        if (values.Count == 1 && values[0].Outcome is "fixed" or "purchase") return values[0];
        string outcome = draw(100) < 10 ? "main" : "material";
        var pool = values.Where(v => v.Outcome == outcome).ToArray();
        if (pool.Length == 0) throw new InvalidDataException("Empty outcome pool.");
        return pool[pool.Length == 1 ? 0 : draw(pool.Length)];
    }
    private void Grant(PlayerState state, JsonArray grants, Func<string> nextUuid, uint now)
    {
        if (grants.Count is < 1 or > 16) throw new ArgumentException("Phần thưởng cần từ 1 đến 16 dòng.");
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonObject reward in grants.Cast<JsonObject>())
        {
            var desc = Descriptor(reward); string key = Str(desc["key"]), kind = Str(desc["kind"]); int quantity = Int(reward["quantity"]);
            if (!keys.Add(key) || quantity < 1 || quantity > Int(desc["max_quantity"])) throw new ArgumentException("Số lượng phần thưởng không hợp lệ.");
            if (kind == "currency")
            {
                int index = Str(desc["id"]) switch { "cash" => 0, "golden" => 1, "gift" => 2, _ => throw new InvalidDataException("Unsupported reward currency.") };
                state.Currency[index] = checked(state.Currency[index] + quantity); continue;
            }
            if (kind == "tank")
            {
                if (quantity != 1 || IsOwned(state, desc)) throw new ArgumentException("Đã sở hữu tank vĩnh viễn; chưa trừ tiền.");
                int id = Int(desc["id"]); _ = SourceRules.Require(tables, "TankUpTemplate_table", ("nTankId", id), ("nLevel", 1));
                state.Tanks.Add(new() { Uuid = "mail-tank-" + nextUuid(), TankId = id, Level = 1 }); continue;
            }
            int container = Int(desc["container"]), maximum = Int(desc["stack_max"]), level = desc["level"] is null ? 0 : Int(desc["level"]);
            var template = SourceRules.Item(tables, Int(desc["id"]));
            if (template.Int("nContType") != container || template.Int("iStackMax") != maximum || template.Int("nAutoUse") != 0)
                throw new ArgumentException("Mặt hàng không khớp cơ chế hiện tại; chưa thay đổi gì.");
            int capacity = container switch { 2 => state.GroceryCapacity, 3 => 135, 4 => 100, 5 => 135, 6 => 512, 7 => 80, 9 => 80, 10 => 100, _ => throw new InvalidDataException("Unsupported container.") };
            var bag = state.Bag(container); var occupied = bag.Select(i => (int)i.SlotNo).ToHashSet();
            if (occupied.Count != bag.Count || occupied.Any(i => i < 0 || i >= capacity)) throw new ArgumentException("Ô túi hiện tại không hợp lệ.");
            if (Bool(desc["unique"]) && IsOwned(state, desc)) throw new ArgumentException("Đã sở hữu vật phẩm vĩnh viễn; chưa trừ tiền.");
            int remaining = quantity;
            foreach (var item in bag.Where(i => i.TemplateId == Int(desc["id"]) && i.Count > 0 && i.LifeTime == 0
                && i.Level == level && i.UpgradeLevel == 0 && i.Rank == 0))
            {
                if (item.Count > maximum) throw new ArgumentException("Số lượng trong túi vượt giới hạn gốc.");
                int take = Math.Min(remaining, maximum - item.Count); item.Count += take; remaining -= take;
            }
            while (remaining > 0)
            {
                int slot = Enumerable.Range(0, capacity).FirstOrDefault(i => !occupied.Contains(i), -1);
                if (slot < 0) throw new ArgumentException("Túi không đủ chỗ; chưa trừ tiền.");
                int take = Math.Min(remaining, maximum);
                bag.Add(new()
                {
                    Uuid = "mail-item-" + nextUuid(),
                    TemplateId = Int(desc["id"]),
                    Count = take,
                    SlotNo = checked((short)slot),
                    ExtFlag = 1,
                    Level = checked((byte)level),
                    CreateTime = now
                });
                occupied.Add(slot); remaining -= take;
            }
        }
    }
}
