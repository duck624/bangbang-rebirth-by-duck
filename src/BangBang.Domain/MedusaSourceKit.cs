namespace BangBang.Domain;

/// <summary>medusa_actions.py: owner/version curses, MP channel and at most five snake bounces.</summary>
public sealed class MedusaSourceKit(SourceActorState self) : SourceBatchKit(self)
{
    public override bool BorrowChainPending=>_ready is not null;
    public override IReadOnlyDictionary<int,int> Slots { get; }=new Dictionary<int,int>{[0]=333100,[1]=333201,[2]=333301,[10]=333401};
    public override IReadOnlySet<int> ChargedSlots { get; }=new HashSet<int>{1};
    private sealed record Regen(int Generation) : SourceKitEvent;
    private sealed record Gaze(MapPoint Destination,SourceDecimal Power) : SourceKitEvent;
    private sealed record class Channel(MapPoint dest) : SourceKitEvent { public MapPoint Destination=dest; }
    private sealed class Volley { public Dictionary<ActorLife,int> Counts=[]; }
    private sealed class Snake(SourceDecimal power,ActorLife origin) { public SourceDecimal Power=power;public ActorLife Origin=origin;public HashSet<ActorLife> Hits=[]; }
    private Channel? _channel;private Gaze? _ready;private int _count=2;private long _next;
    private readonly Dictionary<uint,Volley> _waves=[];private readonly Dictionary<uint,Snake> _snakes=[];
    public override bool CastLocked=>_ready is not null;
    public override bool WalkingLocked=>CastLocked;
    public override bool AcceptsOutsideAim(int slot,long now)=>slot is 1 or 2;
    internal bool BotChanneling => _channel is not null;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(1,_count,_next)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==1){_count=s.Count;_next=s.NextCharge;}}}
