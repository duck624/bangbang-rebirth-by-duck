using System.Text.Json.Nodes;
using BangBang.Domain;

namespace BangBang.Infrastructure;

public sealed class SourceShopCatalog : IShopCatalog
{
    private readonly JsonObject _source;
    // Consumers get their own tree; a preview must never mutate the shared allowlist.
    public JsonObject Source => (JsonObject)_source.DeepClone();
    public SourceShopCatalog(string file, ISourceTables? tables = null, string? localeFile = null)
    {
        _source = JsonNode.Parse(File.ReadAllText(file)) as JsonObject ?? throw new InvalidDataException("Missing source shop catalog.");
        var signed = (JsonObject)_source.DeepClone(); string revision = signed["revision"]!.GetValue<string>(); signed.Remove("revision");
        if (_source["v"]?.GetValue<int>() != 1 || CanonicalJson.Hash(signed) != revision) throw new InvalidDataException("Source shop catalog hash mismatch.");
        if (_source["offers"] is not JsonArray || _source["boxes"] is not JsonObject || _source["rewards"] is not JsonObject)
            throw new InvalidDataException("Invalid source shop catalog.");
        if (tables is not null && localeFile is not null)
        {
            using var locale = System.Text.Json.JsonDocument.Parse(File.ReadAllText(localeFile));
            var translations = locale.RootElement.GetProperty("translations");
            var items = tables.Rows("ItemTemplate_table").GroupBy(r => r.Int("nItemId")).ToDictionary(g => g.Key, g => g.Last());
            bool Han(string text) => text.Any(c => c is >= '\u3400' and <= '\u9fff' or >= '\uf900' and <= '\ufaff');
            string Translate(string text, int id, bool description)
            {
                if (!Han(text)) return text;
                if (translations.TryGetProperty(text, out var translated) && !Han(translated.GetString()!)) return translated.GetString()!;
                if (items.TryGetValue(id, out var item))
                {
                    string value = item.Text(description ? "szDesc" : "szName");
                    if (value.Length > 0 && !Han(value)) return value;
                }
                return description ? "Mô tả tiếng Việt đang được bổ sung." : "Vật phẩm " + id;
            }
            foreach (JsonObject offer in ((JsonArray)_source["offers"]!).Cast<JsonObject>())
            {
                int id = offer["itemId"]!.GetValue<int>();
                offer["name"] = Translate(offer["name"]!.GetValue<string>(), id, false);
                offer["description"] = Translate(offer["description"]!.GetValue<string>(), id, true);
            }
            foreach (var entry in (JsonObject)_source["rewards"]!)
            {
                var reward = (JsonObject)entry.Value!;
                if (reward["kind"]!.GetValue<string>() != "currency") reward["name"] = Translate(reward["name"]!.GetValue<string>(), reward["id"]!.GetValue<int>(), false);
            }
            foreach (var entry in (JsonObject)_source["boxes"]!)
            {
                var box = (JsonObject)entry.Value!; box["name"] = Translate(box["name"]!.GetValue<string>(), box["itemId"]!.GetValue<int>(), false);
            }
        }
        var ids = new HashSet<int>();
        foreach (JsonObject offer in ((JsonArray)_source["offers"]!).Cast<JsonObject>())
        {
            if (!ids.Add(offer["goodsId"]!.GetValue<int>()) || offer["available"]!.GetValue<bool>() != true || offer["maxCount"]!.GetValue<int>() is < 1 or > 99)
                throw new InvalidDataException("Invalid source offer.");
            foreach (JsonObject payment in ((JsonArray)offer["payments"]!).Cast<JsonObject>())
                if (payment["coinType"]!.GetValue<int>() is < 1 or > 3 || payment["price"]!.GetValue<int>() < 1 || payment["quantity"]!.GetValue<int>() < 1)
                    throw new InvalidDataException("Invalid source price.");
        }
    }
}
