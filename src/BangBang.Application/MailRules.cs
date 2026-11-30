using System.Globalization;
using System.Text.Json;
using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

/// <summary>
/// BA-002 Phase 1 mail reward allowlist and atomic bag/currency grant rules.
/// Supports currency[0..2] (cash/golden/gift) and runtime-supported bag items (cont 2,3,4,5,7,9,10);
/// explicitly blocks nAutoUse items, rental/VIP cards, and tank/skin grants (Phase 2).
/// </summary>
public static class MailRules
{
    public const int MailCapacity = 30;
    public const long ClaimRetentionSeconds = 12 * 60 * 60; // 12 hours
    public const int MaxRewardsPerMail = 16;
    public const int MaxCurrencyQuantity = 2_000_000_000;
    public const int MaxItemQuantity = 99_999;

    public static readonly IReadOnlyDictionary<string, (int Index, string DisplayName)> Currencies =
        new Dictionary<string, (int, string)>(StringComparer.Ordinal)
        {
            ["cash"] = (0, "Xu"),
            ["golden"] = (1, "Bạc"),
            ["gift"] = (2, "Xu khóa")
        };

    private static readonly IReadOnlyDictionary<int, int> ContainerCapacities = new Dictionary<int, int>
    {
        [2] = 135,
        [3] = 135,
        [4] = 100,
        [5] = 135,
        [7] = 80,
        [9] = 80,
        [10] = 100
    };

    private static readonly HashSet<int> AllowedContainers = [2, 3, 4, 5, 7, 9, 10];

    public static IReadOnlyList<MailRewardDto> ValidateAndNormalizeRewards(
        IReadOnlyList<AdminMailRewardInput>? inputs,
        ISourceTables tables)
    {
        if (inputs is null || inputs.Count == 0) return [];
        if (inputs.Count > MaxRewardsPerMail)
            throw new ArgumentException($"Mỗi thư tối đa {MaxRewardsPerMail} dòng quà.");

        var itemTable = tables.Rows("ItemTemplate_table");
        var normalized = new List<MailRewardDto>(inputs.Count);

        foreach (var raw in inputs)
        {
            string kind = (raw.Kind ?? "").Trim().ToLowerInvariant();
            string id = (raw.Id ?? "").Trim();
            if (kind == "currency")
            {
                if (!Currencies.TryGetValue(id, out var meta))
                    throw new ArgumentException($"Loại tiền tệ không hợp lệ: '{id}'. Chỉ hỗ trợ cash, golden, gift.");
                if (raw.Quantity is < 1 or > MaxCurrencyQuantity)
                    throw new ArgumentException($"Số lượng tiền tệ phải trong khoảng 1..{MaxCurrencyQuantity}.");
                normalized.Add(new("currency", id, meta.DisplayName, raw.Quantity));
            }
            else if (kind == "item")
            {
                if (!int.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out int itemId) || itemId <= 0)
                    throw new ArgumentException($"Mã vật phẩm không hợp lệ: '{id}'.");
                if (raw.Quantity is < 1 or > MaxItemQuantity)
                    throw new ArgumentException($"Số lượng vật phẩm phải trong khoảng 1..{MaxItemQuantity}.");

                var row = itemTable.LastOrDefault(r => r.Int("nItemId") == itemId)
                    ?? throw new ArgumentException($"Vật phẩm {itemId} không tồn tại trong ItemTemplate_table.");

                int cont = row.Int("nContType");
                int autoUse = row.Int("nAutoUse");
                int stackMax = row.Int("iStackMax");
                int timeLimit = row.Int("iTimeLimit");
                int useTime = row.Int("nUseTime");

                if (autoUse != 0)
                    throw new ArgumentException($"Vật phẩm {itemId} là loại tự sử dụng (nAutoUse={autoUse}), chưa hỗ trợ gửi qua thư.");
                if (timeLimit > 0 || useTime > 0)
                    throw new ArgumentException($"Vật phẩm {itemId} là vật phẩm có thời hạn/thẻ thuê, chưa hỗ trợ gửi qua thư.");
                if (cont is 0 or 6)
                    throw new ArgumentException($"Tặng tank/skin (cont={cont}) qua thư chưa mở ở Đợt 1.");
                if (!AllowedContainers.Contains(cont))
                    throw new ArgumentException($"Vật phẩm {itemId} thuộc kho không hỗ trợ (cont={cont}).");
                if (stackMax <= 0)
                    throw new ArgumentException($"Vật phẩm {itemId} có iStackMax không hợp lệ.");

                string name = row.Text("szName");
                if (string.IsNullOrWhiteSpace(name)) name = $"Vật phẩm #{itemId}";
                normalized.Add(new("item", itemId.ToString(CultureInfo.InvariantCulture), name.Trim(), raw.Quantity));
            }
            else
            {
                throw new ArgumentException($"Loại quà '{raw.Kind}' chưa được hỗ trợ ở Đợt 1 (chỉ hỗ trợ currency và item).");
            }
        }

