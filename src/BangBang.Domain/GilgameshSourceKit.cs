namespace BangBang.Domain;

/// <summary>gilgamesh_actions.py: ten persistent field pulses, forty separate collision-checked weapons.</summary>
public sealed class GilgameshSourceKit(SourceActorState self):SourceBatchKit(self)
{
    public override bool BorrowChainPending=>false;
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>{[0]=362100,[1]=362201,[2]=362301,[10]=362401};
    private sealed record Field(uint Id,MapPoint Position,SourceDecimal Power,int Generation,int Index):SourceKitEvent;
    private sealed record SweepState(long Begin,int Generation,MapPoint Direction);
    private sealed record Weapon(SweepState Cast,int Index):SourceKitEvent;
    private sealed record Expire(uint Id):SourceKitEvent;
    private sealed record Mark(ActorLife Target,int Version,List<long> Hits);
    private readonly Dictionary<int,Mark> _marks=[];private SweepState? _sweep;
    public override bool AcceptsOutsideAim(int slot,long now)=>slot!=1;
    public override bool CcImmune(bool slow)=>_sweep is {} c&&Arena.Now<c.Begin;
    internal MapPoint? BotSweepDirection => _sweep?.Direction;
    public override void Spawn(long now){_marks.Clear();Buffs(now,362101,362102);}
    private void End(long now){_sweep=null;foreach(int b in Enumerable.Range(362302,4))if(Self.Buffs.GetRaw(b)is not null)Self.RemoveBuff(b,now);}
    public override void Interrupt(long now){if(!Self.Alive||_sweep is {} c&&now>=c.Begin)End(now);}
    public override void Update(long now){if(_sweep is {} c&&now>=c.Begin&&Self.Sealed(2,now))End(now);}
    public override void TargetDied(SourceActorState target,long now)=>_marks.Remove(target.Id);
    private void Impact(SourceActorState t,SourceDecimal raw,int generation,long now,bool periodic=false)
    {if(Self.BorrowExecution is not null){Self.Damage(t,raw,now,"energy",sourceLife:new(Self.Id,generation),periodic:periodic);return;}
        bool lost=Self.Damage(t,raw,now,"energy",periodic:periodic);if(!lost||!t.Alive||!Self.Alive||Self.Generation!=generation)return;_marks.TryGetValue(t.Id,out var m);var hits=m is not null&&m.Target==t.Life&&t.HasBuff(362103,now)&&t.Buffs.Version(362103)==m.Version?m.Hits.Where(n=>n>=now-2000).ToList():[];hits.Add(now);
        if(hits.Count>=7){_marks.Remove(t.Id);t.RemoveBuff(362103,now);Self.Buff(362107,now,t,duration:2000);Queue(now+500,new Expire(Arena.AddObject(Self,362403,t.PositionAt(now))));return;}Self.Buff(362103,now,t);if(t.HasBuff(362103,now))_marks[t.Id]=new(t.Life,t.Buffs.Version(362103),hits);
    }
    public override void Hit(SourceFlight f,SourceActorState target,long now){if(f.Path.Template==362501)Impact(target,f.Raw,f.SourceLife.Generation,now);else base.Hit(f,target,now);}
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is Expire e){Arena.RemoveObject(e.Id);return;}if(value is Field f){foreach(var t in Enemies().Where(t=>SourceBattleMap.Distance(f.Position,t.PositionAt(now))<=144)){Impact(t,f.Power*D(".6"),f.Generation,now,true);Self.Buff(362203,now,t,stacks:1);}if(f.Index==10)Arena.RemoveObject(f.Id);else Queue(now+300,f with{Index=f.Index+1});return;}
        if(value is not Weapon w||!ReferenceEquals(_sweep,w.Cast)||!Self.Alive||Self.Generation!=w.Cast.Generation)return;if(Self.Sealed(2,now)){End(now);return;}var p=Self.PositionAt(now);var d=w.Cast.Direction;double offset=-48+96*Arena.Random();var start=new MapPoint(Math.Round(p.X-d.Y*offset,MidpointRounding.ToEven),Math.Round(p.Y+d.X*offset,MidpointRounding.ToEven));var dest=new MapPoint(Math.Round(start.X+d.X*840,MidpointRounding.ToEven),Math.Round(start.Y+d.Y*840,MidpointRounding.ToEven));Arena.Shoot(Self,362501,start,dest,Self.Stat("iEgAtk",now)*D(".72"),"energy",throughWalls:true);if(w.Index<39)Queue(now+100,w with{Index=w.Index+1});else End(now);
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||slot is 0 or 2&&start==dest||slot==1&&(!Arena.Map.Inside(dest)||SourceBattleMap.Distance(start,dest)>600))return;Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1=>8000,2=>25000,_=>8000},slot);var power=Self.Stat("iEgAtk",now);
        if(slot==0)Arena.Shoot(Self,skill,start,dest,power,"energy",basic:true);else if(slot==1){Skill(skill,start,dest);Queue(now+300,new Field(Arena.AddObject(Self,skill,dest),dest,power,Self.Generation,1));}else if(slot==2){double len=SourceBattleMap.Distance(start,dest);_sweep=new(now+300,Self.Generation,new((dest.X-start.X)/len,(dest.Y-start.Y)/len));Queue(now+400,new Weapon(_sweep,0));Skill(skill,start,dest,1);Buffs(now,362302,362303,362304,362305);}else{Skill(skill,start,start);Buffs(now,362401,362403);Self.AddShield(362402,Self.MaxHp*D(".2"),now);}Cooldown(slot,now);
    }
}
