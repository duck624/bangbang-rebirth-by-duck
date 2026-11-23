using System.Collections.ObjectModel;
using System.Globalization;
using BangBang.Domain;

namespace BangBang.Infrastructure;

/// <summary>Exact cosmetic-only M35 overlay from skin_catalog_m35.py, never rewrites imported SQL/template files.</summary>
internal static class SourceItemOverlay
{
    public static IReadOnlyList<SourceRow> Apply(ISourceTables tables, IReadOnlyList<SourceRow> input)
    {
        var items = input.GroupBy(r => r.Int("nItemId")).ToDictionary(g => g.Key, g => g.Last());
        bool Identity(SourceRow? row, int tank, int external) => row is not null && row.Int("nType") == 29 && row.Int("nContType") == 6
            && row.Int("iReuseA") == tank && row.Int("iReuseB") == external;
        foreach (int external in new[] { 10380, 10400, 3007415 })
            if (tables.Rows("TankExternalTemplate_table").Any(r => r.Text("nId") == external.ToString(CultureInfo.InvariantCulture))
                || tables.Rows("TankSkinAttrTemplate_table").Any(r => r.Text("nID") == external.ToString(CultureInfo.InvariantCulture)))
                throw new InvalidDataException("M35 source exterior already has conflicting template data.");
        foreach (var (external, cannon, body) in new[] { (10718, 9814, 9815), (10719, 9816, 9817), (10716, 9810, 9811), (10720, 9818, 9819), (10723, 9836, 9837) })
        {
            var row = tables.Rows("TankExternalTemplate_table").LastOrDefault(r => r.Text("nId") == external.ToString(CultureInfo.InvariantCulture));
            if (row is null || row.Int("nCrenelId") != cannon || row.Int("nBodyId") != body
                || tables.Rows("TankSkinAttrTemplate_table").Any(r => r.Text("nID") == external.ToString(CultureInfo.InvariantCulture)))
                throw new InvalidDataException("M35 source alias geometry/attributes changed.");
        }
        foreach (var (id, tank, external) in new[] { (2903801,10000038,10181),(2904013,10000040,10685),(2906713,10000067,10619),
            (2904713,10000047,10697),(2904821,10000048,10632),(2907514,10000075,10638) })
        {
            var row = items.GetValueOrDefault(id);
            if (!Identity(row, tank, external) || row!.Int("iStackMax") != 1 || row.Int("iSalePrice") != -1 || row.Int("nSaleCoinType") != 2
                || row.Int("iReuseC") != 2 || row.Int("nAutoUse") != 0) throw new InvalidDataException("M35 native cosmetic template changed.");
        }
        var result = input.ToList();
        foreach (var spec in new (int Id, int Template, int Tank, int External, string Name, string Icon, int Quality)[]
        {
            (2903813,2903801,10000038,10380,"Ghost Rider - Lục Hỏa U Linh","eling_sss01_icon",5),
            (2904014,2904013,10000040,10400,"Wolverine - Kim Lang","jinganglang_sss01_icon",5),
            (2906714,2906713,10000067,10718,"Triệu Vân Lam Phong","zhaoyun_pf03_skin_v1",4),
            (2906715,2906713,10000067,10719,"Triệu Vân Tử Ảnh","zhaoyun_pf05_skin_v1",4),
            (2904714,2904713,10000047,10716,"Pikachu Tử Lôi","bika_pf03_skin_v1",4),
            (2904813,2904821,10000048,10720,"Sát Thủ Ám Dạ","cike_pf01_skin_v1",4),
            (2907515,2907514,10000075,10723,"Cơ Giáp Lữ Bố","lvbu_mech_lock",4)
        })
        {
            var copy = new Dictionary<string, string>(items[spec.Template].Values); copy.Remove("_ordinal");
            copy["nItemId"] = spec.Id.ToString(CultureInfo.InvariantCulture); copy["iReuseA"] = spec.Tank.ToString(CultureInfo.InvariantCulture);
            copy["iReuseB"] = spec.External.ToString(CultureInfo.InvariantCulture); copy["szName"] = spec.Name; copy["szIconPath1"] = spec.Icon + ".png";
            copy["szDesc"] = "Trang phục " + spec.Name + ". Giữ nguyên cơ chế và chỉ số chiến đấu của tank gốc.";
            copy["iQuality"] = spec.Quality.ToString(CultureInfo.InvariantCulture);
            if (items.TryGetValue(spec.Id, out var current) && !current.Values.Where(p => p.Key != "_ordinal").OrderBy(p => p.Key).SequenceEqual(copy.OrderBy(p => p.Key)))
                throw new InvalidDataException("M35 new item ID has conflicting source data.");
            result.Add(new SourceRow(new ReadOnlyDictionary<string, string>(copy)));
        }
        foreach (var (id, tank, external) in new[] { (2905122, 10000051, 10636), (2970212, 10000107, 866) })
            if (!Identity(items.GetValueOrDefault(id), tank, external)) throw new InvalidDataException("M35 approved skin identity changed.");
        var fire = items.GetValueOrDefault(2907415);
        if (!Identity(fire, 10000074, 10701) && !Identity(fire, 10000074, 3007415)) throw new InvalidDataException("M35 Fire Dance identity changed.");
        var fireCopy = new Dictionary<string, string>(fire!.Values) { ["iReuseB"] = "3007415" };
        result.Add(new SourceRow(new ReadOnlyDictionary<string, string>(fireCopy)));
        return result.AsReadOnly();
    }
}
