namespace BangBang.Domain;

/// <summary>zhaoyun_actions.py: independent E/R stocks, HP-loss rage, nondamaging Space root/pull.</summary>
public sealed class ZhaoYunSourceKit(SourceActorState self):SourceBatchKit(self)
{
    public override bool BorrowChainPending=>_ready is not null||_dash is not null;
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>{[0]=342100,[1]=342201,[2]=342301,[10]=342401};
    public override IReadOnlySet<int> ChargedSlots {get;}=new HashSet<int>{1,10};
    private sealed record class CastState(int slot,MapPoint start,MapPoint dest,SourceDecimal power):SourceKitEvent{public int Slot=slot;public MapPoint Start=start,Destination=dest;public SourceDecimal Power=power;public long Previous,End;public HashSet<ActorLife> Hits=[];public List<ActorLife> Targets=[];public bool AimPending;}
    private sealed record Stab(CastState Cast,int Index):SourceKitEvent;
    private sealed record Pull(CastState Cast):SourceKitEvent;
    private sealed record VisualEnd(CastState Cast):SourceKitEvent;
    private CastState? _ready,_channel,_dash,_visual;private int _eCount=2,_rCount=2;private long _eNext,_rNext;private SourceDecimal _rage;
    public override bool CastLocked=>_ready is not null||_channel is not null||_dash is not null;
    public override bool WalkingLocked=>_ready is not null||_channel is not null;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(1,_eCount,_eNext),new(10,_rCount,_rNext)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==1){_eCount=s.Count;_eNext=s.NextCharge;}if(s.Slot==10){_rCount=s.Count;_rNext=s.NextCharge;}}}
