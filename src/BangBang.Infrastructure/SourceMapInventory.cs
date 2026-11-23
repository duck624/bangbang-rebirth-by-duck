using System.Text.Json;

namespace BangBang.Infrastructure;

public sealed record SourceMapEntry(int RequestId,int LayoutId,string Mode,string Family,int RoomType,int Difficulty,string? Name,int? CityId,string? SourceLimitation);
/// <summary>Danh mục toàn bộ request ID gốc. Có metadata không đồng nghĩa đã hoàn tất controller.</summary>
public sealed class SourceMapInventory
{
    private readonly IReadOnlyDictionary<int,SourceMapEntry> _byId;
    public IReadOnlyList<SourceMapEntry> Entries {get;}
    public SourceMapInventory(string path)
    {
        using var doc=JsonDocument.Parse(File.ReadAllText(path));
        var entries=doc.RootElement.GetProperty("maps").EnumerateArray().Select(row=>new SourceMapEntry(row.GetProperty("requestId").GetInt32(),row.GetProperty("layoutId").GetInt32(),row.GetProperty("mode").GetString()!,row.GetProperty("family").GetString()!,row.GetProperty("roomType").GetInt32(),row.GetProperty("difficulty").GetInt32(),row.TryGetProperty("name",out var n)?n.GetString():null,row.TryGetProperty("cityId",out var c)?c.GetInt32():null,row.TryGetProperty("sourceLimitation",out var l)?l.GetString():null)).ToArray();
        if(entries.Length!=117||entries.Select(e=>e.RequestId).Distinct().Count()!=117)throw new InvalidDataException("Danh mục map nguồn bị thiếu hoặc trùng ID.");
        Entries=Array.AsReadOnly(entries);_byId=new System.Collections.ObjectModel.ReadOnlyDictionary<int,SourceMapEntry>(entries.ToDictionary(e=>e.RequestId));
    }
    public SourceMapEntry Resolve(int requestId)=>_byId.GetValueOrDefault(requestId)??throw new ArgumentException("Mã map không có trong danh mục nguồn.");
}
