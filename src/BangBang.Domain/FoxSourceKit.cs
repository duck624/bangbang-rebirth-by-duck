namespace BangBang.Domain;

/// <summary>fox_actions.py: independent hit decay per shared wave and a finite five-shot foxfire.</summary>
public sealed class FoxSourceKit(SourceActorState self) : SourceBatchKit(self)
{
    public override bool BorrowChainPending=>_ready is not null;
    public override IReadOnlyDictionary<int,int> Slots { get; }=new Dictionary<int,int>{[0]=360100,[1]=360401,[2]=360701,[10]=360201};
    public override IReadOnlySet<int> ChargedSlots { get; }=new HashSet<int>{1,2};
    private sealed class Volley { public Dictionary<ActorLife,int> Counts=[]; }
    private sealed record class Fire(int generation,long end) : SourceKitEvent { public int Generation=generation;public long End=end;public int Left=5;public Dictionary<ActorLife,int> Counts=[]; }
    private sealed record Blink(MapPoint Destination,SourceDecimal Power,int Generation) : SourceKitEvent;
    private sealed record Expire(uint Id) : SourceKitEvent;
    private int _eCount=3,_spaceCount=3,_fireCount;private long _eNext,_spaceNext;private Blink? _ready;private Fire? _fire;
    private readonly Dictionary<uint,Volley> _volleys=[];private readonly Dictionary<uint,Fire> _fires=[];
    public override bool CastLocked=>_ready is not null;
    public override bool WalkingLocked=>CastLocked;
    public override bool AcceptsOutsideAim(int slot,long now)=>slot==10;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(1,_eCount,_eNext),new(2,_spaceCount,_spaceNext)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==1){_eCount=s.Count;_eNext=s.NextCharge;}if(s.Slot==2){_spaceCount=s.Count;_spaceNext=s.NextCharge;}}}
