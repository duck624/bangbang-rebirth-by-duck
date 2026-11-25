namespace BangBang.Domain;

/// <summary>sniper_actions.py: stationary aim, persistent owner-camp mines and three finite special shots.</summary>
public sealed class SniperSourceKit(SourceActorState self):SourceBatchKit(self)
{
    public override bool BorrowChainPending=>_ready is not null;
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>{[0]=376100,[1]=376201,[2]=376301,[10]=376401};
    private static readonly int[] Shots=[376310,376320,376330];
    private sealed record Ready(int Slot,int Skill,MapPoint Start,MapPoint Destination,SourceDecimal Power):SourceKitEvent;
    private sealed record Special:SourceKitEvent{public int Index;}
    private sealed record class Trap(uint Id,MapPoint Position,SourceDecimal Power,int Generation,long Previous,long End):SourceKitEvent{public uint Object=Id;public long Prev=Previous,Until=End;public bool Triggered;}
    private Ready? _ready;private Special? _special;private readonly Dictionary<uint,Trap> _traps=[];private readonly Dictionary<uint,bool> _aimed=[];private long _begin,_next,_combat;private MapPoint _pos;private int _count;
    internal bool BotReady => _ready is not null;
    internal bool BotSpecial => _special is not null;
    internal IReadOnlyList<MapPoint> BotTrapPositions => _traps.Values.Select(t => t.Position).ToArray();
    public override bool AcceptsOutsideAim(int slot,long now)=>true;
    public override bool CastLocked=>_ready is not null;
    public override bool WalkingLocked=>CastLocked;
    public override SkillStatus Status(int slot,long now)=>new(slot==0?_special is {} sp?Shots[sp.Index]:Self.HasBuff(376142,now)?376151:376100:Slots[slot],slot,-1,slot==2&&_special is not null?0:Self.Cooldowns[slot],0);
    private void Visibility(long now)=>Self.Hidden=Self.HasBuff(376111,now)&&!Arena.Controls.Types(Self.ControlState(),now).Contains(32);
    private void Conceal(long now){if(!Self.HasBuff(376111,now))Buffs(now,376111,376112);Visibility(now);}
    private void Activity(long now){_combat=now+2000;Remove(now,376111,376112);Self.Buff(376121,now);Visibility(now);}
    private void ResetAim(long now){bool changed=Self.HasBuff(376142,now);_begin=now;_next=now+2000;_pos=Self.PositionAt(now);_count=0;Remove(now,376142,376141);if(changed)Cooldown(0,now,true);}
    public override void Spawn(long now){_ready=null;_special=null;_begin=now;_next=now+2000;_pos=Self.Position;_count=0;_combat=0;foreach(int b in Enumerable.Range(376101,7))Self.Buff(b,now);Conceal(now);Cooldown(0,now,true);}
    public override void DamageReceived(SourceActorState source,SourceHit hit,string school,bool reflected,SourceDecimal ap,long now){if(Self.Alive&&hit.HpLoss>0)Activity(now);}
    internal override void BorrowUpdate(long now)=>Self.SyncSpeed(now);
    public override void Update(long now){if(!Self.Alive)return;var pos=Self.PositionAt(now);if(pos!=_pos||Self.Motion is {} m&&now<m.End)ResetAim(now);else{if(now>=_begin+1500&&_special is null&&!Self.HasBuff(376142,now)){Self.Buff(376142,now);Cooldown(0,now,true);}if(now>=_next){int count=1+(int)((now-_next)/500);_next+=500*count;_count=Math.Min(10,_count+count);Self.Buff(376141,now,stacks:_count);}}
        if(_special is not null||now<_combat){if(Self.HasBuff(376111,now))Remove(now,376111,376112);}else Conceal(now);Visibility(now);
        if(_ready is {} c){int mask=c.Slot==0?1:8;foreach(var b in Self.Buffs.Active(now)){if(b.Template is 376305 or 376313)continue;var row=Arena.Data.Row("BuffTemplate_table",("nBuffId",b.Template));int effect=row.Int("nEffectType"),bits=row.Int("fEffectValB");if((effect==66||effect==35&&c.Slot!=0)&&(bits==0||(bits&mask)!=0)){Interrupt(now);break;}}}foreach(uint id in _aimed.Keys.Where(id=>!Arena.HasFlight(id)).ToArray())_aimed.Remove(id);}
    private void End(long now){if(_special is null)return;_special=null;Self.Cooldowns[2]=now+Self.SkillCooldown(15000,2);Remove(now,376301,376302,376303,376304,376305,376306);Cooldown(0,now,true);Cooldown(2,now);}
    public override void Interrupt(long now){if(_ready is {} c){Arena.Emit(new InterruptFact(Self.Id,c.Skill));_ready=null;}if(!Self.Alive){End(now);Self.Hidden=false;}Self.SyncSpeed(now);}
    private bool Impact(SourceActorState target,SourceDecimal raw,SourceDecimal power,long now){bool marked=target.HasBuff(376410,now)&&target.Buffs.LastCaster(376410)==Self.Id;bool lost=Self.Damage(target,raw,now);if(marked){target.RemoveBuff(376410,now);lost|=Self.Damage(target,power,now,"true");Self.Buff(376412,now,target);}Self.Buff(376410,now,target);return lost;}
    public override void Hit(SourceFlight f,SourceActorState target,long now){bool current=Self.Alive&&Self.Life==f.SourceLife;int template=f.Path.Template;if(f.Basic){bool lost=Self.Damage(target,f.Raw,now,basic:true,attackKey:f.AttackKey);if(template==376151){Self.Buff(376321,now,target);if(lost&&current){Self.Cooldowns[2]=now+(long)Math.Round(Math.Max(0,Self.Cooldowns[2]-now)*.85,MidpointRounding.ToEven);Cooldown(2,now);}}return;}
        if(template==376201){var start=target.StopPosition(now);var dest=SourceMeleeRules.Aimed(start,new(start.X+f.Path.Destination.X-f.Path.Start.X,start.Y+f.Path.Destination.Y-f.Path.Start.Y),240,true);PushWall(target,dest,720,376202,now);bool lost=Impact(target,f.Raw,f.Power,now);if(lost&&current&&!_aimed.GetValueOrDefault(f.Id))Self.Buff(376203,now);return;}
        var targets=template==376310?new[]{target}:Enemies().Where(t=>SourceBattleMap.Distance(t.PositionAt(now),target.PositionAt(now))<=120).ToArray();foreach(var t in targets){Impact(t,f.Raw,f.Power,now);foreach(int b in template==376310?new[]{376311,376312,376421}:new[]{376321,376421})Self.Buff(b,now,t);}}
    public override void ClearHiddenTraps(MapPoint pos,double radius){foreach(var c in _traps.Values.Where(t=>!t.Triggered&&SourceBattleMap.Distance(pos,t.Position)<=radius).ToArray()){_traps.Remove(c.Object);Arena.RemoveObject(c.Object);}}
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is WallPush w){if(FinishWall(w,now,out var t)&&w.HitWall)Self.Buff(376210,now,t);return;}if(value is Special s){if(ReferenceEquals(_special,s))End(now);return;}
        if(value is Ready c){if(!ReferenceEquals(_ready,c)||!Self.Alive)return;_ready=null;Self.SyncSpeed(now);if(c.Slot==10){uint id=Arena.AddObject(Self,376401,c.Start,alliesOnly:true);var trap=new Trap(id,c.Start,c.Power,Self.Generation,now,now+15000);_traps[id]=trap;Queue(now+20,trap);return;}
            var start=Self.PositionAt(now);if(c.Skill==376330){var end=SourceMeleeRules.Aimed(start,c.Destination,960,true);var wall=SourceGeometry.RectangleContact(start,end,Arena.WaterRectangles(now),0);if(wall.HasValue)end=SourceGeometry.PointAt(start,end,Math.Max(0,wall.Value-.0001));Skill(c.Skill,start,end);foreach(var t in Enemies().Where(t=>SourceMeleeRules.InStrip(t.PositionAt(now),start,end,SourceBattleMap.Distance(start,end),48))){Impact(t,c.Power*D("3.5"),c.Power,now);Self.Buff(376312,now,t);Self.Buff(376421,now,t);}}
            else Arena.Shoot(Self,c.Skill,start,c.Destination,c.Power*(c.Skill==376310?D("2.5"):3),"physical",power:c.Power,throughWalls:true);return;}
        if(value is not Trap tr||!_traps.TryGetValue(tr.Object,out var held)||!ReferenceEquals(held,tr))return;
        if(tr.Triggered){_traps.Remove(tr.Object);Arena.RemoveObject(tr.Object,true);foreach(var t in Enemies().Where(t=>SourceBattleMap.Distance(tr.Position,t.PositionAt(now))<=120))Impact(t,tr.Power*D("2.05"),tr.Power,now);return;}
        if(now>=tr.Until){_traps.Remove(tr.Object);Arena.RemoveObject(tr.Object);return;}bool trigger=Enemies(false).Any(t=>SourceProjectileRules.ActorContact(tr.Position,tr.Position,t.ProjectileView(tr.Prev,now),96)is not null);if(trigger){_traps.Remove(tr.Object);Arena.RemoveObject(tr.Object);tr.Object=Arena.AddObject(Self,376402,tr.Position);tr.Until=now+1000;tr.Triggered=true;_traps[tr.Object]=tr;foreach(var t in Enemies().Where(t=>SourceBattleMap.Distance(tr.Position,t.PositionAt(now))<=120))Self.Buff(376404,now,t);Queue(now+1000,tr);}else{tr.Prev=now;Queue(Math.Min(now+20,tr.Until),tr);}
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||slot is 0 or 1&&start==dest)return;Activity(now);var power=Self.Stat("iAttack",now);
        if(slot==0&&_special is {} s){int i=s.Index;skill=Shots[i];Self.Cooldowns[0]=now+1250;_ready=new(0,skill,start,dest,power);Queue(now+(i==2?100:50),_ready);Skill(skill,start,dest,1);Self.Buff(376313,now);Self.RemoveBuff(376301+i,now);if(i==2)End(now);else{s.Index++;Self.Buff(376302+i,now);if(i==1)Queue(now+3000,s);Cooldown(0,now,true);}}
        else if(slot==0){bool aimed=Self.HasBuff(376142,now);Self.Cooldowns[0]=now+Self.FireInterval(now);Arena.Shoot(Self,aimed?376151:376100,start,dest,power*(aimed?2:1),"physical",basic:true);if(aimed){Self.RemoveBuff(376142,now);Self.Buff(376143,now);_begin=now;Cooldown(0,now,true);}}
        else if(slot==1){Self.Cooldowns[1]=now+Self.SkillCooldown(6000,1);bool aimed=Self.HasBuff(376142,now)||_special is not null;var f=Arena.Shoot(Self,376201,start,dest,power*D("1.75"),"physical",power:power,throughWalls:true);if(f is not null)_aimed[f.Id]=aimed;}
        else if(slot==2){if(_special is not null)return;_special=new();Self.RemoveBuff(376142,now);Buffs(now,376301,376304,376305,376306);Cooldown(0,now,true);}
        else{Self.Cooldowns[10]=now+Self.SkillCooldown(8000,10);Self.Position=start;Self.Motion=null;_ready=new(10,376401,start,start,power);Queue(now+100,_ready);Skill(376401,start,start,1);}Cooldown(slot,now);Self.SyncSpeed(now);
    }
}