public override SkillStatus Status(int slot,long now)=>new(Slots[slot],slot,slot==1?_eCount:slot==10?_rCount:-1,Self.Cooldowns[slot],slot==1?_eNext:slot==10?_rNext:0);
    public override void Spawn(long now){_rage=0;Self.Buff(342101,now);}
    public override SourceDecimal StatBonus(string key,SourceDecimal bonus,long now)=>bonus+(key is "iArmor" or "iEgArmor"&&Self.Buffs.Get(342102,now)is {} b?D(".05")*b.Stacks:0);
    public override SourceDecimal ExtraLifesteal(bool basic,ActorLife origin,long now)=>Self.Alive&&Self.Life==origin?(basic?D(".25"):D(".5"))+D(".15")*(Self.Buffs.Get(342103,now)?.Stacks??0):0;
    public override void DamageReceived(SourceActorState source,SourceHit hit,string school,bool reflected,SourceDecimal attackerAttack,long now){if(!Self.Alive||hit.HpLoss<=0)return;int count=Math.Min(10,(Self.Buffs.Get(342102,now)?.Stacks??0)+1);Self.Buff(342102,now,stacks:count);Self.Buff(342103,now,stacks:count);_rage+=hit.HpLoss;int steps=(int)(_rage/(Self.MaxHp*D(".05"))).TruncateInt64();_rage-=steps*Self.MaxHp*D(".05");if(steps>0){if(_eNext!=0){_eNext=Math.Max(now,_eNext-500*steps);Cooldown(1,now);}if(_rNext!=0){_rNext=Math.Max(now,_rNext-500*steps);Cooldown(10,now);}}}
    public override void Interrupt(long now){if(CastLocked){var pos=Self.PositionAt(now);if(_dash is not null)pos=Self.MoveDestination(Self.Motion?.Start??_dash.Start,pos);Self.StopAt(pos,now);}if(_ready is not null)Arena.Emit(new InterruptFact(Self.Id,342301));if(_channel is not null||_visual is not null)Arena.Emit(new InterruptFact(Self.Id,342401));bool controlled=_channel is not null||_dash is not null;_ready=_channel=_dash=_visual=null;Self.ForcedUntil=now;if(controlled)Remove(now,342211,342402,342403,50353);Self.SyncSpeed(now);}
    public override void Update(long now){while(_eNext!=0&&_eNext<=now){_eCount=Math.Min(2,_eCount+1);_eNext=_eCount<2?_eNext+Self.SkillCooldown(8000):0;Cooldown(1,now);}while(_rNext!=0&&_rNext<=now){_rCount=Math.Min(2,_rCount+1);_rNext=_rCount<2?_rNext+Self.SkillCooldown(8000):0;Cooldown(10,now);}if(_ready is not null&&Self.Sealed(2,now))Interrupt(now);}
    public override void CacheAim(MapPoint dest,long now){if(_channel is not null)_channel.Destination=dest;}
    public override void AutoAim(MapPoint dest,long now){if(_channel?.AimPending==true){_channel.Destination=dest;_channel.AimPending=false;}}
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is VisualEnd v){if(ReferenceEquals(_visual,v.Cast)){_visual=null;Arena.Emit(new InterruptFact(Self.Id,342401));}return;}
        if(value is Stab s){var c=s.Cast;if(!ReferenceEquals(_channel,c)||!Self.Alive)return;var start=Self.PositionAt(now);if(_visual is not null)Arena.Emit(new InterruptFact(Self.Id,342401));_visual=c;Skill(342401,start,c.Destination);foreach(var t in Enemies().Where(t=>SourceMeleeRules.InCone(t.PositionAt(now),start,c.Destination,240,90)))Self.Damage(t,c.Power*D(".5")*(t.HasBuff(342208,now)&&t.Buffs.LastCaster(342208)==Self.Id?D("1.25"):1),now);if(s.Index==5){_channel=null;Queue(now+200,new VisualEnd(c));Self.StopAt(start,now);Remove(now,342402,342403,50353);Self.SyncSpeed(now);}else if(Self.Info.Human&&!c.AimPending){c.AimPending=true;Arena.Emit(new AutoBulletFact(),only:Self.Id);}return;}
        if(value is Pull pull){var c=pull.Cast;var center=SourceGeometry.PointAt(c.Start,c.Destination,.5);foreach(var life in c.Targets){var t=Arena.Actor(life.ObjectId);if(t?.Alive!=true||t.Life!=life||t.Stasis||ImmuneCc(t,now))continue;int version=t.Buffs.Version(342304);Self.Buff(342304,now,t);if(t.Buffs.Version(342304)==version||!t.Alive||t.Stasis||ImmuneCc(t,now))continue;t.Kit.Interrupt(now);var pos=t.StopPosition(now);t.StopAt(t.MoveDestination(pos,center),now);}return;}
        if(value is not CastState cast||!Self.Alive)return;
        if(cast.Slot==2){if(!ReferenceEquals(_ready,cast))return;_ready=null;foreach(var t in Enemies().Where(t=>SourceMeleeRules.InStrip(t.PositionAt(now),cast.Start,cast.Destination,480,192))){int ver=t.Buffs.Version(342304);Self.Buff(342304,now,t);if(t.Buffs.Version(342304)!=ver)cast.Targets.Add(t.Life);}Queue(now+1000,new Pull(cast));Self.SyncSpeed(now);return;}
        if(!ReferenceEquals(_dash,cast))return;var begin=Self.PositionAt(cast.Previous);var end=Self.PositionAt(now);foreach(var t in Enemies(false)){if(cast.Hits.Contains(t.Life)||SourceProjectileRules.ActorContact(begin,end,t.ProjectileView(cast.Previous,now),36)is null)continue;cast.Hits.Add(t.Life);Self.Damage(t,cast.Power*D("2.06"),now);foreach(int b in new[]{342205,342206,342208})Self.Buff(b,now,t);Self.Buff(342207,now,duration:3000);if(t.Alive&&!ImmuneCc(t,now)&&Self.Motion is {} m){t.Kit.Interrupt(now);Move(t,t.PositionAt(now),m.Destination,600,now,1);}}
        if(Self.Motion is not {} motion||now>=Math.Min(cast.End,motion.End)){Self.StopAt(end,now);_dash=null;Self.ForcedUntil=now;Remove(now,342211,50353);}else{cast.Previous=now;Queue(Math.Min(now+20,motion.End),cast);}
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||start==dest||!Arena.Map.Inside(dest)||slot==1&&_eCount==0||slot==10&&_rCount==0)return;var power=Self.Stat("iAttack",now);Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1 or 10=>1500,_=>25000},slot);if(slot==1){_eCount--;if(_eNext==0)_eNext=now+Self.SkillCooldown(8000);}if(slot==10){_rCount--;if(_rNext==0)_rNext=now+Self.SkillCooldown(8000);}Cooldown(slot,now);if(slot==0){Arena.Shoot(Self,skill,start,dest,power,"physical",basic:true);return;}
        var body=Stop(now,start);var c=new CastState(slot,start,dest,power);
        if(slot==1){Move(Self,body,SourceMeleeRules.Aimed(start,dest,360,true),600,now,3);c.End=Self.ForcedUntil;c.Previous=now;_dash=c;Queue(now+Math.Min(20,c.End-now),c);Self.Buff(50353,now);Self.Buff(342211,now,duration:(int)(c.End-now));return;}
        if(slot==10){_channel=c;c.End=now+1000;c.AimPending=Self.Info.Human;for(int i=1;i<=5;i++)Queue(now+i*200,new Stab(c,i));Self.Buff(50353,now);Self.Buff(342402,now,duration:1000);Self.Buff(342403,now,duration:1000);if(c.AimPending)Arena.Emit(new AutoBulletFact(),only:Self.Id);Self.StopAt(body,now);Self.SyncSpeed(now);return;}
        c.Destination=SourceMeleeRules.Aimed(start,dest,480,true);_ready=c;Queue(now+100,c);Skill(skill,start,c.Destination,1);Self.StopAt(body,now);Self.SyncSpeed(now);
    }
}
