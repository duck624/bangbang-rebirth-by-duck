namespace BangBang.Domain;

/// <summary>wukong_actions.py: empowered cone, one reactive shield, protected delayed landing.</summary>
public sealed class WukongSourceKit(SourceActorState self) : SourceBatchKit(self)
{
    public override bool BorrowChainPending=>_ready is not null;
    public override IReadOnlyDictionary<int,int> Slots { get; }=new Dictionary<int,int>{[0]=310100,[1]=310201,[2]=310301,[10]=310401};
    private sealed record Ready(int Slot,int Skill,MapPoint Destination,SourceDecimal Power) : SourceKitEvent;
    private sealed record Land(MapPoint Destination,SourceDecimal Power,IReadOnlyList<uint> Objects) : SourceKitEvent;
    private sealed record Expire(uint Id) : SourceKitEvent;
    private Ready? _ready;private Land? _vanish;
    public override bool AcceptsOutsideAim(int slot,long now)=>slot==10;
    public override bool CastLocked=>_ready is not null||_vanish is not null;
    public override bool WalkingLocked=>CastLocked;
    public override bool CcImmune(bool slow)=>_vanish is not null;
    public override bool RejectBuff(SourceActorState caster,int template)=>_vanish is not null&&caster.Camp!=Self.Camp;
    public override SkillStatus Status(int slot,long now)=>new(slot==0&&Self.HasBuff(310111,now)?310121:Slots[slot],slot,-1,Self.Cooldowns[slot],0);
    public override void Spawn(long now){Self.Buff(310101,now);Cooldown(0,now,true);}
    private void Empower(long now){ if(Self.BorrowExecution is not null)return;Buffs(now,310111,310112);Cooldown(0,now,true);}
    public override void BuffRemoved(int template,long now){if(template==310111){Self.RemoveBuff(310112,now);Cooldown(0,now,true);}}
    public override void SkillDamageReceived(SourceActorState source,SourceHit hit,long now)
    {if(!Self.Alive||hit.Potential<=0||!Self.HasBuff(310204,now))return;Self.RemoveBuff(310204,now);foreach(int s in new[]{1,10}){Self.Cooldowns[s]=now+(long)Math.Round(Math.Max(0,Self.Cooldowns[s]-now)*.75,MidpointRounding.ToEven);Cooldown(s,now);}Self.AddShield(310223,Self.MaxHp*D(".25"),now);}
    public override void Interrupt(long now){if(_ready is {} c){_ready=null;Arena.Emit(new InterruptFact(Self.Id,c.Skill));}if(!Self.Alive&&_vanish is {} v){foreach(uint id in v.Objects)Arena.RemoveObject(id);_vanish=null;Self.Hidden=Self.Immune=false;}Self.SyncSpeed(now);}
    public override void Update(long now){if(_ready is {} c&&Self.Sealed(c.Slot,now))Interrupt(now);}
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is Expire e){Arena.RemoveObject(e.Id);return;}
        if(value is Ready c){if(!ReferenceEquals(_ready,c)||!Self.Alive)return;_ready=null;var start=Self.PositionAt(now);Skill(c.Skill,start,c.Destination);foreach(var t in Enemies().Where(t=>c.Slot==0?SourceMeleeRules.InCone(t.PositionAt(now),start,c.Destination,192,180):SourceBattleMap.Distance(start,t.PositionAt(now))<=216)){Self.Damage(t,c.Power*D(c.Slot==0?"2":"1.77"),now,basic:c.Slot==0,lifesteal:c.Slot==0?D(".25"):0);Self.Buff(c.Slot==0?310122:310402,now,t);if(c.Slot==0)Self.Buff(310123,now,t);}if(c.Slot==10)Empower(now);Self.SyncSpeed(now);}
        else if(value is Land l){if(!ReferenceEquals(_vanish,l)||!Self.Alive)return;_vanish=null;Self.Hidden=Self.Immune=false;Self.RemoveBuff(310302,now);foreach(var t in Enemies().Where(t=>SourceBattleMap.Distance(l.Destination,t.PositionAt(now))<=192)){Self.Damage(t,l.Power*D("4.87"),now);Self.Buff(310312,now,t);}Empower(now);Self.SyncSpeed(now);}
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||slot is 0 or 1 or 2&&(start==dest||!Arena.Map.Inside(dest)))return;
        if(Self.HasBuff(310211,now)&&Self.Motion is {} m){start=Self.MoveDestination(m.Start,Self.PositionAt(now));Self.StopAt(start,now);Self.ForcedUntil=0;Self.RemoveBuff(310211,now);}
        var power=Self.Stat("iAttack",now);Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1=>6000,2=>20000,_=>8000},slot);Cooldown(slot,now);
        if(slot==0&&!Self.HasBuff(310111,now)){Arena.Shoot(Self,310100,start,dest,power,"physical",basic:true);return;}
        if(slot is 0 or 10){skill=slot==0?310121:310401;if(slot==0)Self.RemoveBuff(310111,now);var body=Stop(now,start);_ready=new(slot,skill,dest,power);Queue(now+(slot==0?10:100),_ready);Skill(skill,start,dest,1);Self.StopAt(body,now);Self.SyncSpeed(now);return;}
        if(slot==1){var body=Stop(now,start);Move(Self,body,SourceMeleeRules.Aimed(start,dest,384,true),960,now,3);foreach(int b in new[]{310202,310203,310204,310211})Self.Buff(b,now,duration:b==310211?(int)(Self.ForcedUntil-now):null);Empower(now);Skill(skill,start,Self.Motion!.Value.Destination);return;}
        dest=Self.BlinkDestination(start,SourceMeleeRules.Aimed(start,dest,264));Self.Position=dest;Self.Motion=null;Self.Hidden=Self.Immune=true;var ids=new List<uint>();foreach(var (b,p,life) in new[]{(310302,start,360),(310304,dest,700),(310305,dest,1350)}){uint id=Arena.AddObject(Self,b,p);ids.Add(id);Queue(now+life,new Expire(id));}_vanish=new(dest,power,ids);Queue(now+700,_vanish);Self.Buff(310302,now);Self.StopAt(dest,now);Self.SyncSpeed(now);
    }
}
