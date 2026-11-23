namespace BangBang.Domain;

public sealed class SourceMapObjects
{
    private readonly SourceBattleArena _arena;
    private readonly SourcePkController _mode;
    private readonly SourceMapScript _script;
    private readonly List<SourceActorState> _nodes=[];
    public IReadOnlyList<SourceActorState> Nodes=>_nodes.AsReadOnly();
    private readonly Dictionary<int,long> _repairReady=[];
    private readonly Dictionary<uint,(int Template,MapPoint Position)> _drops=[];
    private long _airDropAt;
    private static readonly int[] Pickups=[105,106,412,413,414,417,418];
    public SourceMapObjects(SourceBattleArena arena,SourcePkController mode,SourceMapScript script)
    {
        _arena=arena;_mode=mode;_script=script;_airDropAt=arena.Now+60000;
        // Các callback mở ổ nhện/cổng PvE phải được cung cấp bởi controller riêng, không giả làm vật cản thường.
        if(script.Npcs.Any(n=>n.SpiderNest!=0||n.PveGate||n.PveAmbush||n.Type==4||n.Explosion is not null))throw new UnresolvedFormulaException("Map cần callback nhiệm vụ/ổ nhện trước khi mở trận.");
        foreach(var npc in script.Npcs.Where(n=>!n.ScriptOnly))
        {
            if(npc.Hp>0)_nodes.Add(arena.AddMapNpc(npc,a=>new SourceMapObjectKit(a,this,npc)));
            else arena.AddStaticObject(new((uint)((3<<26)|npc.Instance),0,npc.Template,npc.Position,npc.Camp,Hp:npc.Hp));
        }
    }
    internal bool Locked(SourceMapNpc definition)=>_nodes.Any(a=>a.Alive&&a.Info.MapNpc!.Unlocks?.Contains(definition.Instance)==true);
    internal void Destroyed(SourceActorState actor,long now)
    {
        if(actor.Info.MapNpc?.Base==true){FinishBase(now);return;}
        foreach(int instance in actor.Info.MapNpc?.Removes??[])
        {
            var target=_nodes.SingleOrDefault(a=>a.Info.MapNpc!.Instance==instance);
            if(target?.Alive==true)target.DespawnMapObject(now);
        }
        _arena.Map.RemoveObjects(_nodes.Where(a=>!a.Alive).Select(a=>a.Info.MapNpc!.Rectangle));
        double draw=_arena.Random();if(draw<.3)Drop(Pickups[Math.Min(Pickups.Length-1,(int)(draw/.3*Pickups.Length))],actor.Position,now);
        // Nổ vật thể có luật che khuất và credit riêng; chưa được phép thay bằng damage vòng tròn tổng quát.
        if(actor.Info.MapNpc?.Explosion is not null)throw new UnresolvedFormulaException("Cần adapter nổ địa hình với credit riêng.");
    }
    internal void FinishBase(long now)
    {
        var bases=_nodes.Where(n=>n.Info.MapNpc?.Base==true).ToDictionary(n=>n.Camp);
        if(!bases.ContainsKey(1)||!bases.ContainsKey(2))throw new InvalidOperationException("Thiếu căn cứ của một phe.");
        _mode.Finish(now,bases[1].Hp/bases[1].MaxHp,bases[2].Hp/bases[2].MaxHp);
    }
    private void Drop(int template,MapPoint pos,long now)
    {
        uint id=_arena.NewId(4);_drops[id]=(template,pos);_arena.AddStaticObject(new(id,0,template,pos,0,Hp:1));_arena.Emit(new ObjectAddedFact(id,0,template,pos,0,Hp:1));
    }
    internal bool RepairReady(SourceActorState tank,long now)=>now>=_repairReady.GetValueOrDefault(tank.Id);
    internal void RepairStarted(SourceActorState tank,long now)=>_repairReady[tank.Id]=now+15000;
    public void Tick(long now)
    {
        foreach(var node in _nodes.ToArray())if(node.Alive)((SourceMapObjectKit)node.Kit).MapTick(now);
        if(_arena.Map.Id is 4 or 12 or 14 or 17 or 21 or 30 or 40 or 34 or 35 or 36 or 50 or 70 or 169 && _script.AirDrops.Count>0&&now>=_airDropAt)
        {
            int template=Pickups[Math.Min(6,(int)(_arena.Random()*7))];var pos=_script.AirDrops[Math.Min(_script.AirDrops.Count-1,(int)(_arena.Random()*_script.AirDrops.Count))];Drop(template,pos,now);_airDropAt+=60000;
        }
        foreach(var (id,item) in _drops.ToArray())foreach(var actor in _arena.Actors.Where(a=>a.Info.Summon is null&&a.Alive&&!a.Stasis).OrderBy(a=>a.Id))
        {
            if(SourceBattleMap.Distance(actor.PositionAt(now),item.Position)>48)continue;
            bool used=true;
            switch(item.Template)
            {
                case 412:if(actor.Hp>=actor.MaxHp){used=false;break;}actor.RestoreHp(actor.MaxHp*SourceDecimal.Parse(".1"),now);break;
                case 413:actor.Buff(30101,now,duration:-1);if(actor.HasBuff(30101,now))actor.MapShieldHits=3;break;
                case 414:foreach(int buff in new[]{30102,30108,30109})actor.Buff(buff,now,duration:-1);break;
                case 417:actor.Buff(30105,now,duration:10000);break;
                case 418:actor.Buff(30106,now,duration:30000);break;
                case 105:case 106:actor.RemoveBuff(203,now);actor.RemoveBuff(204,now);actor.MapAmmo=(item.Template,15,null);actor.Buff(item.Template==105?203:204,now,duration:-1);break;
                default:used=false;break;
            }
            if(used){_drops.Remove(id);_arena.RemoveObject(id,true);break;}
        }
    }
}
public sealed class SourceMapObjectKit : SourceBattleKit
{
    private readonly SourceMapObjects _map;
    private readonly SourceMapNpc _definition;
    private Repair? _repair;
    private sealed record Repair(ActorLife Target,SourceDecimal Amount,long End):SourceKitEvent;
    private sealed record RepairTick(Repair Repair,int Count):SourceKitEvent;
    public SourceMapObjectKit(SourceActorState actor,SourceMapObjects map,SourceMapNpc definition):base(actor){_map=map;_definition=definition;}
    public static bool Ordinary(SourceMapNpc n)=>n.Type==1&&(n.Template is >=2000 and <=2041 or >=3004 and <=3009 or 5030 or 5031 or 9003)&&n.Explosion is null&&n.SpiderNest==0&&!n.Base;
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>();
    public override bool CcImmune(bool slow)=>true;
    public override bool HealingSuppressed=>true;
    public override bool ShieldsSuppressed=>true;
    public override bool RejectBuff(SourceActorState caster,int template)=>!(_definition.Type==6&&caster==Self&&template==40001);
    public override bool DamageImmune(string school,long now,bool periodic)=>_definition.PveGate||_map.Locked(_definition);
    public override SourceDecimal HealthBeforeCommit(SourceDecimal hp,long now)=>!Self.Alive?Self.Hp:hp<Self.Hp&&(_definition.PveGate||_map.Locked(_definition))?Self.Hp:hp<Self.Hp&&Ordinary(_definition)?SourceDecimal.Max(0,Self.Hp-Self.MaxHp/4):hp;
    public override void DeathCommitted(long now){CancelRepair(now);_map.Destroyed(Self,now);}
    private void CancelRepair(long now)
    {
        var old=_repair;_repair=null;Self.RemoveBuff(40001,now);if(old is not null&&Arena.Actor(old.Target.ObjectId) is{}target&&target.Life==old.Target)target.RemoveBuff(10,now);
    }
    public void MapTick(long now)
    {
        if(_definition.Type==4)throw new UnresolvedFormulaException("Trụ map cần executor đạn riêng trước khi mở map này.");
        if(_definition.Type!=6||!Self.Alive)return;
        if(_repair is{}previous){var old=Arena.Actor(previous.Target.ObjectId);if(old?.Alive!=true||old.Life!=previous.Target)CancelRepair(now);else return;}
        foreach(var tank in Arena.Actors.Where(a=>a.Info.Summon is null&&a.Alive&&!a.Stasis).OrderBy(a=>a.Id))
        {
            if(Self.Camp!=0&&Self.Camp!=tank.Camp||tank.Hp>=tank.MaxHp||!_map.RepairReady(tank,now))continue;
            var pos=tank.PositionAt(now);var rect=_definition.Rectangle;
            if(SourceGeometry.RectangleContact(pos,pos,[rect],59.999) is null)continue;
            double? contact=SourceGeometry.RectangleContact(pos,Self.Position,[rect],36);var end=SourceGeometry.PointAt(pos,Self.Position,Math.Max(0,(contact??0)-.0001));
            if(Arena.Map.WallContact(pos,end,35.999) is not null||SourceGeometry.RectangleContact(pos,end,Arena.WaterRectangles(now),35.999) is not null)continue;
            var repair=_repair=new(tank.Life,tank.MaxHp*SourceDecimal.Parse(".04"),now+5000);_map.RepairStarted(tank,now);
            Self.Buff(40001,now,duration:5000);Self.Buff(10,now,tank,duration:5000);Self.Buff(11,now,tank,duration:15000);
            for(int i=1;i<=5;i++)Arena.Schedule(now+i*1000,new KitTickEvent(Self.Id,new RepairTick(repair,i)));break;
        }
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int target,long now){}
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is not RepairTick tick||tick.Repair!=_repair)return;
        var target=Arena.Actor(tick.Repair.Target.ObjectId);
        if(!Self.Alive||target?.Alive!=true||target.Life!=tick.Repair.Target){CancelRepair(now);return;}
        target.RestoreHp(tick.Repair.Amount,now);if(tick.Count==5)CancelRepair(now);
    }
    public override bool Piercing(SourceFlight flight)=>false;
    public override void Hit(SourceFlight flight,SourceActorState target,long now)=>Self.Damage(target,flight.Raw,now,flight.School,basic:flight.Basic,attackKey:flight.AttackKey,attackerAttack:flight.AttackerAttack);
}
