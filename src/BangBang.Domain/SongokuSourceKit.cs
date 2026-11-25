namespace BangBang.Domain;

/// <summary>songoku_actions.py: no R; count the enemy tanks at cast time, not after displacement.</summary>
public sealed class SongokuSourceKit:SourceBatchKit
{
    public SongokuSourceKit(SourceActorState a):base(a)=>a.Cooldowns.Remove(10);
    public override bool BorrowChainPending=>false;
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>{[0]=316100,[1]=316201,[2]=316301};
    private sealed record Aura(int Generation):SourceKitEvent;
    private sealed record Teleport(ActorLife Target,SourceDecimal Power):SourceKitEvent;
    private Teleport? _teleport;private int _nearby;
    internal bool BotTeleport => _teleport is not null;
    internal bool BotHasForm(long now) => Form(now).HasValue;
    public override bool AcceptsOutsideAim(int slot,long now)=>true;
    private int Count(long now)=>Math.Min(3,AllEnemies().Count(a=>a.Info.Summon is null&&SourceBattleMap.Distance(Self.PositionAt(now),a.PositionAt(now))<=432));
    private int? Form(long now)=>Enumerable.Range(316311,4).Where(t=>Self.HasBuff(t,now)).Select(t=>(int?)(t-316311)).FirstOrDefault();
    private SourceDecimal Factor(int form)=>new[]{D("1"),D("1.1"),D("1.3"),D("1.5")}[form];
    public override SourceDecimal StatBonus(string key,SourceDecimal bonus,long now)=>bonus-(key=="iEgAtk"&&Form(now)is {} f?Factor(f):0);
    private SourceDecimal Power(long now)=>Self.Stat("iEgAtk",now)*(Form(now)is {} f?1+Factor(f):1);
    public override void Spawn(long now){_nearby=0;_teleport=null;Queue(now,new Aura(Self.Generation));Self.Buff(316141,now);}
    private void RefreshAura(long now){int n=Form(now)is not null?0:Count(now);if(n!=_nearby){if(_nearby>0)Self.RemoveBuff(316130+_nearby,now);_nearby=n;}if(n>0)Self.Buff(316130+n,now);}
    public override void DefensesStripped(long now){foreach(int b in new[]{316311,316321,316331})foreach(int id in Enumerable.Range(b,4))Self.RemoveBuff(id,now);RefreshAura(now);}
    public override void Interrupt(long now){if(!Self.Alive)_teleport=null;}
    public override void Event(SourceKitEvent value,long now){if(value is Aura a){if(Self.Alive&&Self.Generation==a.Generation){Queue(now+1000,a);RefreshAura(now);}return;}if(value is not Teleport c||!ReferenceEquals(_teleport,c)||!Self.Alive)return;_teleport=null;var target=Arena.Actor(c.Target.ObjectId);if(target?.Alive!=true||target.Life!=c.Target)return;Self.StopAt(Self.BlinkDestination(Self.PositionAt(now),target.PositionAt(now)),now);Self.ForcedUntil=now;if(target.Camp!=Self.Camp){Self.Damage(target,c.Power*2,now,"energy");Self.Buff(316213,now,target);}}
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||slot==0&&start==dest)return;var target=Arena.Actor(targetId);if(slot==1&&(target?.Alive!=true||target.Untargetable||SourceBattleMap.Distance(start,target.PositionAt(now))>432||target.Camp!=Self.Camp&&!Arena.TeamVisible(Self,target,now)))return;
        var power=Power(now);Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1=>6000,_=>20000},slot);Cooldown(slot,now);if(slot==0){Arena.Shoot(Self,skill,start,dest,power,"energy",basic:true);return;}Skill(skill,start,dest,target:targetId);
        if(slot==1){_teleport=new(target!.Life,power);Self.Buff(316201,now,target);Queue(now+1000,_teleport);return;}
        int count=Count(now);foreach(var t in Enemies().Where(t=>SourceBattleMap.Distance(start,t.PositionAt(now))<=144)){var pos=t.PositionAt(now);Self.Damage(t,power*2,now,"energy");Self.Buff(316302,now,t);if(t.Alive&&!ImmuneCc(t,now)){pos=SourceMeleeRules.PrepareDisplacement(t,now).Position;var desired=SourceMeleeRules.Aimed(start,pos!=start?pos:new(start.X+1,start.Y),SourceBattleMap.Distance(start,pos)+144,true);Move(t,pos,desired,720,now,1);}}
        Buffs(now,316311+count,316321+count,316331+count);RefreshAura(now);
    }
}
