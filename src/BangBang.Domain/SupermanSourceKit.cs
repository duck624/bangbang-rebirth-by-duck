namespace BangBang.Domain;

/// <summary>superman_actions.py: no native R, human-count aura, one contact per dash and delayed target landing.</summary>
public sealed class SupermanSourceKit : SourceBatchKit
{
    public SupermanSourceKit(SourceActorState a) : base(a) => a.Cooldowns.Remove(10);
    public override bool BorrowChainPending=>_dash is not null;
    public override IReadOnlyDictionary<int,int> Slots { get; } = new Dictionary<int,int>{[0]=328100,[1]=328201,[2]=328301};
    private sealed record Aura(int Generation) : SourceKitEvent;
    private sealed record class Dash(long previous, MapPoint direction, SourceDecimal power) : SourceKitEvent { public long Previous=previous; public MapPoint Direction=direction; public SourceDecimal Power=power; public HashSet<ActorLife> Hits=[]; public int Count; }
    private sealed record Landing(ActorLife Target, SourceDecimal Power, uint Warning) : SourceKitEvent;
    private Dash? _dash; private int _nearby;
    internal bool BotDash => _dash is not null;
    public override void Spawn(long now) { _nearby=0; Queue(now,new Aura(Self.Generation)); Self.Buff(328131,now); }
    public override void Interrupt(long now) { if(_dash is null)return; _dash=null; Self.Position=Self.PositionAt(now); Self.Motion=null; Self.ForcedUntil=now; Remove(now,328212); Self.SyncSpeed(now); }
    public override void Event(SourceKitEvent value,long now)
    {
        switch(value)
        {
            case Aura a:
                if(!Self.Alive||Self.Generation!=a.Generation)return;
                int count=Math.Min(5,AllEnemies().Count(t=>t.Info.Summon is null&&SourceBattleMap.Distance(Self.PositionAt(now),t.PositionAt(now))<=408));
                if(count!=_nearby){if(_nearby>0)Remove(now,328100+_nearby,328110+_nearby,328120+_nearby);_nearby=count;}
                if(count>0)Buffs(now,328100+count,328110+count,328120+count);Queue(now+1000,a);break;
            case Dash c:
                if(!ReferenceEquals(_dash,c)||!Self.Alive)return;var begin=Self.PositionAt(c.Previous);var end=Self.PositionAt(now);
                foreach(var t in Enemies(false))
                {
                    if(c.Hits.Contains(t.Life)||SourceProjectileRules.ActorContact(begin,end,t.ProjectileView(c.Previous,now),36)is null)continue;
                    c.Hits.Add(t.Life);Self.Damage(t,c.Power*D("1.32"),now);bool immune=ImmuneCc(t,now);Self.Buff(328222,now,t);
                    if(t.Alive&&!immune){var p=t.PositionAt(now);Move(t,p,new(p.X+c.Direction.X*72,p.Y+c.Direction.Y*72),480,now,1);}
                    if(t.Info.Summon is null){c.Count=Math.Min(4,c.Count+1);foreach(int id in Enumerable.Range(328231,5))Self.RemoveBuff(id,now);Self.Buff(328230+c.Count,now);}
                }
                if(Self.Motion is not {} motion||now>=motion.End){_dash=null;Self.RemoveBuff(328212,now);}else{c.Previous=now;Queue(Math.Min(now+20,motion.End),c);}break;
            case Landing c:
                Arena.RemoveObject(c.Warning);var target=Arena.Actor(c.Target.ObjectId);if(target?.Alive!=true||target.Life!=c.Target)return;var pos=target.PositionAt(now);Self.Buff(328304,now,target);Self.Buff(328307,now,target);
                foreach(var t in AllEnemies().Where(t=>SourceBattleMap.Distance(pos,t.PositionAt(now))<=120)){Self.Damage(t,c.Power*D("2.62"),now);Self.Buff(328306,now,t);}break;
        }
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||!Arena.Map.Inside(dest)||slot is 0 or 1&&start==dest)return;
        var target=slot==2?Enemies(false).Where(a=>SourceBattleMap.Distance(start,a.PositionAt(now))<=240&&Arena.TeamVisible(Self,a,now)).OrderBy(a=>SourceBattleMap.Distance(start,a.PositionAt(now))).ThenBy(a=>a.Id).FirstOrDefault():null;if(slot==2&&target is null)return;
        var power=Self.Stat("iAttack",now);Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1=>6000,_=>20000},slot);Cooldown(slot,now);
        if(slot==0){Arena.Shoot(Self,skill,start,dest,power,"physical",basic:true);return;}
        double dist=SourceBattleMap.Distance(start,dest);
        if(slot==1){var endpoint=SourceGeometry.PointAt(start,dest,Math.Min(1,480/dist));var body=Stop(now,start);Move(Self,body,endpoint,600,now,3);_dash=new(now,new((dest.X-start.X)/dist,(dest.Y-start.Y)/dist),power);Queue(Math.Min(now+20,Self.Motion!.Value.End),_dash);Self.Buff(328212,now,duration:(int)(Self.ForcedUntil-now));Skill(skill,start,Self.Motion.Value.Destination);return;}
        var desired=SourceGeometry.PointAt(start,dest,Math.Min(1,528/Math.Max(1,dist)));bool imm=ImmuneCc(target!,now);var origin=target!.PositionAt(now);if(!imm)origin=SourceMeleeRules.PrepareDisplacement(target,now).Position;var landing=imm?origin:target.MoveDestination(origin,desired);Skill(skill,start,landing,target:target.Id);
        if(!imm)Move(target,origin,landing,Math.Max(1,SourceBattleMap.Distance(origin,landing)*1000/900),now,4);
        uint warning=Arena.AddObject(Self,328311,landing);Self.Damage(target,power*D("1.05"),now);Self.Buff(328303,now,target);Queue(now+1000,new Landing(target.Life,power,warning));
    }
}
