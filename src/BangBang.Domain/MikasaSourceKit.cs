namespace BangBang.Domain;

/// <summary>mikasa_actions.py: a thin terrain-only hook, bounded rope lifetime and independent reserves.</summary>
public sealed class MikasaSourceKit(SourceActorState self):SourceBatchKit(self)
{
    public override bool BorrowChainPending=>_ready is not null||_dash is not null;
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>{[0]=352100,[1]=352201,[2]=352301,[10]=352401};
    public override IReadOnlySet<int> ChargedSlots {get;}=new HashSet<int>{1,2};
    private sealed record Energy(int Generation):SourceKitEvent;
    private sealed record Reload(MapPoint Destination):SourceKitEvent;
    private sealed record Hook(SourceDecimal Power,int Generation);
    private sealed record class Dash(long Previous,long End,SourceDecimal Power,uint Bullet):SourceKitEvent{public long Prev=Previous;public HashSet<ActorLife> Hits=[];}
    private Reload? _ready;private Hook? _hook;private Dash? _dash;private bool _reload;private int _eCount=3,_spaceCount=3;private long _eNext,_spaceNext;private uint _hookFlight;
    public override bool AcceptsOutsideAim(int slot,long now)=>true;
    public override bool CastLocked=>_ready is not null||_hook is not null;
    public override bool WalkingLocked=>CastLocked;
    public override bool CcImmune(bool slow)=>_dash is not null||Self.HasBuff(352404,Arena.Now);
    public override bool InverseArmorSchool(string school,bool basic,long now)=>school=="physical";
    internal bool BotReady => _ready is not null;
    internal bool BotHook => _hook is not null;
    internal bool BotDash => _dash is not null;
    internal bool BotReload => _reload;
    internal int BotECount => _eCount;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(1,_eCount,_eNext),new(2,_spaceCount,_spaceNext)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==1){_eCount=s.Count;_eNext=s.NextCharge;}if(s.Slot==2){_spaceCount=s.Count;_spaceNext=s.NextCharge;}}}