public override SkillStatus Status(int slot,long now)=>new(Slots[slot],slot,slot==1?_count:-1,Self.Cooldowns[slot],slot==1?_next:0);
    public override void Spawn(long now){Self.Mp=(int)Self.BaseStat("iMp").TruncateInt64();Queue(now+3000,new Regen(Self.Generation));Buffs(now,333101,333102);Arena.Emit(new MpFact(Self.Id,Self.Mp));}
    private void End(long now){if(_channel is null)return;_channel=null;Self.Cooldowns[2]=now+Self.SkillCooldown(15000,2);Remove(now,333302,333303,333304,333305);if(Self.Buffs.Get(333301,now)is {} b)Self.Buff(333301,now,duration:(int)Math.Min(500,b.End-now));Cooldown(2,now);Self.SyncSpeed(now);}
    public override void Interrupt(long now){End(now);if(_ready is not null){_ready=null;Arena.Emit(new InterruptFact(Self.Id,333401));}Self.SyncSpeed(now);}
    public override void CacheAim(MapPoint dest,long now){if(_channel is not null&&dest!=Self.PositionAt(now))_channel.Destination=dest;}
    public override void Update(long now)
    {
        if(_ready is not null&&Self.Sealed(10,now))Interrupt(now);
        if(_channel is not null&&Self.Buffs.Active(now).Any(b=>{var r=Arena.Data.Row("BuffTemplate_table",("nBuffId",b.Template));int mask=r.Int("fEffectValB");return b.Template!=333304&&r.Int("nEffectType") is 35 or 66&&(mask==0||(mask&4)!=0);}))End(now);
        while(_next!=0&&_next<=now){_count=Math.Min(2,_count+1);_next=_count<2?_next+Self.SkillCooldown(8000):0;Cooldown(1,now);}foreach(uint id in _waves.Keys.Where(id=>!Arena.HasFlight(id)).ToArray())_waves.Remove(id);foreach(uint id in _snakes.Keys.Where(id=>!Arena.HasFlight(id)).ToArray())_snakes.Remove(id);
    }
    private void Curse(SourceActorState target,long now)
    { if(Self.BorrowExecution is not null)return;
        if(target.Kit.RejectBuff(Self,333121))return;int count=Enumerable.Range(333121,4).Where(b=>target.HasBuff(b,now)&&target.Buffs.LastCaster(b)==Self.Id).Select(b=>b-333120).DefaultIfEmpty(0).Max();int penalty=target.Buffs.Get(333112,now)is {} p&&p.Caster==Self.Id?p.Stacks:0;
        foreach(int b in Enumerable.Range(333121,4))if(target.Buffs.LastCaster(b)==Self.Id)target.RemoveBuff(b,now);Self.Buff(333112,now,target,duration:2000,stacks:Math.Min(5,penalty+1));Self.Buff(count+1>=5?333125:333121+count,now,target,duration:count+1>=5?null:2000);target.Kit.Resource(-5,now);Resource(5,now);
    }
    public override void Hit(SourceFlight f,SourceActorState target,long now)
    {
        base.Hit(f,target,now);bool current=Self.Alive&&Self.Life==f.SourceLife;if(current)Curse(target,now);if(f.Path.Template is not(333201 or 333211)||!_snakes.Remove(f.Id,out var cast))return;
        target.Kit.Resource(-10,now);if(current&&_next!=0){_next=Math.Max(now,_next-800);Cooldown(1,now);}cast.Hits.Add(target.Life);if(cast.Hits.Count>=5)return;
        var pos=target.PositionAt(now);var next=Enemies(false).Where(a=>!cast.Hits.Contains(a.Life)&&SourceBattleMap.Distance(pos,a.PositionAt(now))<=336&&Arena.TeamVisible(Self,a,now)).OrderBy(a=>SourceBattleMap.Distance(pos,a.PositionAt(now))).ThenBy(a=>a.Id).FirstOrDefault();if(next is null)return;
        var shot=Arena.Shoot(Self,333211,pos,next.PositionAt(now),cast.Power*D("1.51")*(1+D(".1")*cast.Hits.Count),"energy",target:next,throughWalls:true);if(shot is not null){shot.SourceLife=cast.Origin;shot.AttackKey=f.AttackKey;_snakes[shot.Id]=cast;}
    }
    public override bool FlightStep(SourceFlight f,long now)
    {
        if(f.Path.Template!=333311)return false;var volley=_waves[f.Id];return Sweep(f,now,36,t=>{int count=volley.Counts.GetValueOrDefault(t.Life);volley.Counts[t.Life]=count+1;Self.Damage(t,f.Raw*Pow(D(".75"),count),now,"energy");if(Self.Alive&&Self.Life==f.SourceLife)Curse(t,now);});
    }
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is Regen r){if(!Self.Alive||Self.Generation!=r.Generation)return;Queue(now+3000,r);Resource(10,now);}
        else if(value is Channel c){if(!ReferenceEquals(_channel,c)||!Self.Alive)return;if(Self.Mp<25){End(now);return;}Resource(-25,now);Self.Buff(333301,now,duration:500);var start=Self.PositionAt(now);var power=Self.Stat("iEgAtk",now);var v=new Volley();double theta=Math.Atan2(c.Destination.Y-start.Y,c.Destination.X-start.X);foreach(int angle in new[]{-15,0,15}){double rad=theta+angle*Math.PI/180;var end=new MapPoint(start.X+Math.Round(600*Math.Cos(rad),MidpointRounding.ToEven),start.Y+Math.Round(600*Math.Sin(rad),MidpointRounding.ToEven));var f=Arena.Shoot(Self,333311,start,end,power,"energy",throughWalls:true);if(f is not null)_waves[f.Id]=v;}Queue(now+500,c);}
        else if(value is Gaze g){if(!ReferenceEquals(_ready,g)||!Self.Alive)return;_ready=null;var start=Self.PositionAt(now);Skill(333401,start,g.Destination);foreach(var t in AllEnemies().Where(t=>SourceMeleeRules.InCone(t.PositionAt(now),start,g.Destination,480,60))){Self.Damage(t,g.Power*D("1.87"),now,"energy");Self.Buff(333402,now,t);Curse(t,now);}Self.SyncSpeed(now);}
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||slot is 0 or 10&&(!Arena.Map.Inside(dest)||dest==start))return;var target=Arena.Actor(targetId);
        if(slot==1&&(_count==0||target?.Alive!=true||target.Camp==Self.Camp||target.Untargetable||SourceBattleMap.Distance(start,target.PositionAt(now))>600||!Arena.TeamVisible(Self,target,now)))return;
        var power=Self.Stat("iEgAtk",now);Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1=>3000,2=>0,_=>10000},slot);Cooldown(slot,now);
        if(slot==0){Arena.Shoot(Self,skill,start,dest,power,"energy",basic:true);return;}
        if(slot==1){_count--;if(_next==0)_next=now+Self.SkillCooldown(8000);var f=Arena.Shoot(Self,skill,start,target!.PositionAt(now),power*D("1.51"),"energy",target:target,throughWalls:true);if(f is not null)_snakes[f.Id]=new(power,Self.Life);Cooldown(1,now);return;}
        if(slot==2){_channel=new(dest!=start?dest:new(start.X+600,start.Y));Queue(now+500,_channel);Skill(skill,start,start,target:Self.Id);Buffs(now,333301,333302,333303,333304,333305);Self.SyncSpeed(now);return;}
        Stop(now,start);_ready=new(dest,power);Queue(now+500,_ready);Skill(skill,start,dest,1);Self.SyncSpeed(now);
    }
}
