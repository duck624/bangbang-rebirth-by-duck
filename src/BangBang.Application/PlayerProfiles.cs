using System.Security.Cryptography;
using System.Text.Json;
using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

public sealed record PlayerProfileSnapshot(long AccountId, string Username, PlayerState State);
public sealed record ProfileCommandResult(PlayerProfileSnapshot Profile, IReadOnlyList<NativeNotification> Notifications, bool Replayed);
public sealed class StaleProfileException : Exception
{
    public StaleProfileException() : base("Dữ liệu đã thay đổi ở phiên khác. Đã tải lại dữ liệu; hãy kiểm tra trước khi thử lại.") { }
}
public interface IPlayerProfiles
{
    IReadOnlyList<NativeNotification>? Receipt(string username, string operationId);
    PlayerProfileSnapshot Get(string username);
    ProfileCommandResult Execute(string username, ProfileCommand request, string fingerprint,
        Func<PlayerState, IReadOnlyList<NativeNotification>> mutate);
}
public sealed record CosmeticOffer(int ItemId, int Container, int GoodsId, int Price);
public sealed record SkinEffectMap(
    int TankId,
    IReadOnlyDictionary<int, int> Skill,
    IReadOnlyDictionary<int, int> Buff,
    IReadOnlyDictionary<int, int> Scene,
    IReadOnlyDictionary<int, int> Npc);