public override SkillStatus Status(int slot,long now)=>new(Slots[slot],slot,slot==1?_eCount:slot==2?_spaceCount:-1,Self.Cooldowns[slot],slot==1?_eNext:slot==2?_spaceNext:0);
    public override void Spawn(long now){Self.Mp=(int)Self.BaseStat("iMp").TruncateInt64();_hook=null;_dash=null;_ready=null;_reload=false;Queue(now+1000,new Energy(Self.Generation));Self.Buff(352101,now);Arena.Emit(new MpFact(Self.Id,Self.Mp));}
    private void EndReload(long now){if(!_reload)return;_reload=false;Self.Cooldowns[10]=now+Self.SkillCooldown(7000,10);Remove(now,352404,352405,352407);Cooldown(10,now);}
    public override void BuffRemoved(int template,long now){if(template==352406)EndReload(now);}
    private void Rope(){if(_dash is {} d)Arena.EndFlight(d.Bullet,false);}
    public override void Interrupt(long now){if(Self.Alive&&_dash is not null)return;if(_ready is not null){_ready=null;Arena.Emit(new InterruptFact(Self.Id,352401));}Rope();_hook=null;_dash=null;Self.Position=Self.PositionAt(now);Self.Motion=null;Self.ForcedUntil=now;Remove(now,352201,352601);if(!Self.Alive)EndReload(now);Self.SyncSpeed(now);}
    public override void Update(long now){while(_eNext!=0&&_eNext<=now){_eCount=Math.Min(3,_eCount+1);_eNext=_eCount<3?_eNext+Self.SkillCooldown(4000):0;Cooldown(1,now);}while(_spaceNext!=0&&_spaceNext<=now){_spaceCount=Math.Min(3,_spaceCount+1);_spaceNext=_spaceCount<3?_spaceNext+Self.SkillCooldown(4000):0;Cooldown(2,now);}}
    public override void Hit(SourceFlight f,SourceActorState target,long now){base.Hit(f,target,now);if(f.Basic&&Self.Alive&&Self.Life==f.SourceLife)Resource(5,now);}
    public override bool FlightStep(SourceFlight f,long now)
    {
        if(f.Path.Template!=352501)return false;var c=_hook;if(c is null||f.Id!=_hookFlight||!Self.Alive||Self.Generation!=c.Generation){Arena.EndFlight(f.Id,false);return true;}var p=f.Path;var start=SourceGeometry.PointAt(p.Start,p.Destination,(double)(p.Previous-p.Begin)/(p.Finish-p.Begin));var end=SourceGeometry.PointAt(p.Start,p.Destination,Math.Min(1,(double)(now-p.Begin)/(p.Finish-p.Begin)));double? a=Arena.Map.WallContact(start,end),b=SourceGeometry.RectangleContact(start,end,Arena.WaterRectangles(now),0);double? contact=a.HasValue&&b.HasValue?Math.Min(a.Value,b.Value):a??b;
        if(contact.HasValue){var latch=SourceGeometry.PointAt(start,end,contact.Value);_hook=null;Self.RemoveBuff(352201,now);Self.SyncSpeed(now);var origin=Self.PositionAt(now);var wall=Arena.Map.WallContact(origin,latch,36);var dest=wall.HasValue?SourceGeometry.PointAt(origin,latch,Math.Max(0,wall.Value-.0001)):latch;Move(Self,origin,dest,720,now,3);_dash=new(now,Self.ForcedUntil,c.Power,f.Id);Queue(now+Math.Min(20,Self.ForcedUntil-now),_dash);Buffs(now,352502,352504);Self.Buff(352601,now,duration:(int)(Self.ForcedUntil-now));Arena.EndFlight(f.Id,true);return true;}
        if(now>=p.Finish){_hook=null;Self.RemoveBuff(352201,now);Self.SyncSpeed(now);Arena.EndFlight(f.Id,false);}else{f.Path=p with{Previous=now};Arena.Schedule(Math.Min(now+20,p.Finish),new ProjectileTickEvent(f.Id));}return true;
    }
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is Energy e){if(Self.Alive&&Self.Generation==e.Generation){Queue(now+1000,e);Resource(5,now);}return;}
        if(value is Reload c){if(!ReferenceEquals(_ready,c)||!Self.Alive)return;_ready=null;var start=Self.PositionAt(now);Move(Self,start,SourceMeleeRules.Aimed(start,c.Destination,336,true),960,now,3);_reload=true;HostileCleanse(now);Resource(75,now);Buffs(now,352404,352405,352407);Self.AddShield(352406,Self.MaxHp*D(".25"),now);Self.SyncSpeed(now);return;}
        if(value is not Dash d||!ReferenceEquals(_dash,d)||!Self.Alive)return;var begin=Self.PositionAt(d.Prev);var end=Self.PositionAt(now);foreach(var t in Enemies(false)){if(d.Hits.Contains(t.Life)||SourceProjectileRules.ActorContact(begin,end,t.ProjectileView(d.Prev,now),36)is null)continue;d.Hits.Add(t.Life);Self.Damage(t,d.Power,now);Self.Buff(352602,now,t);}if(Self.Motion is not {} m||now>=m.End||now>=d.End){Rope();_dash=null;Self.RemoveBuff(352601,now);}else{d.Prev=now;Queue(Math.Min(now+20,d.End),d);}
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.ContainsKey(slot)||!Self.Alive||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||slot!=10&&Self.Blocked("attack",now)||slot==10&&(_reload||_ready is not null)||slot is 0 or 1 or 10&&start==dest||slot==1&&(_eCount==0||Self.Mp<50)||slot==2&&_spaceCount==0)return;
        if(slot==0){Self.Cooldowns[0]=now+Self.FireInterval(now);Arena.Shoot(Self,352100,start,dest,Self.Stat("iAttack",now),"physical",basic:true);}
        else if(slot==1){_eCount--;if(_eNext==0)_eNext=now+Self.SkillCooldown(4000);Self.Cooldowns[1]=now+Self.SkillCooldown(1500,1);Resource(-50,now);_hook=new(Self.Stat("iAttack",now),Self.Generation);Self.Buff(352201,now,duration:401);var f=Arena.Shoot(Self,352501,start,dest,0,"physical");_hookFlight=f?.Id??0;}
        else if(slot==2){_spaceCount--;if(_spaceNext==0)_spaceNext=now+Self.SkillCooldown(4000);Self.Cooldowns[2]=now+Self.SkillCooldown(1500,2);Skill(352301,start,start);bool critical=Self.HasBuff(352502,now);var power=Self.Stat("iAttack",now)*(critical?2:1);foreach(var t in Enemies().Where(t=>SourceBattleMap.Distance(start,t.PositionAt(now))<=144)){int stacks=t.Buffs.Get(352302,now)is {} b&&b.Caster==Self.Id?b.Stacks:0;Self.Damage(t,power*(1+D(".25")*stacks),now,lifesteal:D(".5"),criticalDisplay:critical);Self.Buff(352302,now,t,stacks:Math.Min(3,stacks+1));}}
        else{var body=Stop(now,start);Rope();_hook=null;_dash=null;Remove(now,352201,352601);HostileCleanse(now);Self.Position=body;Self.Motion=null;Self.ForcedUntil=now;_ready=new(dest);Queue(now+150,_ready);Skill(352401,start,dest,1);Self.SyncSpeed(now);}Cooldown(slot,now);
    }
}
