namespace BangBang.Domain;

/// <summary>falcon_actions.py: MP ammunition, exact precision counter, independent four-stage marks.</summary>
public sealed class FalconSourceKit(SourceActorState self):SourceBatchKit(self)
{
    public override bool BorrowChainPending=>_dash is not null;
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>{[0]=379100,[1]=379201,[2]=379301,[10]=379401};
    private sealed record Reload(int Generation):SourceKitEvent;
    private sealed record Dash(int Generation):SourceKitEvent;
    private sealed record Radar(uint Id,MapPoint Position,long End):SourceKitEvent;
    private sealed record Explosion(uint Id,MapPoint Position,SourceDecimal Power,int Index):SourceKitEvent;
    private sealed class Mark(ActorLife target,int gen,SourceDecimal power,int version,long end){public ActorLife Target=target;public int Generation=gen,Version=version,Index;public SourceDecimal Power=power;public long End=end;}
    private readonly Dictionary<int,Mark> _marks=[];private Reload? _reload;private Dash? _dash;private int _enhanced,_precision;
    internal bool BotDash => _dash is not null;
    internal int BotEnhanced => _enhanced;
    public override SkillStatus Status(int slot,long now)=>new(slot==0&&_enhanced>0?379211:Slots[slot],slot,-1,Self.Cooldowns[slot],0);
    public override void Spawn(long now){Self.Mp=(int)Self.BaseStat("iMp").TruncateInt64();_reload=null;_dash=null;_enhanced=_precision=0;Buffs(now,379101,379102,379103,379104,379105,379106);Cooldown(0,now,true);Arena.Emit(new MpFact(Self.Id,Self.Mp));}
    public override SourceDecimal FinalCombatStat(SourceDecimal v)=>v.RoundSignificantEven(28);
    private SourceDecimal MissingBonus()=> (D(".5")*(1-(Self.Hp/Self.MaxHp).RoundSignificantEven(28)).RoundSignificantEven(28)).RoundSignificantEven(28);
    public override SourceDecimal StatBonus(string key,SourceDecimal bonus,long now)=>(bonus+(key=="iEgAtk"?MissingBonus():0)).RoundSignificantEven(28);
    public override bool InverseArmor(bool basic,long now)=>basic&&Self.HasBuff(379113,now);
    private void StartReload(long now){ if(Self.BorrowExecution is not null)return;if(_reload is not null||!Self.Alive||Self.Mp>=10)return;_reload=new(Self.Generation);Queue(now+1000,_reload);Self.Buff(379114,now);}
    public override void Update(long now)=>StartReload(now);
    public override void Interrupt(long now){if(_dash is null)return;_dash=null;SourceMeleeRules.PrepareDisplacement(Self,now,interrupt:false,cancelMotion:true);Remove(now,379202,379207);}
    private void Precision(long now){ if(Self.BorrowExecution is not null)return;int[] bs=[379111,379121,379122];if(_precision>0&&!Self.HasBuff(bs[_precision-1],now))_precision=0;Remove(now,bs);_precision++;if(_precision==4){_precision=0;Self.Buff(379113,now);}else Self.Buff(bs[_precision-1],now);}
    public override void Hit(SourceFlight f,SourceActorState target,long now)
    {
        base.Hit(f,target,now);bool current=Self.Alive&&Self.Life==f.SourceLife;
        if(f.Path.Template==379301){Self.Buff(379302,now,target);Self.Buff(379303,now,target);if(target.HasBuff(379302,now)&&target.Buffs.LastCaster(379302)==Self.Id&&target.HasBuff(379303,now)&&target.Buffs.LastCaster(379303)==Self.Id)_marks[target.Id]=new(target.Life,f.SourceLife.Generation,f.Power,target.Buffs.Version(379302),now+4000);return;}
        if(!f.Basic)return;if(current)Precision(now);if(f.Path.Template==379211&&Arena.Random()<.25)Self.Buff(379212,now,target);
        if(_marks.TryGetValue(target.Id,out var m)&&target.Alive&&target.Life==m.Target&&m.End>now&&target.HasBuff(379302,now)&&target.Buffs.Version(379302)==m.Version&&m.Index<4&&f.SourceLife.Generation==m.Generation){int i=m.Index++;var pos=target.PositionAt(now);Queue(now+400,new Explosion(Arena.AddObject(Self,379321+i,pos),pos,m.Power,i));target.RemoveBuff(i==0?379303:379310+i,now);if(i<3)Self.Buff(379311+i,now,target,duration:(int)(m.End-now));}
    }
    public override void TargetDied(SourceActorState target,long now)=>_marks.Remove(target.Id);
    private void Reveal(Radar c,long now){foreach(var t in Arena.Actors.ToArray()){if(t.Camp!=Self.Camp)t.Kit.ClearHiddenTraps(c.Position,192);if(t.Alive&&t.Camp!=Self.Camp&&SourceBattleMap.Distance(c.Position,t.PositionAt(now))<=192){Self.Buff(379411,now,t);Self.Buff(379412,now,t);}}}
    public override void Event(SourceKitEvent value,long now)
    {
        switch(value){case Reload r:if(!ReferenceEquals(_reload,r)||!Self.Alive)return;_reload=null;Resource(100,now);Self.RemoveBuff(379114,now);break;
        case Dash d:if(!ReferenceEquals(_dash,d)||!Self.Alive)return;_dash=null;_reload=null;_enhanced=5;Resource(100,now);Self.RemoveBuff(379114,now);Buffs(now,379203,379204,379206);Cooldown(0,now,true);Cooldown(0,now);Self.SyncSpeed(now);break;
        case Radar r:Reveal(r,now);if(now<r.End)Queue(Math.Min(now+250,r.End),r);else Arena.RemoveObject(r.Id);break;
        case Explosion e:Arena.RemoveObject(e.Id);foreach(var t in AllEnemies()){double dist=SourceBattleMap.Distance(e.Position,t.PositionAt(now));if(dist<=192)Self.Damage(t,e.Power*(D(".75")+D(".25")*e.Index)*(1-D(".5")*D(dist.ToString("R",System.Globalization.CultureInfo.InvariantCulture))/192),now,"energy");}break;}
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||!Arena.Map.Inside(dest)||slot!=10&&start==dest||slot==10&&SourceBattleMap.Distance(start,dest)>600)return;if(slot==0&&Self.BorrowExecution is null&&Self.Mp<10){StartReload(now);return;}
        var power=Self.Stat("iEgAtk",now);Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1=>6000,2=>25000,_=>8000},slot);
        if(slot==0&&Self.BorrowExecution is not null){Arena.Shoot(Self,379211,start,dest,power,"energy",basic:true,lifesteal:D(".5"),power:power);if(--_enhanced==0)Remove(now,379203,379204);Cooldown(0,now,true);return;}
        if(slot==0){bool enhanced=_enhanced>0;var steal=Arena.Controls.AttributeBonus(Self.ControlState(),new HashSet<int>{28},now,Self.CrystalBonus(28))+MissingBonus()+(enhanced?D(".5"):0);Arena.Shoot(Self,enhanced?379211:379100,start,dest,power,"energy",basic:true,speedMultiplier:1.5,lifesteal:steal,power:power);Resource(-10,now);if(enhanced&&--_enhanced==0){Remove(now,379203,379204);Cooldown(0,now,true);}StartReload(now);}
        else if(slot==1){var end=SourceGeometry.PointAt(start,dest,Math.Min(1,336/SourceBattleMap.Distance(start,dest)));var body=Stop(now,start);Move(Self,body,end,720,now,4);_dash=new(Self.Generation);Queue(now+450,_dash);Buffs(now,379202,379207);Skill(skill,start,Self.Motion!.Value.Destination);}
        else if(slot==2)Arena.Shoot(Self,skill,start,dest,power*D("1.57"),"energy",throughWalls:true,power:power);
        else{var c=new Radar(Arena.AddObject(Self,379402,dest),dest,now+5000);Skill(skill,start,dest);Reveal(c,now);Queue(now+250,c);}Cooldown(slot,now);
    }
}
