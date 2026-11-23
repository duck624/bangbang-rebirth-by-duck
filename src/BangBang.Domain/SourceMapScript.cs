namespace BangBang.Domain;

/// <summary>Định nghĩa tĩnh có kiểu; mỗi arena tự giữ trạng thái mutable, không sửa bản đồ cache.</summary>
public sealed record SourceMapNpc(int Instance,int Template,MapPoint Position,int Camp,int Hp,int Type,MapRectangle Rectangle,
    bool Base=false,bool ScriptOnly=false,bool PveGate=false,bool PveAmbush=false,int SpiderNest=0,SourceMapExplosion? Explosion=null,
    SourceDecimal? SkillDamageMultiplier=null,IReadOnlyList<int>? Removes=null,IReadOnlyList<int>? Unlocks=null);
public sealed record SourceMapExplosion(SourceDecimal Damage,double Radius);
public sealed record SourceMapScript(IReadOnlyList<SourceMapNpc> Npcs,IReadOnlyList<SourceFlagDefinition> Flags,
    IReadOnlyList<SourcePortalDefinition> Portals,IReadOnlyList<MapPoint> AirDrops);
