namespace BangBang.Domain;

/// <summary>lubu_actions.py: native MP costs, one bounded E recast and one resource/CD reward per volley.</summary>
public sealed class LuBuSourceKit(SourceActorState self) : SourceBatchKit(self)
{
    public override bool BorrowChainPending=>_ready is not null;
    public override IReadOnlyDictionary<int,int> Slots { get; }=new Dictionary<int,int>{[0]=349100,[1]=349201,[2]=349301,[10]=349401};
    private sealed record Regen(int Generation) : SourceKitEvent;
    private sealed record Arrive(int Slot,int Skill,MapPoint Start,MapPoint Destination,SourceDecimal Power,uint Object=0) : SourceKitEvent;
    private Arrive? _ready;
    public override bool CastLocked=>_ready is not null;
    public override bool WalkingLocked=>CastLocked;
    public override bool CcImmune(bool slow)=>_ready?.Slot==2;
    public override bool RejectBuff(SourceActorState caster,int template)=>_ready?.Slot==2&&caster.Camp!=Self.Camp;
    public override SkillStatus Status(int slot,long now){bool second=slot==1&&Self.HasBuff(349204,now);return new(second?349211:slot==0&&Self.HasBuff(349111,now)?349121:Slots[slot],slot,-1,second?0:Self.Cooldowns[slot],0);}
    public override void Spawn(long now){Self.Mp=(int)Self.BaseStat("iMp").TruncateInt64();Queue(now+5000,new Regen(Self.Generation));Self.Buff(349101,now);Cooldown(0,now,true);Cooldown(1,now,true);}
    private void Empower(long now){ if(Self.BorrowExecution is not null)return;Self.AddShield(349112,Self.MaxHp*D(".15"),now);Buffs(now,349111,349113,349114);Cooldown(0,now,true);}
    public override void BuffRemoved(int template,long now){if(template==349111){Remove(now,349113,349114);Cooldown(0,now,true);}if(template==349204)Cooldown(1,now,true);}
    public override void Interrupt(long now){if(_ready is not {} c)return;_ready=null;Self.Hidden=Self.Immune=false;if(c.Object!=0)Arena.RemoveObject(c.Object);Arena.Emit(new InterruptFact(Self.Id,c.Skill));Self.SyncSpeed(now);}
    public override void Update(long now){if(_ready is {Slot:not 2}&&Self.Sealed(1,now))Interrupt(now);}
    public override bool FlightStep(SourceFlight f,long now)
    {
        if(f.Path.Template==349401)return Sweep(f,now,36,t=>{Self.Damage(t,f.Raw,now);Self.Buff(349402,now,t);if(Self.Alive&&Self.Life==f.SourceLife)Resource(20,now);});
        if(f.Path.Template is not(349100 or 349121))return false;var p=f.Path;var start=SourceGeometry.PointAt(p.Start,p.Destination,(double)(p.Previous-p.Begin)/(p.Finish-p.Begin));var end=SourceGeometry.PointAt(p.Start,p.Destination,Math.Min(1,(double)(now-p.Begin)/(p.Finish-p.Begin)));var hits=Enemies(false).Select(a=>(A:a,H:SourceProjectileRules.ActorContact(start,end,a.ProjectileView(p.Previous,now),36))).Where(x=>x.H.HasValue).OrderBy(x=>x.H).ThenBy(x=>x.A.Id).ToArray();double? wall=Arena.Map.WallContact(start,end);
        if(hits.Length>0&&(!wall.HasValue||hits[0].H<wall)){var target=hits[0].A;if(Blocked(f,target,now)){Arena.EndFlight(f.Id,false);return true;}var center=SourceGeometry.PointAt(start,end,hits[0].H!.Value);bool landed=false;foreach(var t in Enemies().Where(t=>t==target||SourceBattleMap.Distance(center,t.PositionAt(now))<=(p.Template==349121?120:96)))landed|=Self.Damage(t,f.Raw,now,basic:true,attackKey:f.AttackKey);if(Self.Alive&&Self.Life==f.SourceLife){Resource(p.Template==349121?15:5,now);if(landed&&p.Template==349121)foreach(int s in new[]{1,2,10}){Self.Cooldowns[s]=Math.Max(now,Self.Cooldowns[s]-1000);Cooldown(s,now);}}Arena.EndFlight(f.Id,true);return true;}
        if(wall.HasValue||now>=p.Finish)Arena.EndFlight(f.Id,wall.HasValue);else{f.Path=p with{Previous=now};Arena.Schedule(Math.Min(now+20,p.Finish),new ProjectileTickEvent(f.Id));}return true;
    }
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is Regen g){if(!Self.Alive||Self.Generation!=g.Generation)return;Queue(now+5000,g);Resource(10,now);return;}
        if(value is not Arrive c||!ReferenceEquals(_ready,c)||!Self.Alive)return;_ready=null;Self.Hidden=Self.Immune=false;Self.StopAt(Self.BlinkDestination(c.Start,c.Destination),now);if(c.Slot==1)Skill(349201,c.Start,Self.Position);else{Arena.RemoveObject(c.Object,true);Self.RemoveBuff(349302,now);}bool landed=false;
        foreach(var t in Enemies().Where(t=>SourceBattleMap.Distance(Self.Position,t.PositionAt(now))<=(c.Slot==1?168:192))){landed|=Self.Damage(t,c.Power*D(c.Slot==1?"1.55":"3.88"),now);foreach(int b in c.Slot==1?new[]{349205,349203}:new[]{349322,349323})Self.Buff(b,now,t);}if(c.Slot==1&&landed){Self.Buff(349204,now);Cooldown(1,now,true);}Self.SyncSpeed(now);
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        bool second=slot==1&&Self.HasBuff(349204,now);if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||!second&&Self.Cooldowns[slot]>now||!Arena.Map.Inside(dest)||start==dest)return;int cost=second?0:slot switch{0=>0,1=>30,2=>50,_=>20};if(Self.Mp<cost)return;
        var power=Self.Stat("iAttack",now);if(!second)Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1=>8000,2=>25000,_=>6000},slot);Resource(-cost,now);Cooldown(slot,now);
        if(slot==0){bool enhanced=Self.HasBuff(349111,now);if(enhanced)Self.RemoveBuff(349111,now);Arena.Shoot(Self,enhanced?349121:349100,start,dest,power*(enhanced?2:1),"physical",basic:true);return;}Empower(now);
        if(second){Self.RemoveBuff(349204,now);Skill(349211,start,dest);foreach(var t in Enemies().Where(t=>SourceMeleeRules.InCone(t.PositionAt(now),start,dest,168,180))){Self.Damage(t,power*D("1.58"),now);Self.RestoreHp((Self.MaxHp-Self.Hp)*D(".15"),now);}return;}
        if(slot==10){Arena.Shoot(Self,skill,start,dest,power*D("1.84"),"physical",throughWalls:true);return;}var body=slot==1?Stop(now,start):start;Self.Position=body;Self.Motion=null;dest=Self.BlinkDestination(start,SourceMeleeRules.Aimed(start,dest,slot==1?240:720));uint id=0;if(slot==2){Self.Hidden=Self.Immune=true;id=Arena.AddObject(Self,349311,dest);Self.Buff(349302,now);}_ready=new(slot,skill,start,dest,power,id);Queue(now+(slot==1?50:1000),_ready);Skill(skill,start,dest,1);Self.StopAt(body,now);Self.SyncSpeed(now);
    }
}