        return normalized;
    }

    /// <summary>
    /// Atomically applies all rewards onto <paramref name="state"/>.
    /// Throws before mutating if any currency would overflow or any bag lacks capacity for the full reward set.
    /// </summary>
    public static void ApplyRewardsAtomic(PlayerState state, IReadOnlyList<MailRewardDto> rewards, ISourceTables tables)
    {
        if (rewards.Count == 0) return;

        // Pre-validate on a deep clone so failure never leaves partial grants.
        var clone = state.Clone();
        ApplyRewardsUnchecked(clone, rewards, tables);
        ApplyRewardsUnchecked(state, rewards, tables);
    }

    private static void ApplyRewardsUnchecked(PlayerState state, IReadOnlyList<MailRewardDto> rewards, ISourceTables tables)
    {
        var itemTable = tables.Rows("ItemTemplate_table");
        uint nowSec = (uint)Math.Max(0, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        foreach (var reward in rewards)
        {
            if (reward.Kind == "currency")
            {
                var (index, _) = Currencies[reward.Id];
                long next = (long)state.Currency[index] + reward.Quantity;
                if (next > MaxCurrencyQuantity)
                    throw new InvalidOperationException("Ví tiền đã đạt giới hạn tối đa, không thể nhận thêm quà này.");
                state.Currency[index] = (int)next;
            }
            else if (reward.Kind == "item")
            {
                int itemId = int.Parse(reward.Id, CultureInfo.InvariantCulture);
                var row = itemTable.LastOrDefault(r => r.Int("nItemId") == itemId)
                    ?? throw new InvalidOperationException($"Vật phẩm {itemId} không còn tồn tại trong cấu hình.");
                int cont = row.Int("nContType");
                int stackMax = Math.Max(1, row.Int("iStackMax"));
                int capacity = cont == 2
                    ? Math.Max(state.GroceryCapacity, 45)
                    : ContainerCapacities.GetValueOrDefault(cont, 100);
                var bag = state.Bag(cont);
                int remaining = reward.Quantity;

                // Fill existing partial stacks first.
                foreach (var existing in bag.Where(i => i.TemplateId == itemId && i.Count < stackMax))
                {
                    int add = Math.Min(remaining, stackMax - existing.Count);
                    existing.Count += add;
                    remaining -= add;
                    if (remaining == 0) break;
                }

                // Allocate new slots for remainder.
                var usedSlots = bag.Select(i => i.SlotNo).ToHashSet();
                short nextSlot = 0;
                while (remaining > 0)
                {
                    if (bag.Count >= capacity)
                        throw new InvalidOperationException("Túi đồ không đủ chỗ trống để nhận toàn bộ quà. Hãy dọn túi rồi nhận lại.");
                    while (usedSlots.Contains(nextSlot)) nextSlot++;
                    int chunk = Math.Min(remaining, stackMax);
                    bag.Add(new BagItem
                    {
                        Uuid = $"mail-{Guid.NewGuid():N}",
                        TemplateId = itemId,
                        Count = chunk,
                        CreateTime = nowSec,
                        SlotNo = nextSlot
                    });
                    usedSlots.Add(nextSlot);
                    remaining -= chunk;
                }
            }
        }
    }
}
