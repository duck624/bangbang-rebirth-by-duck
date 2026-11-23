using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BangBang.Contracts;
using BangBang.Domain;

namespace BangBang.Application;

/// <summary>Ports normal_shop preview/apply/status: owner/session proof, unchanged source prices, atomic receipts.</summary>
public sealed class ShopTransactions(IPlayerProfiles profiles, ShopRules shop)
{
    private readonly byte[] _secret = RandomNumberGenerator.GetBytes(32);
    private readonly string _generation = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
    private static string Revision(PlayerState state, JsonObject quote) => CanonicalJson.Hash(new JsonObject
    {
        ["state"] = JsonSerializer.SerializeToNode(state, CatalogJson.Options),
        ["quote"] = quote.DeepClone()
    });
    public JsonObject PublicCatalog() => shop.PublicCatalog();
    private static string Str(JsonObject obj, string key) => obj[key]?.GetValue<string>() ?? throw new ArgumentException("Thiếu trường " + key + ".");
    private static string Ident(JsonObject obj, string key)
    {
        string value = Str(obj, key);
        if (value.Length is < 1 or > 64 || value.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_'))) throw new ArgumentException("Mã giao dịch không hợp lệ.");
        return value;
    }
    public static bool IsStatus(ProfileCommand command)
    {
        if (command.MessageId != 60008 || command.Payload is null || command.Payload.Length > 24000) return false;
        try { return Read(Convert.FromBase64String(command.Payload))["action"]?.GetValue<string>() == "status"; }
        catch (FormatException) { throw new ArgumentException("Payload không hợp lệ."); }
    }
    private static JsonObject Read(byte[] payload)
    {
        var r = new NativeReader(payload); string json = r.String(32768); r.End();
        try
        {
            using var document = JsonDocument.Parse(json);
            void Unique(JsonElement value)
            {
                if (value.ValueKind == JsonValueKind.Object)
                {
                    var keys = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var entry in value.EnumerateObject()) { if (!keys.Add(entry.Name)) throw new JsonException(); Unique(entry.Value); }
                }
                else if (value.ValueKind == JsonValueKind.Array) foreach (var child in value.EnumerateArray()) Unique(child);
            }
            Unique(document.RootElement);
            return JsonNode.Parse(json) as JsonObject ?? throw new JsonException();
        }
        catch (JsonException) { throw new ArgumentException("JSON giao dịch không hợp lệ."); }
    }
    private JsonObject Proof(string user, string session, string operation, JsonObject intent, JsonObject quote, string revision, long expires)
    {
        var signed = new JsonObject
        {
            ["profile"] = user,
            ["session"] = session,
            ["generation"] = _generation,
            ["operation_id"] = operation,
            ["intent"] = CanonicalJson.Hash(intent),
            ["revision"] = revision,
            ["quote"] = quote.DeepClone(),
            ["expires"] = expires
        };
        string token = Convert.ToHexStringLower(HMACSHA256.HashData(_secret, Encoding.UTF8.GetBytes(CanonicalJson.Text(signed))));
        return new() { ["generation"] = _generation, ["revision"] = revision, ["expires"] = expires, ["token"] = token };
    }
    private static NativeNotification Notify(JsonObject value) => ProfileWire.Packet(60009, w => w.String(CanonicalJson.Text(value)));
    private static JsonObject Receipt(IReadOnlyList<NativeNotification> packets)
    {
        var packet = packets.LastOrDefault(p => p.MessageId == 60009) ?? throw new InvalidDataException("Shop receipt missing.");
        var r = new NativeReader(Convert.FromBase64String(packet.Payload));
        return (JsonObject)(JsonNode.Parse(r.String(60000))?["receipt"]?.DeepClone() ?? throw new InvalidDataException("Invalid shop receipt."));
    }
    public ProfileCommandResult Execute(string username, string session, ProfileCommand transport)
    {
        if (transport.MessageId != 60008 || transport.Payload is null || transport.Payload.Length > 24000) throw new ArgumentException("Gói shop không hợp lệ.");
        byte[] payload;
        try { payload = Convert.FromBase64String(transport.Payload); } catch (FormatException) { throw new ArgumentException("Payload không hợp lệ."); }
        JsonObject request = Read(payload);
        string requestId = Ident(request, "request_id"), operation = Ident(request, "operation_id"), action = Str(request, "action");
        string[] keys = action switch
        {
            "status" => ["v", "request_id", "operation_id", "action"],
            "preview" => ["v", "request_id", "operation_id", "action", "intent"],
            "apply" => ["v", "request_id", "operation_id", "action", "intent", "proof"],
            _ => throw new ArgumentException("Thao tác shop không hợp lệ.")
        };
        if (request["v"]?.GetValue<int>() != 1 || !request.Select(p => p.Key).ToHashSet().SetEquals(keys)) throw new ArgumentException("Gói shop chứa trường ngoài hợp đồng.");
        var profile = profiles.Get(username);
        JsonObject Response() => new()
        {
            ["v"] = 1,
            ["request_id"] = requestId,
            ["operation_id"] = operation,
            ["action"] = action,
            ["profile_id"] = profile.AccountId,
            ["ok"] = true
        };
        var known = profiles.Receipt(username, "shop/" + operation);
        if (action == "status")
        {
            var response = Response(); response["status"] = known is null ? "not_committed" : "committed";
            response["receipt"] = known is null ? null : Receipt(known);
            return new(profile, [Notify(response)], known is not null);
        }
        JsonObject intent = ShopRules.Intent(request["intent"] as JsonObject ?? throw new ArgumentException("Thiếu thao tác shop."));
        string intentHash = CanonicalJson.Hash(intent);
        if (known is not null)
        {
            JsonObject old = Receipt(known);
            if (old["intent_hash"]?.GetValue<string>() != intentHash) throw new ArgumentException("Mã giao dịch đã dùng cho nội dung khác.");
            var response = Response(); response["status"] = "committed"; response["duplicate"] = true; response["receipt"] = old;
            return new(profile, [Notify(response)], true);
        }
        string NewUuid() => Guid.NewGuid().ToString("N");
        uint now = checked((uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var plan = shop.Plan(profile.State, profile.AccountId, intent, NewUuid, now);
        string revision = Revision(profile.State, plan.Quote);
        if (action == "preview")
        {
            var response = Response(); response["status"] = "preview"; response["intent_hash"] = intentHash; response["quote"] = plan.Quote.DeepClone();
            response["proof"] = Proof(username, session, operation, intent, plan.Quote, revision, now + 120L);
            return new(profile, [Notify(response)], false);
        }
        var proof = request["proof"] as JsonObject ?? throw new ArgumentException("Thiếu xác nhận giao dịch.");
        if (!proof.Select(p => p.Key).ToHashSet().SetEquals(["generation", "revision", "expires", "token"])) throw new ArgumentException("Xác nhận giao dịch không hợp lệ.");
        long expires = proof["expires"]?.GetValue<long>() ?? 0;
        JsonObject expected = Proof(username, session, operation, intent, plan.Quote, revision, expires);
        byte[] expectedToken = Encoding.UTF8.GetBytes(Str(expected, "token")), actualToken = Encoding.UTF8.GetBytes(Str(proof, "token"));
        if (expires < now || expires > now + 120L || Str(proof, "generation") != _generation || Str(proof, "revision") != revision
            || !CryptographicOperations.FixedTimeEquals(actualToken, expectedToken)) throw new ArgumentException("Xác nhận đã hết hạn hoặc dữ liệu đã đổi; hãy xem trước lại.");
        var command = transport with { ExpectedRevision = profile.State.Revision, OperationId = "shop/" + operation };
        var applied = profiles.Execute(username, command, "shop:" + intentHash, state =>
        {
            // Replan INSIDE the same database write transaction; the revision guard rejects a racing purchase.
            var current = shop.Plan(state, profile.AccountId, intent, NewUuid, now);
            if (Revision(state, current.Quote) != revision) throw new StaleProfileException();
            var chosen = ShopRules.Select(current.Outcomes, RandomNumberGenerator.GetInt32);
            state.Currency = chosen.State.Currency; state.Bags = chosen.State.Bags; state.Tanks = chosen.State.Tanks;
            var receipt = new JsonObject
            {
                ["operation_id"] = operation,
                ["profile_id"] = profile.AccountId,
                ["intent_hash"] = intentHash,
                ["committed_at"] = now,
                ["quote"] = current.Quote.DeepClone(),
                ["outcome"] = chosen.Outcome,
                ["rewards"] = chosen.Rewards.DeepClone()
            };
            var response = Response(); response["status"] = "committed"; response["duplicate"] = false; response["receipt"] = receipt;
            var notifications = new List<NativeNotification> { ProfileWire.Currency(state) }; notifications.AddRange(ProfileWire.Bags(state)); notifications.Add(Notify(response));
            foreach (var packet in notifications) if (Convert.FromBase64String(packet.Payload).Length + 8 > 65535) throw new ArgumentException("Dữ liệu vượt giới hạn gói tin; chưa mua.");
            return notifications;
        });
        if (!applied.Replayed) return applied;
        // A concurrent identical apply won the receipt. Return its current receipt without replaying old deltas.
        var committed = profiles.Receipt(username, "shop/" + operation)!; var duplicate = Response(); duplicate["status"] = "committed";
        duplicate["duplicate"] = true; duplicate["receipt"] = Receipt(committed);
        return applied with { Notifications = [Notify(duplicate)] };
    }
}
