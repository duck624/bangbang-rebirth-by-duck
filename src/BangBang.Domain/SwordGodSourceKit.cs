namespace BangBang.Domain;

/// <summary>swordgod_actions.py: only real walking earns MP, per-cast power snapshot and versioned delayed marks.</summary>
public sealed class SwordGodSourceKit(SourceActorState self):SourceBatchKit(self)
{
    public override bool BorrowChainPending=>_ready is not null;
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>{[0]=355100,[1]=355201,[2]=355301,[10]=355401};
    public override IReadOnlySet<int> ChargedSlots {get;}=new HashSet<int>{1};
    private sealed record Aura(int Generation):SourceKitEvent;
    private sealed record Fire(MapPoint Destination,SourceDecimal Power,double Speed):SourceKitEvent;
    private sealed record Refund(int Generation,int Version,int Index):SourceKitEvent;
    private sealed record Space(ActorLife Target,int Version,SourceDecimal Power):SourceKitEvent;
    private Fire? _ready;private bool _nearby;private int _count=3;private long _next,_walkPrevious,_walkEnd,_walkNext;private double _distance;private readonly Dictionary<uint,Fire> _flights=[];
    public override bool AcceptsOutsideAim(int slot,long now)=>true;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(1,_count,_next)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==1){_count=s.Count;_next=s.NextCharge;}}}
