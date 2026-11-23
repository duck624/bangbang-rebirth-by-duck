namespace BangBang.Domain;

/// <summary>joker_actions.py: source shadow NPC, movement-distance tears and a 250ms passive gate.</summary>
public sealed class JokerSourceKit(SourceActorState self):SourceBatchKit(self)
{
    public override bool BorrowChainPending=>false;
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>{[0]=451100,[1]=451201,[2]=451301,[10]=451401};
    public override IReadOnlySet<int> ChargedSlots {get;}=new HashSet<int>{1};
    private sealed record Box(uint Id,MapPoint Position,SourceDecimal Power,int Generation):SourceKitEvent;
    private sealed record class Mark(ActorLife target,int gen,SourceDecimal power,int version,MapPoint pos):SourceKitEvent{public ActorLife Target=target;public int Generation=gen,Version=version;public SourceDecimal Power=power;public MapPoint Position=pos;public double Distance;public long End;}
    private readonly Dictionary<int,Mark> _marks=[];private int _count=3;private long _next,_passiveAt;
    
    public override IReadOnlyList<SourceStockState> StockState()=>[new(1,_count,_next)];
    public override void RestoreStocks(IReadOnlyList<SourceStockState> stocks){foreach(var s in stocks){if(s.Slot==1){_count=s.Count;_next=s.NextCharge;}}}
public override SkillStatus Status(int slot,long now)=>new(Slots[slot],slot,slot==1?_count:-1,Self.Cooldowns[slot],slot==1?_next:0);
    private void Visibility(long now)=>Self.Hidden=Self.HasBuff(451403,now)&&!Arena.Controls.Types(Self.ControlState(),now).Contains(32);
    public override void Spawn(long now){Self.Hidden=false;Buffs(now,451101,451102);}
    public override void BuffRemoved(int template,long now){if(template==451403)Visibility(now);}
    public override void Update(long now){Visibility(now);while(_next!=0&&_next<=now){_count=Math.Min(3,_count+1);_next=_count<3?_next+Self.SkillCooldown(8000):0;Cooldown(1,now);}}
    internal bool PassiveReady(long now)=>Self.Alive&&now>=_passiveAt;
    internal void Proc(long now,int gen){ if(Self.BorrowExecution is not null)return;if(!Self.Alive||Self.Generation!=gen||now<_passiveAt)return;_passiveAt=now+250;Self.RestoreHp(Self.MaxHp*D(".08"),now);if(_next!=0)_next=now+(long)Math.Round(Math.Max(0,_next-now)*.92,MidpointRounding.ToEven);foreach(int s in new[]{2,10})Self.Cooldowns[s]=now+(long)Math.Round(Math.Max(0,Self.Cooldowns[s]-now)*.92,MidpointRounding.ToEven);foreach(int s in new[]{1,2,10})Cooldown(s,now);}
    internal void Area(MapPoint pos,SourceDecimal power,SourceDecimal ratio,int gen,long now,bool slow=false){foreach(var t in AllEnemies().Where(t=>SourceBattleMap.Distance(pos,t.PositionAt(now))<=144)){Self.Damage(t,power*ratio,now);if(slow)Self.Buff(451204,now,t);Proc(now,gen);}}
    public override void TargetDied(SourceActorState target,long now)=>_marks.Remove(target.Id);
    public override void Hit(SourceFlight f,SourceActorState target,long now){base.Hit(f,target,now);if(f.Path.Template!=451301)return;Proc(now,f.SourceLife.Generation);Self.Buff(451302,now,target);if(!target.HasBuff(451302,now)||target.Buffs.LastCaster(451302)!=Self.Id)return;var m=new Mark(target.Life,f.SourceLife.Generation,f.Power,target.Buffs.Version(451302),target.PositionAt(now));_marks[target.Id]=m;Queue(now+500,m);}
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is Box b){Arena.RemoveObject(b.Id,true);Area(b.Position,b.Power,D("3.54"),b.Generation,now,true);return;}
        if(value is not Mark c)return;var target=Arena.Actor(c.Target.ObjectId);if(target?.Alive!=true||target.Life!=c.Target||!_marks.TryGetValue(target.Id,out var mark)||!ReferenceEquals(c,mark))return;
        if(c.End==0){if(target.Buffs.Version(451302)!=c.Version)return;Self.Buff(345303,now,target);if(!target.HasBuff(345303,now))return;c.Version=target.Buffs.Version(345303);c.Position=target.PositionAt(now);c.End=now+3000;}
        else{if(target.Buffs.Version(345303)!=c.Version||now>c.End)return;var pos=target.PositionAt(now);c.Distance+=SourceBattleMap.Distance(c.Position,pos);c.Position=pos;int count=(int)Math.Floor(c.Distance/24);c.Distance-=count*24;for(int i=0;i<count&&target.Alive;i++){Self.Damage(target,c.Power*D(".36"),now,"true",periodic:true);Proc(now,c.Generation);}}
        if(now<c.End)Queue(Math.Min(now+20,c.End),c);else _marks.Remove(target.Id);
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||!Arena.Map.Inside(dest)||slot is 0 or 2 or 10&&start==dest||slot==1&&(_count==0||SourceBattleMap.Distance(start,dest)>600))return;
        var power=Self.Stat("iAttack",now);Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1=>1000,2=>25000,_=>8000},slot);Self.RemoveBuff(451403,now);
        if(slot is 0 or 2){Arena.Shoot(Self,skill,start,dest,power*(slot==2?D("4.12"):1),"physical",basic:slot==0,throughWalls:slot==2,power:power);Cooldown(slot,now);return;}
        Skill(skill,start,dest);if(slot==1){_count--;if(_next==0)_next=now+Self.SkillCooldown(8000);Queue(now+1000,new Box(Arena.AddObject(Self,451201,dest),dest,power,Self.Generation));}
        else{Arena.AddJokerClone(Self,start,now);Self.StopAt(Self.BlinkDestination(start,SourceGeometry.PointAt(start,dest,Math.Min(1,336/SourceBattleMap.Distance(start,dest)))),now);Self.Buff(451403,now);Visibility(now);}Cooldown(slot,now);
    }
}

public sealed class JokerCloneSourceKit:SourceBatchKit
{
    private readonly ActorLife _owner;private SourceDecimal _received;private bool _exploded;
    public JokerCloneSourceKit(SourceActorState self,ActorLife owner):base(self){_owner=owner;Self.Cooldowns.Clear();}
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>();
    private sealed record End:SourceKitEvent;
    public override void Spawn(long now)=>Queue(now+2000,new End());
    public override void DamageReceived(SourceActorState source,SourceHit hit,string school,bool reflected,SourceDecimal ap,long now){_received+=hit.HpLoss;var owner=Arena.Actor(_owner.ObjectId);var step=Self.MaxHp*D(".08");if(owner?.Alive==true&&owner.Life==_owner&&owner.Kit is JokerSourceKit joker&&joker.PassiveReady(now)&&_received>=step){_received-=step;joker.Proc(now,_owner.Generation);}}
    public override void DeathCommitted(long now){if(_exploded)return;_exploded=true;var owner=Arena.Actor(_owner.ObjectId);var pos=Self.PositionAt(now);Skill(451411,pos,pos);if(owner?.Kit is JokerSourceKit joker)joker.Area(pos,Self.BaseStat("iAttack"),D("2.7"),_owner.Generation,now);}
    public override void Event(SourceKitEvent value,long now){if(value is End&&Self.Alive)Self.CommitFormHealth(0,now);}
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now){}
}
