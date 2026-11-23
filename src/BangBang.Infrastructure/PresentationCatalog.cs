using System.Text.Json;
using BangBang.Application;

namespace BangBang.Infrastructure;

public sealed class PresentationCatalog : IPresentationCatalog
{
    private readonly HashSet<(int Item, int Tank, int External)> _skins = [];
    private readonly HashSet<(int Item, int Container)> _cosmetics = [];
    public IReadOnlyList<CosmeticOffer> Cosmetics { get; }
    public PresentationCatalog(string originalClient)
    {
        using var garage = JsonDocument.Parse(File.ReadAllText(Path.Combine(originalClient, "m8_garage_catalog.json")));
        foreach (var skin in garage.RootElement.GetProperty("skins").EnumerateArray())
            if (skin.GetProperty("ready").GetBoolean()) _skins.Add((skin.GetProperty("itemId").GetInt32(), skin.GetProperty("tankId").GetInt32(), skin.GetProperty("externalId").GetInt32()));
        foreach (string file in new[] { "m81333_skins_catalog.json", "m81334_skins_catalog.json", "m81335_skins_catalog.json" })
        {
            using var sidecar = JsonDocument.Parse(File.ReadAllText(Path.Combine(originalClient, file)));
            if (sidecar.RootElement.GetProperty("schemaVersion").GetInt32() != 1) throw new InvalidDataException("Skin sidecar version changed.");
            foreach (var pinned in sidecar.RootElement.GetProperty("source").GetProperty("baselineCatalogSha256").EnumerateObject())
            {
                if (Path.GetFileName(pinned.Name) != pinned.Name || Path.GetExtension(pinned.Name) != ".json") throw new InvalidDataException("Invalid pinned catalog path.");
                using var stream = File.OpenRead(Path.Combine(originalClient, pinned.Name));
                if (Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(stream)) != pinned.Value.GetString()) throw new InvalidDataException("Pinned skin catalog SHA changed.");
            }
            foreach (var target in sidecar.RootElement.GetProperty("targets").EnumerateArray())
            {
                int tank = target.GetProperty("tankId").GetInt32(), external = target.GetProperty("externalId").GetInt32();
                if (file == "m81333_skins_catalog.json")
                {
                    if (target.GetProperty("dependency").GetProperty("nativeSupport").GetString() != "ready") continue;
                    foreach (var item in target.GetProperty("items").EnumerateArray()) _skins.Add((item.GetProperty("itemId").GetInt32(), tank, external));
                }
                else if (target.GetProperty("ready").GetBoolean()) _skins.Add((target.GetProperty("itemId").GetInt32(), tank, external));
            }
        }
        using (var lac = JsonDocument.Parse(File.ReadAllText(Path.Combine(originalClient, "m81333_lac_skin_catalog.json"))))
            if (lac.RootElement.GetProperty("tankId").GetInt32() == 10000094 && lac.RootElement.GetProperty("externalId").GetInt32() == 10689 && lac.RootElement.GetProperty("itemId").GetInt32() == 2909413)
                _skins.Add((2909413, 10000094, 10689));
            else throw new InvalidDataException("Lac source skin identity changed.");
        using var account = JsonDocument.Parse(File.ReadAllText(Path.Combine(originalClient, "m8_account_catalog.json")));
        var cosmetics = new List<CosmeticOffer>();
        foreach (var item in account.RootElement.GetProperty("cosmetics").EnumerateArray())
        {
            int id = item.GetProperty("itemId").GetInt32(), container = item.GetProperty("containerType").GetInt32(), price = item.GetProperty("price").GetInt32();
            if (container is not (4 or 7) || price != 100 || item.GetProperty("coinType").GetInt32() != 2) throw new InvalidDataException("Source cosmetic price/container changed.");
            _cosmetics.Add((id, container)); cosmetics.Add(new(id, container, item.GetProperty("goodsId").GetInt32(), price));
        }
        Cosmetics = cosmetics.AsReadOnly();
    }
    public bool SkinSupported(int item, int tank, int external) => _skins.Contains((item, tank, external));
    public bool CosmeticSupported(int item, int container) => _cosmetics.Contains((item, container));
}
