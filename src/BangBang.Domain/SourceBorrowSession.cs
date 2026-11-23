namespace BangBang.Domain;

internal enum SourceBorrowOperation{Cast,Event,Update,Interrupt,Buff,Reaction,Reply,Aim}
/// <summary>A donor E owns its private state and deadlines, while the real Kakashi retains HP, MP, stats and credit.</summary>
internal sealed class SourceBorrowSession
{
 internal KakashiSourceKit Host {get;}
 internal SourceBattleKit Kit {get;}
 internal int TankId {get;}
 internal int Generation {get;}
 internal int Serial {get;}
 internal int BaseSkill {get;}
 internal bool Used {get;private set;}
 internal long UsedAt {get;private set;}
 private SourceDecimal _pen;private SourceDecimal? _boundPen,_boundMultiplier;
 internal SourceDecimal Pen=>_boundPen??_pen;
 private SourceDecimal _multiplier=1;
 internal SourceDecimal Multiplier=>_boundMultiplier??_multiplier;
 internal void RunBound(Action action,long now,SourceDecimal pen,SourceDecimal multiplier){var p=_boundPen;var m=_boundMultiplier;_boundPen=pen;_boundMultiplier=multiplier;try{Run(action,now);}finally{_boundPen=p;_boundMultiplier=m;}}
 internal List<BattleFactEnvelope> CooldownFacts {get;}=[];
 internal HashSet<ActorLife> PassiveHits {get;}=[];
 internal bool InfoHidden {get;private set;}
 internal bool InfoImmune {get;private set;}
 private readonly SourceActorState _actor;private readonly Dictionary<int,long> _bank=new(){[0]=0,[1]=0,[2]=0,[10]=0};
 internal SourceBorrowSession(KakashiSourceKit host,SourceActorState actor,int tank,int serial)
 {Host=host;_actor=actor;TankId=tank;Serial=serial;Generation=actor.Generation;var bank=actor.Cooldowns;actor.Cooldowns=_bank;try{Kit=SourceKitRegistry.CreateExecutor(actor,tank);}finally{actor.Cooldowns=bank;}InfoHidden=actor.Hidden;InfoImmune=actor.Immune;BaseSkill=Status(1,actor.Arena.Now).Skill;}
 internal T Query<T>(Func<T> read){var context=_actor.BorrowExecution;var bank=_actor.Cooldowns;bool hidden=_actor.Hidden,immune=_actor.Immune;_actor.BorrowExecution=this;_actor.Cooldowns=_bank;_actor.Hidden=InfoHidden;_actor.Immune=InfoImmune;try{return read();}finally{_actor.BorrowExecution=context;_actor.Cooldowns=bank;_actor.Hidden=hidden;_actor.Immune=immune;}}
 internal bool SuppressBuff(int template)=>TankId==10000072&&template is 346131 or 346132;
 internal SkillStatus Status(int slot,long now){var previous=_actor.Cooldowns;_actor.Cooldowns=_bank;try{return Kit.Status(slot,now);}finally{_actor.Cooldowns=previous;}}
 internal void Run(Action action,long now,SourceBorrowOperation operation=SourceBorrowOperation.Event,int slot=-1)
 {
  if(ReferenceEquals(_actor.BorrowExecution,this)){action();return;}
  bool first=operation==SourceBorrowOperation.Cast&&slot==1&&!Used,refund=operation is not(SourceBorrowOperation.Cast or SourceBorrowOperation.Update or SourceBorrowOperation.Interrupt or SourceBorrowOperation.Buff);
  var hostBank=Host.NativeCooldowns;var before=new Dictionary<int,long>(hostBank);var priorBank=_actor.Cooldowns;var priorContext=_actor.BorrowExecution;
  long gate=_bank[1];var stocks=Kit.StockState();var eStock=stocks.FirstOrDefault(s=>s.Slot==1);
  foreach(int s in new[]{0,2,10})_bank[s]=before[s];if(first)_bank[1]=0;else if(refund)_bank[1]=before[1];
  if(eStock is not null&&(first||refund))Kit.RestoreStocks(stocks.Select(s=>s.Slot==1?s with{NextCharge=first?0:before[1]}:s).ToArray());
  if(operation==SourceBorrowOperation.Cast){_pen=_actor.HasBuff(305201,now)?SourceDecimal.Parse(".25"):0;_multiplier=Host.NativeMultiplier(now);}
  PassiveHits.Clear();int factStart=_actor.Arena.FactCount,cooldownStart=CooldownFacts.Count;_actor.Cooldowns=_bank;_actor.BorrowExecution=this;
  var hidden=_actor.Hidden;var immune=_actor.Immune;_actor.Hidden=InfoHidden;_actor.Immune=InfoImmune;
  try{action();}
  finally{InfoHidden=_actor.Hidden;InfoImmune=_actor.Immune;_actor.Hidden=hidden;_actor.Immune=immune;_actor.BorrowExecution=priorContext;_actor.Cooldowns=priorBank;}
  bool emitted=_actor.Arena.FactCount!=factStart||CooldownFacts.Count!=cooldownStart;
  if(operation==SourceBorrowOperation.Cast&&emitted){if(slot==0)hostBank[0]=_bank[0];if(slot==1){Used=true;UsedAt=now;}}
  if(_actor.Hp>0&&_actor.Generation==Generation)foreach(int s in new[]{1,2,10})
  {
   if(s==1&&(!refund||TankId is not(10000008 or 10000031 or 10000036 or 10000044 or 10000058 or 10000063 or 10000076 or 10000082 or 10000086 or 10000105 or 10000112)))continue;
   long end=s==1&&eStock is not null?Kit.StockState().First(x=>x.Slot==1).NextCharge:_bank[s];
   if(end>=0&&end<before[s]){double scale=s==1?TankId switch{10000031 or 10000058=>1.25,10000086=>10.0/6,10000044=>2,_=>1}:1;hostBank[s]=Math.Max(now,before[s]-(long)Math.Round((before[s]-end)*scale,MidpointRounding.ToEven));}
  }
  if(refund){_bank[1]=gate;if(eStock is not null)Kit.RestoreStocks(Kit.StockState().Select(s=>s.Slot==1?s with{NextCharge=eStock.NextCharge}:s).ToArray());}
  Host.FinishedBorrow(this,now);
  var buffered=CooldownFacts.Skip(cooldownStart).ToArray();CooldownFacts.RemoveRange(cooldownStart,CooldownFacts.Count-cooldownStart);
  foreach(var envelope in buffered)if(envelope.Fact is CooldownFact c)_actor.Arena.Emit(new CooldownFact(_actor.Id,Host.Status(c.Status.Slot,now),c.Changed),envelope.OnlyViewer,envelope.ExcludeViewer);
 }
 internal T Run<T>(Func<T> action,long now,SourceBorrowOperation operation=SourceBorrowOperation.Event){T result=default!;Run(()=>{result=action();},now,operation);return result;}
}