public interface IPresentationCatalog
{
    IReadOnlyList<CosmeticOffer> Cosmetics { get; }
    bool SkinSupported(int item, int tank, int external);
    bool CosmeticSupported(int item, int container);
    SkinEffectMap? SkinEffects(int tank, int external) => null;
}
public sealed class PlayerProfileCommands(IPlayerProfiles profiles, ISourceTables tables, IPresentationCatalog visuals, CrystalRules crystals, HelperRules helpers)
{
    public PlayerProfileSnapshot Get(string username) => profiles.Get(username);
    public ProfileCommandResult Execute(string username, ProfileCommand request)
    {
        if (request.OperationId is null || request.OperationId.Length is < 1 or > 64 || request.OperationId.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_')))
            throw new ArgumentException("Mã thao tác không hợp lệ.");
        if (request.ExpectedRevision < 0 || request.Payload is null || request.Payload.Length > 24000) throw new ArgumentException("Gói thao tác không hợp lệ.");
        byte[] bytes;
        try { bytes = Convert.FromBase64String(request.Payload); } catch (FormatException) { throw new ArgumentException("Payload không hợp lệ."); }
        if (bytes.Length > 17000) throw new ArgumentException("Gói thao tác quá dài.");
        byte[] content = new byte[bytes.Length + 2];
        System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(content, request.MessageId); bytes.CopyTo(content, 2);
        string fingerprint = Convert.ToHexStringLower(SHA256.HashData(content));
        // All mutable native out-of-match operations pass one transaction and owner-bound receipt.
        return profiles.Execute(username, request, fingerprint, state => Apply(state, request.MessageId, bytes));
    }
    private IReadOnlyList<NativeNotification> Apply(PlayerState state, ushort mid, byte[] payload)
    {
        var r = new NativeReader(payload); var replies = new List<NativeNotification>();
        string NewUuid() => "crystal-" + Guid.NewGuid().ToString("N");
        uint now = checked((uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        switch (mid)
        {
            case 200: // Native set-primary, bound to owned UUID.
                {
                    string uuid = r.String(); r.End(); var tank = state.Tank(uuid); state.SelectedTankId = tank.TankId;
                    replies.Add(ProfileWire.Tank(state, tank, 8)); break;
                }
            case 203:
            case 204:
                {
                    string uuid = r.String(); if (mid == 204 && r.U32() != 0) throw new ArgumentException("Chỉ hỗ trợ cường hóa bằng nguyên liệu.");
                    r.End(); GarageRules.Upgrade(state, tables, uuid, mid == 204);
                    replies.Add(ProfileWire.Tank(state, state.Tank(uuid), mid == 204 ? 4 : 2));
                    replies.AddRange(ProfileWire.Bags(state)); break;
                }
            case 207:
                {
                    string uuid = r.String(), skin = r.String(); int container = r.U8(); r.End();
                    if (container != 0) throw new ArgumentException("Tank thuê không thể đổi skin.");
                    if (skin.Length == 0 || skin.StartsWith("level-look:", StringComparison.Ordinal)) GarageRules.EquipLevelLook(state, uuid, skin);
                    else
                    {
                        var tank = state.Tank(uuid);
                        var item = state.Bag(6).SingleOrDefault(i => i.Uuid == skin && i.Count > 0 && i.LifeTime == 0)
                            ?? throw new ArgumentException("Bạn chưa sở hữu skin vĩnh viễn này.");
                        var template = SourceRules.Item(tables, item.TemplateId);
                        int external = template.Int("iReuseB");
                        if (template.Int("nType") != 29 || template.Int("iReuseA") != tank.TankId || !visuals.SkinSupported(item.TemplateId, tank.TankId, external))
                            throw new ArgumentException("Skin không thuộc tank này hoặc chưa được kiểm tra tài nguyên.");
                        tank.ExternalId = external;
                    }
                    replies.Add(ProfileWire.Tank(state, state.Tank(uuid), 10)); break;
                }
            case 210:
                {
                    string uuid = r.String(); int halo = r.Id(); r.End(); GarageRules.EquipHalo(state, tables, uuid, halo);
                    replies.Add(ProfileWire.Packet(1160, w => w.U8(1).String(uuid).U32(halo))); break;
                }
            case 79:
                state.SettingFlag = r.U32(); r.End(); replies.Add(ProfileWire.Packet(1036, w => w.U32(state.SettingFlag))); break;
            case 88:
                {
                    string json = r.String(16384); r.End(); System.Text.Json.Nodes.JsonObject options;
                    try { options = System.Text.Json.Nodes.JsonNode.Parse(json) as System.Text.Json.Nodes.JsonObject ?? throw new JsonException(); }
                    catch (JsonException) { throw new ArgumentException("Thiết lập cần là một đối tượng JSON."); }
                    // Same full-object persistence as player_settings.py; known array shape is checked.
                    foreach (string key in new[] { "skillSlot", "keyBoardSet" })
                        if (options.ContainsKey(key) && options[key] is not System.Text.Json.Nodes.JsonArray) throw new ArgumentException("Thiết lập phím cần là danh sách.");
                    state.Options = options; replies.Add(ProfileWire.Packet(1047, w => w.String(json))); break;
                }
            case 75:
                {
                    string name = r.String(96); if (r.I32() != 0) throw new ArgumentException("Yêu cầu đổi tên không hợp lệ.");
                    r.End(); GarageRules.Rename(state, name);
                    replies.AddRange(ProfileWire.Bags(state)); break; // HTTP snapshot carries the committed display name.
                }
            case 250:
                {
                    int kind = r.I32(), goods = r.Id(), coin = r.Id(), price = r.I32(), count = r.I32(), n = r.U16();
                    if (n > 6) throw new ArgumentException("Yêu cầu thanh toán không hợp lệ.");
                    var coins = new Dictionary<int, int>();
                    for (int i = 0; i < n; i++)
                    {
                        int key = r.Id(), value = r.I32();
                        if (key is < 1 or > 6 || value < 0 || !coins.TryAdd(key, value)) throw new ArgumentException("Yêu cầu thanh toán không hợp lệ.");
                    }
                    r.End();
                    if (kind != 1 || coin != 2 || price != 100 || count != 1 || coins.GetValueOrDefault(2) != 100 || coins.Any(c => c.Key != 2 && c.Value != 0))
                        throw new ArgumentException("Mỗi avatar/nền mua một lần, giá 100 bạc và sở hữu vĩnh viễn.");
                    var offer = visuals.Cosmetics.SingleOrDefault(o => o.GoodsId == goods) ?? throw new ArgumentException("Món này chưa đủ tài nguyên để mở bán.");
                    var bag = state.Bag(offer.Container);
                    if (bag.Any(i => i.TemplateId == offer.ItemId && i.Count > 0)) throw new ArgumentException("Bạn đã sở hữu món này vĩnh viễn.");
                    if (state.Currency[1] < 100) throw new ArgumentException("Bạn không đủ 100 bạc.");
                    int capacity = offer.Container == 4 ? 100 : 80;
                    var occupied = bag.Select(i => (int)i.SlotNo).ToHashSet();
                    int slot = Enumerable.Range(0, capacity).FirstOrDefault(i => !occupied.Contains(i), -1);
                    if (slot < 0) throw new ArgumentException("Túi avatar/nền đã đầy.");
                    bag.Add(new() { Uuid = "cosmetic-" + Guid.NewGuid().ToString("N"), TemplateId = offer.ItemId, Count = 1, CreateTime = now, SlotNo = checked((short)slot) });
                    state.Currency[1] -= 100; replies.Add(ProfileWire.Currency(state)); replies.AddRange(ProfileWire.Bags(state)); break;
                }
            case 153:
                {
                    int container = r.Id(), slot = r.I16(); string target = r.String(); int count = r.I32(), auto = r.U8(); r.End();
                    if (container is not (4 or 7) || slot < (container == 7 ? -1 : 0) || count is not (0 or 1) || auto != 0 || target.Length != 0)
                        throw new ArgumentException("Chỉ hỗ trợ chọn avatar/nền của chính bạn.");
                    bool removing = container == 7 && slot == -1;
                    var item = state.Bag(container).SingleOrDefault(i => i.SlotNo == slot && i.Count > 0 && i.LifeTime == 0);
                    if (!removing && (item is null || !visuals.CosmeticSupported(item.TemplateId, container))) throw new ArgumentException("Không tìm thấy avatar/nền đã kiểm tra trong túi.");
                    foreach (var other in state.Bag(container)) other.ExtFlag = other.ExtFlag & ~32u | (ReferenceEquals(other, item) ? 32u : 0u);
                    if (container == 4) state.AvatarId = item!.TemplateId; else state.DecorateId = removing ? 0 : item!.TemplateId;
                    replies.AddRange(ProfileWire.Bags(state));
                    if (container == 4) replies.Add(ProfileWire.Packet(1023, w => w.U32(state.AvatarId)));
                    else replies.Add(ProfileWire.Packet(85, w => w.U8(1).U32(state.DecorateId).String("")));
                    break;
                }
            case 166:
                {
                    string uuid = r.String(); r.End(); helpers.Equip(state, uuid);
                    replies.Add(ProfileWire.Packet(1056, w => w.String(state.ActiveCompanionUuid))); break;
                }
            case 156:
            case 157:
            case 158:
            case 159:
                {
                    int slot = r.I16(); var pet = helpers.Pet(state, slot).Item; int action, old, updated; bool success;
                    if (mid == 156)
                    {
                        int chip = r.I32(); r.End(); var result = helpers.Feed(state, slot, chip);
                        action = 31; old = result.Old; updated = result.New; success = true;
                    }
                    else if (mid == 159)
                    {
                        int other = r.I16(); r.End(); helpers.Transfer(state, slot, other);
                        action = 34; old = 0; updated = 0; success = true;
                    }
                    else
                    {
                        int[] slots = [];
                        if (mid == 158)
                        {
                            int count = r.U16(); if (count > 3) throw new ArgumentException("Tối đa ba vật liệu tăng tỷ lệ.");
                            slots = Enumerable.Range(0, count).Select(_ => r.I16()).ToArray();
                        }
                        r.End(); var result = helpers.Upgrade(state, slot, mid - 156, slots, RandomNumberGenerator.GetInt32);
                        action = 31 + mid - 156; old = result.Old; updated = result.New; success = result.Success;
                        replies.Add(ProfileWire.Currency(state));
                    }
                    replies.AddRange(ProfileWire.Bags(state));
                    replies.Add(ProfileWire.Packet(1106, w => w.U32(action).U8(success ? 1 : 0).U32(0).String(pet.Uuid).I32(old).I32(updated))); break;
                }
            case 423:
                r.End(); replies.AddRange(ProfileWire.Boards(state)); break;
            case 424:
                {
                    int board = r.Id(); int[] items = Enumerable.Range(0, 30).Select(_ => r.Id()).ToArray(); r.End();
                    crystals.SaveBoard(state, board, items); replies.AddRange(ProfileWire.Boards(state));
                    replies.Add(ProfileWire.Packet(1456, w => w.U32(0))); break;
                }
            case 425:
                {
                    int board = r.Id(); string name = r.String(128); r.End(); CrystalRules.RenameBoard(state, board, name);
                    replies.AddRange(ProfileWire.Boards(state)); replies.Add(ProfileWire.Packet(1457, w => w.U32(0))); break;
                }
            case 427:
                {
                    int board = r.Id(); string uuid = r.String(); r.End(); CrystalRules.EquipBoard(state, uuid, board);
                    replies.Add(ProfileWire.Tank(state, state.Tank(uuid), 19)); break;
                }
            case 430:
                {
                    int kind = r.Id(); r.End();
                    int[] ids = crystals.Craft(state, kind, RandomNumberGenerator.GetInt32, NewUuid, now);
                    replies.Add(ProfileWire.Packet(1045, w => w.U16(2).U32(284).I32(state.CrystalRolls[0] % 5).U32(285).I32(state.CrystalRolls[1] % 5)));
                    replies.Add(ProfileWire.Award(ids, 19)); replies.Add(ProfileWire.Currency(state)); replies.AddRange(ProfileWire.Bags(state)); break;
                }
            case 426:
                {
                    if (r.U32() != 1) throw new ArgumentException("Yêu cầu bán tinh thể không hợp lệ.");
                    int count = r.U16(); if (count is < 1 or > 1000) throw new ArgumentException("Số lượng tinh thể không hợp lệ.");
                    int[] ids = Enumerable.Range(0, count).Select(_ => r.Id()).ToArray(); r.End();
                    crystals.Dismantle(state, ids, NewUuid, now); replies.AddRange(ProfileWire.Bags(state)); replies.Add(ProfileWire.Packet(1459, w => w.U32(0))); break;
                }
            case 155:
                {
                    int count = r.U16(); if (count is < 1 or > 100) throw new ArgumentException("Số công thức không hợp lệ.");
                    var requests = Enumerable.Range(0, count).Select(_ => (r.Id(), r.Id())).ToArray();
                    if (r.U16() != 0) throw new ArgumentException("Đổi tinh thể chỉ dùng mảnh tinh thể.");
                    r.End(); int[] ids = crystals.Exchange(state, requests, NewUuid, now);
                    replies.AddRange(ProfileWire.Bags(state)); replies.Add(ProfileWire.Award(ids, 8)); break;
                }
            default: throw new ArgumentException("Thông điệp này chưa chuyển sang C#: " + mid + ".");
        }
        return replies;
    }
}

public static class ProfileWire
{
    public static NativeNotification Packet(ushort mid, Action<NativeWriter> write)
    {
        using var w = new NativeWriter(); write(w); return new(mid, Convert.ToBase64String(w.Bytes()));
    }
    public static void WriteTank(NativeWriter w, PlayerState state, OwnedTank t) => w.String(t.Uuid).U32(t.TankId).U8(t.Level).U32(t.Exp)
        .U32(t.TankId == state.SelectedTankId ? 2 : 0).U8(t.StrengthenLevel).U32(t.ExternalId).U32(0).U32(0).U8(t.ContainerType)
        .U8(0).U8(0).U32(0).U32(t.HaloId).U8(0).U32(0).U8(t.StrengthenCount).U32(t.CommonSkillId).U8(t.CrystalSchemeId).String("").U32(0).I32(0);
    public static NativeNotification Tank(PlayerState state, OwnedTank tank, int op) => Packet(1151, w => { WriteTank(w, state, tank); w.U8(op); });
    public static void WriteItem(NativeWriter w, BagItem item) => w.String(item.Uuid).U32(item.TemplateId).U32(item.LifeTime).U32(item.ExtFlag)
        .I32(item.Count).U8(item.Level).U8(item.UpgradeLevel).I32(item.Exp).U8(item.Rank).I32(item.UpgradeCost).I32(item.RankCost).U32(item.CreateTime).I16(item.SlotNo);
    public static IEnumerable<NativeNotification> Bags(PlayerState state) => state.Bags.OrderBy(b => b.Key).Select(b => Packet(1100, w =>
    { w.U32(b.Key).U16(b.Value.Count); foreach (var item in b.Value) WriteItem(w, item); w.U8(3); }));
    public static NativeNotification Currency(PlayerState state) => Packet(1039, w => { w.U16(2).U16(0); foreach (int c in state.Currency) w.I32(c); });
    public static NativeNotification[] Boards(PlayerState state) =>
    [
        Packet(1455, w => { w.U16(state.Boards.Count); foreach (var b in state.Boards.OrderBy(b => b.Key)) w.U32(b.Key).String(b.Value.Name); }),
        Packet(1454, w => { w.U16(state.Boards.Count); foreach (var b in state.Boards.OrderBy(b => b.Key)) { w.U32(b.Key); foreach (int i in b.Value.Items) w.U32(i); } })
    ];
    public static NativeNotification Award(int[] ids, int kind) => Packet(1104, w =>
    {
        var entries = kind == 19 ? ids.Select(i => (Id: i, Count: 1)).ToArray() : ids.GroupBy(i => i).Select(g => (Id: g.Key, Count: g.Count())).ToArray();
        w.U32(kind).I32(0).I32(0).I32(0).I32(0).U16(1).U32(0).U16(entries.Length);
        foreach (var entry in entries) w.U32(entry.Id).I32(entry.Count);
        w.U16(0).I32(0).U16(0).U8(1).U32(0);
    });
}
