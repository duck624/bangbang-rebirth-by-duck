namespace BangBang.Domain;

/// <summary>luffy_actions.py: low-health interception, exactly five punches, one collision per pushed pair.</summary>
public sealed class LuffySourceKit : SourceBatchKit
{
    public LuffySourceKit(SourceActorState a):base(a)=>a.Cooldowns.Remove(10);
    public override bool BorrowChainPending=>false;
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>{[0]=320100,[1]=320301,[2]=320201};
    private sealed record Channel(MapPoint Start,MapPoint Destination,SourceDecimal Power) : SourceKitEvent;
    private sealed record Punch(Channel Cast,int Index) : SourceKitEvent;
    private sealed record class Push(ActorLife target,SourceMotion motion,HashSet<(ActorLife,ActorLife)> pairs,bool wall):SourceKitEvent {public ActorLife Target=target;public SourceMotion Motion=motion;public SourceMotion? WaterOrigin;public long End=motion.End,Previous=motion.Begin;public HashSet<(ActorLife,ActorLife)> Pairs=pairs;public bool Wall=wall;}
    private Channel? _channel;private long _passiveAt;
    public override bool CastLocked=>_channel is not null;
    public override bool WalkingLocked=>CastLocked;
    public override void Spawn(long now)=>Self.Buff(320102,now);
    public override SourceDecimal HealthBeforeCommit(SourceDecimal hp,long now){if(Self.Hp>0&&hp<Self.Hp&&hp<Self.MaxHp*D(".4")&&now>=_passiveAt){_passiveAt=now+30000;Self.Buff(320101,now);return SourceDecimal.Max(1,hp);}return hp;}
    public override void Interrupt(long now){if(_channel is null)return;_channel=null;Arena.Emit(new InterruptFact(Self.Id,320201));Self.SyncSpeed(now);}
    public override void Update(long now){if(_channel is not null&&Self.Sealed(2,now))Interrupt(now);}
    private void PushTarget(SourceActorState t,MapPoint direction,long now,HashSet<(ActorLife,ActorLife)> pairs)
    {
        if(!t.Alive||ImmuneCc(t,now))return;var current=t.PositionAt(now);var start=t.StopPosition(now);var finish=SourceMeleeRules.Aimed(start,new(start.X+direction.X,start.Y+direction.Y),240,true);var wall=Arena.Map.WallContact(start,finish,36);if(wall.HasValue)finish=SourceGeometry.PointAt(start,finish,Math.Max(0,wall.Value-.00001));var requested=finish;if(start!=current){t.Position=start;t.Motion=null;}t.Kit.Interrupt(now);if(start!=current)t.StopAt(start,now);Move(t,start,finish,480,now,1);var cast=new Push(t.Life,t.Motion!.Value,pairs,wall.HasValue||SourceBattleMap.Distance(t.Motion.Value.Destination,requested)>.1);Queue(now+Math.Min(20,t.ForcedUntil-now),cast);Self.Buff(320311,now,t,duration:(int)(t.ForcedUntil-now));Self.Buff(320321,now,t,duration:(int)(t.ForcedUntil-now));
    }
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is Punch p){if(!ReferenceEquals(_channel,p.Cast)||!Self.Alive)return;Skill(320201,p.Cast.Start,p.Cast.Destination);foreach(var t in Enemies().Where(t=>SourceMeleeRules.InCone(t.PositionAt(now),p.Cast.Start,p.Cast.Destination,360,60))){Self.Damage(t,p.Cast.Power*D(".91"),now);if(p.Index<5)Self.Buff(320211,now,t,duration:200);}if(p.Index==5){_channel=null;Self.SyncSpeed(now);}return;}
        if(value is not Push c)return;var target=Arena.Actor(c.Target.ObjectId);if(target?.Alive!=true||target.Life!=c.Target)return;
        if(target.Motion!=c.Motion){if(target.Motion is {} clipped&&clipped.Kind==1&&clipped.End<=c.End&&target.HasBuff(320311,now)&&target.WaterMotionGeneration==target.Generation&&target.WaterReclippedMotion==clipped&&target.WaterMotionOrigin==(c.WaterOrigin??c.Motion)){c.WaterOrigin=target.WaterMotionOrigin;c.Motion=clipped;c.Previous=Math.Max(c.Previous,clipped.Begin);c.End=clipped.End;c.Wall=true;}else{target.RemoveBuff(320311,now);target.RemoveBuff(320321,now);return;}}
        var start=target.PositionAt(c.Previous);var end=target.PositionAt(now);
        var contacts=Arena.Actors.Where(a=>a!=target&&a.Alive&&!a.Untargetable).Select(a=>(A:a,Pair:target.Id<a.Id?(target.Life,a.Life):(a.Life,target.Life),H:SourceProjectileRules.ActorContact(start,end,a.ProjectileView(c.Previous,now),72))).Where(x=>x.H.HasValue&&!c.Pairs.Contains(x.Pair)).OrderBy(x=>x.H).ThenBy(x=>x.A.Id).ToArray();
        if(contacts.Length>0||now>=c.End){SourceActorState? other=null;MapPoint pos=end;if(contacts.Length>0){var hit=contacts[0];c.Pairs.Add(hit.Pair);other=hit.A;pos=target.MoveDestination(start,SourceGeometry.PointAt(start,end,hit.H!.Value));}target.ForcedUntil=now;target.Position=pos;target.Motion=null;target.RemoveBuff(320311,now);target.RemoveBuff(320321,now);Arena.Emit(new PositionFact(target.Id,pos));if(other is not null||c.Wall){var amount=target.MaxHp*D(".05");foreach(var t in new[]{target,other}.Where(t=>t is not null&&(t==target||t.Camp!=Self.Camp)).Cast<SourceActorState>()){Self.Buff(320411,now,t);Self.Damage(t,amount,now);}}return;}
        c.Previous=now;Queue(Math.Min(now+20,c.End),c);
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||start==dest||!Arena.Map.Inside(dest))return;
        var power=Self.Stat("iAttack",now);Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1=>8000,_=>25000},slot);Cooldown(slot,now);if(slot==0){Arena.Shoot(Self,skill,start,dest,power,"physical",basic:true);return;}
        if(slot==1){Skill(skill,start,dest);var pairs=new HashSet<(ActorLife,ActorLife)>();foreach(var t in Enemies().Where(t=>SourceMeleeRules.InStrip(t.PositionAt(now),start,dest,360,72))){Self.Damage(t,power*D("1.24"),now);PushTarget(t,new(dest.X-start.X,dest.Y-start.Y),now,pairs);}return;}
        Stop(now,start);_channel=new(start,dest,power);foreach(var t in Enemies().Where(t=>SourceMeleeRules.InCone(t.PositionAt(now),start,dest,360,60)))Self.Buff(320211,now,t,duration:1000);for(int i=1;i<=5;i++)Queue(now+i*200,new Punch(_channel,i));Self.SyncSpeed(now);
    }
}