public override SkillStatus Status(int slot,long now)=>new(Slots[slot],slot,slot==1?_eCount:slot==2?_spaceCount:-1,Self.Cooldowns[slot],slot==1?_eNext:slot==2?_spaceNext:0);
    public override void Spawn(long now){_fire=null;_fireCount=0;Self.Buff(360101,now);}
    public override void Interrupt(long now){if(_ready is not null){_ready=null;Arena.Emit(new InterruptFact(Self.Id,360701));}if(!Self.Alive){_fire=null;_fireCount=0;}Self.SyncSpeed(now);}
    public override void Update(long now){if(_ready is not null&&Self.Sealed(2,now))Interrupt(now);while(_eNext!=0&&_eNext<=now){_eCount=Math.Min(3,_eCount+1);_eNext=_eCount<3?_eNext+Self.SkillCooldown(6000):0;Cooldown(1,now);}while(_spaceNext!=0&&_spaceNext<=now){_spaceCount=Math.Min(3,_spaceCount+1);_spaceNext=_spaceCount<3?_spaceNext+Self.SkillCooldown(6000):0;Cooldown(2,now);}foreach(uint id in _volleys.Keys.Where(id=>!Arena.HasFlight(id)).ToArray())_volleys.Remove(id);foreach(uint id in _fires.Keys.Where(id=>!Arena.HasFlight(id)).ToArray())_fires.Remove(id);}
    private void Visual(long now,int template=0){foreach(int b in Enumerable.Range(360102,11))Self.RemoveBuff(b,now);if(template!=0)Self.Buff(template,now);}
    private void Stack(long now,int generation){ if(Self.BorrowExecution is not null)return;if(!Self.Alive||Self.Generation!=generation||_fire is not null)return;if(_fireCount!=0&&!Self.HasBuff(360101+_fireCount,now))_fireCount=0;_fireCount++;Visual(now,360101+_fireCount);if(_fireCount==5){_fire=new(Self.Generation,now+10000);_fireCount=0;Queue(now+400,_fire);}}
    public override void Hit(SourceFlight f,SourceActorState target,long now)
    {
        base.Hit(f,target,now);if(f.Path.Template==360201){Self.Buff(360202,now,target);Self.Buff(360203,now,target);Stack(now,f.SourceLife.Generation);}
        else if(f.Path.Template==360601&&_fires.Remove(f.Id,out var c)){int count=c.Counts.GetValueOrDefault(target.Life);c.Counts[target.Life]=count+1;Self.Damage(target,f.Power*Pow(D(".8"),count),now,"energy");if(Self.Alive&&Self.Life==f.SourceLife&&target.Info.Summon is null)Self.RestoreHp(f.Power*D(".5"),now);}
    }
    public override bool FlightStep(SourceFlight f,long now)
    {
        if(f.Path.Template!=360401)return false;var c=_volleys[f.Id];return Sweep(f,now,84,t=>{int count=c.Counts.GetValueOrDefault(t.Life);var raw=f.Raw*Pow(D(".75"),f.Hits.Count-1+count);c.Counts[t.Life]=count+1;Self.Damage(t,raw,now,"energy");if(Self.Alive&&Self.Life==f.SourceLife){if(_eNext!=0){_eNext=Math.Max(now,_eNext-300);Cooldown(1,now);}Stack(now,f.SourceLife.Generation);}});
    }
    private void BlinkHit(MapPoint pos,Blink c,long now){foreach(var t in AllEnemies().Where(t=>SourceBattleMap.Distance(pos,t.PositionAt(now))<=168)){bool repeat=t.HasBuff(360302,now)&&t.Buffs.LastCaster(360302)==Self.Id;Self.Damage(t,c.Power,now,"energy");Self.Buff(360302,now,t);if(repeat)Self.Buff(360311,now,t);Stack(now,c.Generation);}}
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is Expire e){Arena.RemoveObject(e.Id);return;}
        if(value is Fire c){if(!ReferenceEquals(_fire,c)||!Self.Alive||Self.Generation!=c.Generation)return;if(now>=c.End){_fire=null;Visual(now);return;}var start=Self.PositionAt(now);var target=Enemies(false).Where(a=>a.Info.Summon is null&&SourceBattleMap.Distance(start,a.PositionAt(now))<=480&&Arena.TeamVisible(Self,a,now)).OrderBy(a=>SourceBattleMap.Distance(start,a.PositionAt(now))).ThenBy(a=>a.Id).FirstOrDefault();if(target is not null){var f=Arena.Shoot(Self,360601,start,target.PositionAt(now),0,"energy",target:target,proc:true,throughWalls:true,power:Self.Stat("iEgAtk",now));if(f is not null)_fires[f.Id]=c;c.Left--;Visual(now,c.Left>0?360113-c.Left:0);}if(c.Left>0)Queue(Math.Min(now+400,c.End),c);else _fire=null;}
        else if(value is Blink b){if(!ReferenceEquals(_ready,b)||!Self.Alive)return;_ready=null;var start=Self.PositionAt(now);Self.StopAt(Self.BlinkDestination(start,b.Destination),now);Skill(360701,start,Self.Position);BlinkHit(Self.Position,b,now);Self.SyncSpeed(now);}
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||slot is 0 or 1 or 2&&(start==dest||!Arena.Map.Inside(dest))||slot==1&&_eCount==0||slot==2&&_spaceCount==0)return;var target=Arena.Actor(targetId);if(slot==10&&(target?.Alive!=true||target.Camp==Self.Camp||target.Untargetable||SourceBattleMap.Distance(start,target.PositionAt(now))>480||!Arena.TeamVisible(Self,target,now)))return;
        var power=Self.Stat("iEgAtk",now);Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1 or 2=>1500,_=>8000},slot);
        if(slot==0||slot==10){Arena.Shoot(Self,skill,start,slot==10?target!.PositionAt(now):dest,power*(slot==10?D("1.56"):1),"energy",basic:slot==0,target:slot==10?target:null,throughWalls:slot==10);Cooldown(slot,now);return;}
        if(slot==1){_eCount--;if(_eNext==0)_eNext=now+Self.SkillCooldown(6000);var c=new Volley();double theta=Math.Atan2(dest.Y-start.Y,dest.X-start.X);foreach(int a in new[]{-15,0,15}){double angle=theta+a*Math.PI/180;var end=new MapPoint(start.X+Math.Round(600*Math.Cos(angle),MidpointRounding.ToEven),start.Y+Math.Round(600*Math.Sin(angle),MidpointRounding.ToEven));var f=Arena.Shoot(Self,360401,start,end,power*D("1.65"),"energy",throughWalls:true);if(f is not null)_volleys[f.Id]=c;}Cooldown(1,now);return;}
        _spaceCount--;if(_spaceNext==0)_spaceNext=now+Self.SkillCooldown(6000);dest=SourceGeometry.PointAt(start,dest,Math.Min(1,336/SourceBattleMap.Distance(start,dest)));Self.Position=start;Self.Motion=null;_ready=new(dest,power,Self.Generation);Queue(now+800,new Expire(Arena.AddObject(Self,360303,start)));Queue(now+50,_ready);Cooldown(2,now);Skill(skill,start,dest,1);BlinkHit(start,_ready,now);Self.SyncSpeed(now);
    }
}
