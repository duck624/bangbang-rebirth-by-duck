namespace BangBang.Domain;

/// <summary>optimus_actions.py: live rage, independent sword areas, finite eight-second melee form.</summary>
public sealed class OptimusSourceKit(SourceActorState self):SourceBatchKit(self)
{
    public override bool BorrowChainPending=>_dash is not null;
    public override IReadOnlyDictionary<int,int> Slots {get;}=new Dictionary<int,int>{[0]=819010,[1]=819021,[2]=819031,[10]=819041};
    private sealed record Rage(int Generation):SourceKitEvent;
    private sealed record Form(long End):SourceKitEvent;
    private sealed record class Sword(uint Id,MapPoint Position,SourceDecimal Power,int Generation,long End):SourceKitEvent{public uint Object=Id;public long Until=End;public bool Landed;}
    private sealed record class Dash(long Previous,SourceDecimal Power):SourceKitEvent{public long Prev=Previous;public HashSet<ActorLife> Hits=[];}
    private Form? _form;private Dash? _dash;private int _swing=819012;private readonly List<Sword> _swords=[];private readonly Dictionary<ActorLife,long> _proc=[];
    internal bool BotForm => _form is not null;
    internal bool BotDash => _dash is not null;
    internal bool BotHasSwords => _swords.Count > 0;
    internal IReadOnlyList<(MapPoint Position, long End, int Generation)> BotSwords => _swords.Select(s => (s.Position, s.Until, s.Generation)).ToArray();
    public override bool AcceptsOutsideAim(int slot,long now)=>slot!=10;
    public override SkillStatus Status(int slot,long now)=>new(slot==0&&_form is not null?_swing:Slots[slot],slot,-1,Self.Cooldowns[slot],0);
    public override int FireInterval(int interval,long now){if(!Self.HasBuff(8190101,now))return interval;var bonus=Arena.Controls.AttributeBonus(Self.ControlState(),new HashSet<int>{10},now,Self.CrystalBonus(10))+D(".5")*Self.Mp/200;return Math.Max(1,(int)(Self.BaseStat("iFireInterv")/SourceDecimal.Max(D(".01"),1+bonus)).RoundEvenInt64());}
    public override int WalkingSpeed(int speed,long now)=>speed+(Self.HasBuff(8190102,now)&&!Arena.Controls.Types(Self.ControlState(),now).Contains(36)?(int)(Self.BaseStat("iSpeed")*D(".5")*Self.Mp/200).RoundEvenInt64():0);
    public override void Resource(int delta,long now){ if(Self.TryBorrowResource(delta,now))return;if(Self.Stasis)return;int old=Self.Mp;Self.Mp=Math.Clamp(Self.Mp+delta,0,200);if(old!=Self.Mp){Arena.Emit(new MpFact(Self.Id,Self.Mp));Self.SyncSpeed(now);}}
    public override void Spawn(long now){Self.Mp=0;_form=null;_dash=null;_swing=819012;_proc.Clear();Queue(now+600,new Rage(Self.Generation));Arena.Emit(new MpFact(Self.Id,0));Cooldown(0,now,true);foreach(int b in Enumerable.Range(8190101,7))Self.Buff(b,now);}
    public override void DamageReceived(SourceActorState s,SourceHit hit,string school,bool reflected,SourceDecimal ap,long now){if(Self.Alive&&hit.HpLoss>0)Resource(5,now);}
    private void Impact(SourceActorState t,SourceDecimal power,long now,bool basic=false,string school="physical",bool current=true)
    {if(Self.BorrowExecution is not null){Self.Damage(t,power,now,school,basic:basic);return;}var before=t.Hp;bool proc=basic&&_proc.GetValueOrDefault(t.Life)<=now;bool lost=Self.Damage(t,power,now,school,basic:basic);if(lost&&current&&Self.Alive)Resource(basic?5:25,now);if(proc&&lost){_proc[t.Life]=now+6000;Self.Damage(t,before*D(".1"),now,"true",basic:true);Self.Buff(8190113,now,t);}}
    public override void Hit(SourceFlight f,SourceActorState t,long now)=>Impact(t,f.Raw,now,true,current:Self.Alive&&Self.Life==f.SourceLife);
    private void End(long now){if(_form is null)return;_form=null;Self.Cooldowns[2]=now+Self.SkillCooldown(25000,2);Remove(now,8190311,8190312,8190315,8190316,8190114,8190115);Self.Buff(8190321,now);Cooldown(0,now,true);Cooldown(2,now);}
    public override void Interrupt(long now){_dash=null;if(!Self.Alive)End(now);}
    private void Area(Sword c,long now){foreach(var t in Arena.Actors.Where(t=>t.Alive&&SourceBattleMap.Distance(c.Position,t.PositionAt(now))<=192).ToArray())Self.Buff(t==Self&&Self.Generation==c.Generation?8190421:t.Camp==Self.Camp?8190422:8190423,now,t,duration:(int)Math.Min(550,c.Until-now));}
    public override void Event(SourceKitEvent value,long now)
    {
        if(value is Rage r){if(Self.Alive&&Self.Generation==r.Generation){Queue(now+600,r);Resource(-5,now);}return;}if(value is Form f){if(ReferenceEquals(_form,f))End(now);return;}
        if(value is Sword c){if(!c.Landed){Arena.RemoveObject(c.Object);c.Object=Arena.AddObject(Self,8190412,c.Position);c.Until=now+2000;c.Landed=true;foreach(var t in Enemies().Where(t=>SourceBattleMap.Distance(c.Position,t.PositionAt(now))<=192))Impact(t,c.Power*D("1.88"),now,current:Self.Alive&&Self.Generation==c.Generation);Area(c,now);Queue(now+500,c);}else if(now>=c.Until){_swords.Remove(c);Arena.RemoveObject(c.Object);}else{Area(c,now);Queue(now+500,c);}return;}
        if(value is not Dash d||!ReferenceEquals(_dash,d)||!Self.Alive)return;var start=Self.PositionAt(d.Prev);var end=Self.PositionAt(now);foreach(var t in Enemies(false)){if(d.Hits.Contains(t.Life)||SourceProjectileRules.ActorContact(start,end,t.ProjectileView(d.Prev,now),36)is null)continue;d.Hits.Add(t.Life);Self.Buff(8190222,now,t);Impact(t,d.Power*D("1.96"),now);}if(Self.Motion is not {} m||now>=m.End)_dash=null;else{d.Prev=now;Queue(Math.Min(now+20,m.End),d);}
    }
    public override void Cast(int slot,MapPoint start,MapPoint dest,int targetId,long now)
    {
        if(!Slots.TryGetValue(slot,out int skill)||Self.Blocked("attack",now)||Self.Sealed(slot,now)||Self.Cooldowns[slot]>now||slot is 0 or 1&&start==dest||slot==2&&(_form is not null||Self.Mp<100)||slot==10&&(!Arena.Map.Inside(dest)||SourceBattleMap.Distance(start,dest)>480))return;var power=Self.Stat("iAttack",now);Self.Cooldowns[slot]=now+Self.SkillCooldown(slot switch{0=>Self.FireInterval(now),1=>6000,2=>0,_=>8000},slot);
        if(slot==0){if(_form is null){Arena.Shoot(Self,skill,start,dest,power,"physical",basic:true);Cooldown(slot,now);return;}Skill(_swing,start,dest);foreach(var t in Enemies().Where(t=>SourceMeleeRules.InCone(t.PositionAt(now),start,dest,216,180))){Impact(t,power,now,true,"true");Self.Buff(8190116,now,t);}_swing=_swing==819012?819013:819012;Cooldown(0,now,true);}
        else if(slot==1){Skill(skill,start,dest);foreach(var t in Enemies().Where(t=>SourceMeleeRules.InStrip(t.PositionAt(now),start,dest,480,72))){Impact(t,power*D("1.46"),now);Self.Buff(8190214,now,t);}Self.Buff(8190215,now);var sword=_swords.Where(s=>s.Until>now&&s.Generation==Self.Generation&&SourceMeleeRules.InStrip(s.Position,start,dest,480,72)).OrderBy(s=>SourceBattleMap.Distance(start,s.Position)).FirstOrDefault();if(sword is not null){Move(Self,start,sword.Position,960,now,3);_dash=new(now,power);Self.Buff(8190221,now,duration:(int)(Self.ForcedUntil-now));Queue(now+Math.Min(20,Self.ForcedUntil-now),_dash);}}
        else if(slot==10){var c=new Sword(Arena.AddObject(Self,8190411,dest),dest,power,Self.Generation,now+2500);_swords.Add(c);Queue(now+500,c);}
        else{Resource(-100,now);_form=new(now+8000);_swing=819012;Skill(skill,start,start,target:Self.Id);foreach(var t in Enemies()){double distance=SourceBattleMap.Distance(start,t.PositionAt(now));if(distance>216)continue;Impact(t,power*(D("3.37")-D("1.685")*D(distance.ToString("R",System.Globalization.CultureInfo.InvariantCulture))/216),now);Self.Buff(8190313,now,t);Self.Buff(8190317,now,t);}Buffs(now,8190311,8190312,8190315,8190316);Cooldown(0,now,true);Queue(now+8000,_form);}Cooldown(slot,now);
    }
}
