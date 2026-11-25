namespace BangBang.Domain;

/// <summary>saitama_actions.py: damage-gated serious mode and a manually released finite charge.</summary>
public sealed class SaitamaSourceKit(SourceActorState self):SourceBatchKit(self)
{
    public override bool BorrowChainPending=>_ready is not null||_dash is not null;
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>{[0]=377100,[1]=377201,[2]=377301,[10]=377401};
    private sealed record Energy(int Generation):SourceKitEvent;
    private sealed record Serious(long End):SourceKitEvent;
    private sealed record Heal(Serious Cast,int Index):SourceKitEvent;
    private sealed record Ready(int Slot,long Begin,MapPoint Destination,SourceDecimal Power):SourceKitEvent;
    private sealed record class Dash(long Previous,long End,SourceDecimal Power):SourceKitEvent{public long Prev=Previous;}
    private Ready? _ready;private Dash? _dash;private Serious? _serious;private int _stacks;private SourceDecimal _received;private long _basicAt,_skillAt;private bool _suppress;
    internal bool BotReady => _ready is not null;
    internal bool BotDash => _dash is not null;
    internal (long Begin, MapPoint Destination)? BotCharge => _ready is { Slot: 2 } r ? (r.Begin, r.Destination) : null;
    public override bool AcceptsOutsideAim(int slot,long now)=>true;
    public override bool CastLocked=>_ready is not null||_dash is not null;
    public override bool WalkingLocked=>_ready is not null;
    public override bool CcImmune(bool slow)=>_serious is not null||_ready?.Slot==2;
    public override SkillStatus Status(int slot,long now)=>new(slot==2&&_ready?.Slot==2?377311:Slots[slot],slot,-1,slot==2&&_ready?.Slot==2?0:Self.Cooldowns[slot],0);
    public override void Spawn(long now){Self.Mp=(int)Self.BaseStat("iMp").TruncateInt64();_stacks=0;_received=0;_serious=null;_dash=null;_ready=null;_basicAt=_skillAt=0;Queue(now+3000,new Energy(Self.Generation));Buffs(now,377101,377102,377103);Cooldown(2,now,true);Arena.Emit(new MpFact(Self.Id,Self.Mp));}
    private void Stack(int count,long now){if(!Self.Alive||_serious is not null||count<=0)return;if(_stacks>0&&!Self.HasBuff(377110+_stacks,now))_stacks=0;foreach(int b in Enumerable.Range(377111,10))Self.RemoveBuff(b,now);_stacks=Math.Min(10,_stacks+count);Self.Buff(377110+_stacks,now);if(_stacks==10){_serious=new(now+3000);Buffs(now,377121,377122,377123,377124,377126,377127,377128);Queue(now+500,new Heal(_serious,1));}}
    public override void DamageDealt(SourceActorState target,bool hpLost,bool basic,long now){if(!hpLost||!Self.Alive||_suppress||Arena.DamageContext is {} life&&life.ObjectId==Self.Id&&life!=Self.Life)return;if(basic)Resource(5,now);long clock=basic?_basicAt:_skillAt;if(now<clock)return;if(basic)_basicAt=now+150;else _skillAt=now+500;if(_serious is not null)Resource(10,now);else Stack(1,now);}
    public override void DamageReceived(SourceActorState source,SourceHit hit,string school,bool reflected,SourceDecimal ap,long now){if(!Self.Alive||hit.HpLoss<=0)return;_received+=hit.HpLoss;var step=Self.MaxHp*D(".05");int count=(int)(_received/step).TruncateInt64();_received-=count*step;Stack(count,now);}
    private void Clear(long now){Remove(now,377321,377322,377323,377324,377325);Cooldown(2,now,true);Self.SyncSpeed(now);}
    public override void Interrupt(long now){if(Self.Alive&&_ready?.Slot==2)return;if(_ready is {} c){Arena.Emit(new InterruptFact(Self.Id,Slots[c.Slot]));_ready=null;Clear(now);}if(_dash is not null){_dash=null;Self.Position=Self.PositionAt(now);Self.Motion=null;Self.ForcedUntil=now;Self.RemoveBuff(377202,now);}if(!Self.Alive){_serious=null;_stacks=0;_received=0;}Self.SyncSpeed(now);}
    public override void Update(long now){if(_ready is {Slot:not 2} c&&Self.Sealed(c.Slot,now))Interrupt(now);}
    private void Release(Ready c,long now){if(!ReferenceEquals(_ready,c)||!Self.Alive)return;_ready=null;double fraction=Math.Clamp((now-c.Begin)/3000.0,0,1);double radius=240+360*fraction;var power=c.Power*D("1.58")*(1+D(fraction.ToString("R",System.Globalization.CultureInfo.InvariantCulture)));var start=Self.PositionAt(now);Clear(now);Arena.Emit(new InterruptFact(Self.Id,377301));Skill(377301,start,c.Destination);foreach(var t in Enemies().Where(t=>SourceMeleeRules.InCone(t.PositionAt(now),start,c.Destination,radius,60))){Self.Damage(t,power,now);var origin=t.StopPosition(now);var direction=new MapPoint(c.Destination.X-start.X,c.Destination.Y-start.Y);PushWall(t,SourceMeleeRules.Aimed(origin,new(origin.X+direction.X,origin.Y+direction.Y),360,true),960,377303,now);}}
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is Energy en){if(Self.Alive&&Self.Generation==en.Generation){Queue(now+3000,en);Resource(10,now);}return;}
        if(value is Heal h){if(!ReferenceEquals(_serious,h.Cast)||!Self.Alive)return;Self.RestoreHp((Self.MaxHp-Self.Hp)*D(".05"),now);if(h.Index<6)Queue(now+500,h with{Index=h.Index+1});else{_serious=null;_stacks=0;foreach(int b in Enumerable.Range(377111,19))Self.RemoveBuff(b,now);Self.Buff(377141,now);}return;}
        if(value is WallPush w){if(FinishWall(w,now,out var t)&&w.HitWall){_suppress=Self.Generation!=w.Generation;try{Self.Damage(t,(t.MaxHp-t.Hp)*D(".5"),now);}finally{_suppress=false;}Self.Buff(377332,now,t);}return;}
        if(value is Ready c){if(c.Slot==2){Release(c,now);return;}if(!ReferenceEquals(_ready,c)||!Self.Alive)return;_ready=null;Self.SyncSpeed(now);var start=Self.PositionAt(now);if(c.Slot==1){Move(Self,start,SourceMeleeRules.Aimed(start,c.Destination,480,true),960,now,3);_dash=new(now,Self.ForcedUntil,c.Power);Self.Buff(377202,now,duration:(int)(Self.ForcedUntil-now));Queue(now+Math.Min(20,Self.ForcedUntil-now),_dash);return;}
            Skill(377401,start,c.Destination);int count=0;foreach(var t in Enemies().Where(t=>SourceMeleeRules.InCone(t.PositionAt(now),start,c.Destination,360,60))){if(Self.Damage(t,c.Power*D("1.75"),now))count++;Self.Buff(377403,now,t);if(t.Alive&&!ImmuneCc(t,now)){var origin=SourceMeleeRules.PrepareDisplacement(t,now).Position;Move(t,origin,SourceMeleeRules.Aimed(origin,SourceMeleeRules.Aimed(start,c.Destination,360),120),720,now,1);}}Stack(Math.Max(0,count-1),now);return;}
        if(value is not Dash d||!ReferenceEquals(_dash,d)||!Self.Alive)return;var begin=Self.PositionAt(d.Prev);var end=Self.PositionAt(now);var contacts=Enemies(false).Select(t=>(T:t,H:SourceProjectileRules.ActorContact(begin,end,t.ProjectileView(d.Prev,now),36))).Where(x=>x.H.HasValue).OrderBy(x=>x.H).ThenBy(x=>x.T.Id).ToArray();bool done=Self.Motion is not {} m||now>=m.End||now>=d.End;
        if(contacts.Length>0){var p=SourceGeometry.PointAt(begin,end,contacts[0].H!.Value);var impact=new MapPoint(Math.Round(p.X,MidpointRounding.ToEven),Math.Round(p.Y,MidpointRounding.ToEven));Self.StopAt(Self.StopPosition(now,impact),now);Self.ForcedUntil=now;done=true;Skill(377211,impact,impact);foreach(var t in Enemies().Where(t=>SourceBattleMap.Distance(impact,t.PositionAt(now))<=144)){Self.Damage(t,d.Power*D("2.25"),now);Self.Buff(377212,now,t);}}
        if(done){_dash=null;Self.RemoveBuff(377202,now);}else{d.Prev=now;Queue(Math.Min(now+20,d.End),d);}
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(slot==2&&_ready is {Slot:2} charging&&Self.Alive){Release(charging,now);return;}int cost=slot switch{1=>15,2=>60,10=>25,_=>0};if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||Self.Mp<cost||start==dest)return;Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1=>6000,2=>15000,_=>8000},slot);Resource(-cost,now);Cooldown(slot,now);var power=Self.Stat("iAttack",now);if(slot==0){Arena.Shoot(Self,skill,start,dest,power,"physical",basic:true);return;}
        Stop(now,start);_ready=new(slot,now,dest,power);if(slot==2){Buffs(now,377321,377322,377323,377324,377325);Cooldown(2,now,true);}Queue(now+(slot==1?100:slot==2?3000:300),_ready);Skill(skill,start,dest,1);Self.SyncSpeed(now);
    }
}