public override SkillStatus Status(int slot,long now)=>new(Slots[slot],slot,slot==1?_count:-1,Self.Cooldowns[slot],slot==1?_next:0);
    public override void Resource(int delta,long now){ if(Self.TryBorrowResource(delta,now))return;if(Self.Stasis)return;int old=Self.Mp;Self.Mp=Math.Clamp(Self.Mp+delta,0,100);if(delta>0)_walkEnd=now+2000;if(old!=Self.Mp)Arena.Emit(new MpFact(Self.Id,Self.Mp));}
    public override int WalkingSpeed(int speed,long now)=>speed+(_nearby&&!Arena.Controls.Types(Self.ControlState(),now).Contains(36)?(int)Math.Round(Self.BaseStat("iSpeed").TruncateInt64()*.25,MidpointRounding.ToEven):0);
    public override void Spawn(long now){Self.Mp=0;_ready=null;_nearby=false;_walkPrevious=now;_walkEnd=now+2000;_walkNext=0;_distance=0;Queue(now,new Aura(Self.Generation));Arena.Emit(new MpFact(Self.Id,0));}
    public override void Interrupt(long now)=>_ready=null;
    internal override void BorrowUpdate(long now)=>Self.SyncSpeed(now);
    public override void Update(long now)
    {
        while(_next!=0&&_next<=now){_count=Math.Min(3,_count+1);_next=_count<3?_next+Self.SkillCooldown(6000):0;Cooldown(1,now);}double distance=0;if(Self.Alive&&Self.Motion is {Kind:0} m){long begin=Math.Max(m.Begin,_walkPrevious),end=Math.Min(now,m.End);if(end>begin)distance=SourceBattleMap.Distance(m.Start,m.Destination)*(end-begin)/(m.End-m.Begin);}
        if(distance>0){_distance+=distance;_walkEnd=now+2000;if(_distance>=120&&now>=_walkNext){_distance-=120;_walkNext=now+1000;Resource(5,now);}}else if(Self.Alive&&now>=_walkEnd){_distance=0;Resource(-100,now);}_walkPrevious=now;foreach(uint id in _flights.Keys.Where(id=>!Arena.HasFlight(id)).ToArray())_flights.Remove(id);
    }
    public override void Hit(SourceFlight f,SourceActorState target,long now)
    {
        if(f.Path.Template!=355201){base.Hit(f,target,now);return;}var c=_flights[f.Id];double distance=Math.Min(840,SourceBattleMap.Distance(f.Path.Start,target.PositionAt(now)));bool lost=Self.Damage(target,c.Power*(1+D(distance.ToString("R",System.Globalization.CultureInfo.InvariantCulture))/840),now,ignoreArmor:true);if(target.Info.Summon is null)Self.Buff(355202,now,target);
        if(lost&&Self.Alive&&Self.Life==f.SourceLife){int previous=Self.Buffs.Version(355204);Self.Buff(355204,now);int version=Self.Buffs.Version(355204);if(previous!=version&&Self.HasBuff(355204,now)&&Self.Buffs.LastCaster(355204)==Self.Id)Queue(now+300,new Refund(Self.Generation,version,0));}
    }
    public override void Event(SourceKitEvent value,long now)
    {
        switch(value){case Aura a:if(!Self.Alive||Self.Generation!=a.Generation)return;_nearby=Enemies(false).Any(t=>SourceBattleMap.Distance(Self.PositionAt(now),t.PositionAt(now))<=360);Queue(now+1000,a);Self.SyncSpeed(now);break;
        case Refund r:if(!Self.Alive||Self.Generation!=r.Generation||Self.Buffs.Version(355204)!=r.Version)return;if(r.Index<4)Queue(now+300,r with{Index=r.Index+1});Resource(5,now);break;
        case Fire c:if(!ReferenceEquals(_ready,c)||!Self.Alive)return;_ready=null;var f=Arena.Shoot(Self,355201,Self.PositionAt(now),c.Destination,0,"physical",throughWalls:true,speedMultiplier:c.Speed);if(f is not null)_flights[f.Id]=c;break;
        case Space c:var t=Arena.Actor(c.Target.ObjectId);if(t?.Alive!=true||t.Life!=c.Target||t.Buffs.Version(355301)!=c.Version)return;bool marked=t.HasBuff(355202,now)&&t.Buffs.LastCaster(355202)==Self.Id;var missing=t.MaxHp-t.Hp;t.RemoveBuff(355301,now);if(marked)t.RemoveBuff(355202,now);Self.Damage(t,c.Power*(marked?3:1),now);Self.Damage(t,missing*D(".15"),now,"true");Self.Buff(355305,now,t);break;}
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||!Self.Alive||slot!=10&&(Self.Blocked("attack",now)||Self.Sealed(slot,now))||Self.Cooldowns[slot]>now||slot is 0 or 1&&start==dest||slot==1&&(_count==0||_ready is not null))return;int energy=Self.BorrowExecution is null?Self.Mp:Math.Min(100,Self.Mp);var power=Self.Stat("iAttack",now)*(1+D(".25")*energy/100);
        if(slot==0){Self.Cooldowns[0]=now+Self.FireInterval(now);Arena.Shoot(Self,skill,start,dest,power,"physical",basic:true);Cooldown(0,now);return;}
        if(slot==1){_count--;if(_next==0)_next=now+Self.SkillCooldown(6000);Self.Cooldowns[1]=now+Self.SkillCooldown(2000,1);_ready=new(dest,Self.Stat("iAttack",now)*(1+D(".5")*energy/100),1+.5*energy/100);Queue(now+50,_ready);Resource(-energy,now);Self.Buff(355211,now);Cooldown(1,now);return;}
        Self.Cooldowns[slot]=now+Self.SkillCooldown(slot==2?25000:10000,slot);Cooldown(slot,now);
        if(slot==2){foreach(var t in Enemies().Where(t=>t.Info.Summon is null&&SourceBattleMap.Distance(start,t.PositionAt(now))<=1200&&!t.HasBuff(355301,now))){Self.Buff(355301,now,t);if(t.HasBuff(355301,now)&&t.Buffs.LastCaster(355301)==Self.Id)Queue(now+1500,new Space(t.Life,t.Buffs.Version(355301),power));}return;}
        HostileCleanse(now);Resource(50,now);Self.Buff(355403,now);Skill(skill,start,start);foreach(var t in Enemies().Where(t=>SourceBattleMap.Distance(start,t.PositionAt(now))<=196)){var origin=t.PositionAt(now);Self.Damage(t,power,now);Self.Buff(355406,now,t);if(t.Alive&&!ImmuneCc(t,now)){origin=SourceMeleeRules.PrepareDisplacement(t,now).Position;Move(t,origin,SourceMeleeRules.Aimed(start,origin!=start?origin:new(start.X+1,start.Y),SourceBattleMap.Distance(start,origin)+240,true),720,now,1);}}
    }
}
