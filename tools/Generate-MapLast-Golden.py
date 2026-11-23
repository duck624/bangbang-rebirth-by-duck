"""Seven final PvP maps: actual source classes, explicit static/clock/random tape.
No original DB/server/UI. Survival cases stop at result or exercise source transition with two trophies;
full round reconstruction is separately regression-tested through fresh C# kits and native reducers.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode=True
prefix=Path(__file__).with_name('Generate-MapNext-Golden.py').read_text(encoding='utf-8').split('\ncases=[]')[0]
exec(compile(prefix,'<reviewed NPC/source fixture loader>','exec'),globals())
fast=load('fastfood_map',extra=dict(math=math,TankActions=runtime.TankActions,RoboActions=robo.RoboActions,D=cm.D,rect_contact=cg.rect_contact,scene=cp.scene))
maya=load('maya_map',extra=dict(math=math,struct=struct,RoboActions=robo.RoboActions,D=cm.D,rect_contact=cg.rect_contact,scene=cp.scene,stop_move=cp.stop_move,apply_bonuses=winds.apply_bonuses,notice=winds.notice))
light=load('lightning_map',extra=dict(math=math,struct=struct,TotemObject=totems.TotemObject,D=cm.D,rect_contact=cg.rect_contact,scene=cp.scene))
escort=load('escort_mode',extra=dict(human=bp.human,math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,point_at=cg.point_at,scene=cp.scene,move_event=cp.move_event,stop_move=cp.stop_move,eligible=cows.eligible))
death=load('death_mode',extra=dict(copy=copy,math=math,struct=struct,Fraction=Fraction,D=cm.D,apply_damage=cm.apply_damage,scene=cp.scene,stop_move=cp.stop_move,notice=winds.notice))
city=load('death_city',extra=dict(math=math,struct=struct,D=cm.D,scene=cp.scene,center=death.center,RADIUS=death.RADIUS,ZONE_TEMPLATE=death.ZONE_TEMPLATE,tanks=death.tanks,environment_hit=death.environment_hit,notice=winds.notice))
def world_last(mid,poses):
 clock[0]=1000;a=runtime.BattleArena.__new__(runtime.BattleArena)
 a.state={'room':{'map_id':mid},'battle':{'scene_id':1001}};a.human_states={};a.clock=lambda:clock[0];a.geometry=bm.BattleMap(mid);a.scene_id=1001;a.rng=Tape();a.pk=None;a.serial=a.event_serial=0
 a.active_buffs={};a.objects={};a.pending=[];a.bot_brains={};a.bot_attacks=True;a.tank_test=False;a.actors={}
 for i,camp in ((1,1),(2,2)):
  info=dict(acct_id=30000000+i,name='Map '+str(i),tank_id=10000019,tank_level=6,tank_strength=0,human=True,in_room=True)
  a.actors[i]=runtime.TankActions(a,i,info,camp,tuple(poses[i-1]));a.actors[i]._cooldown=lambda slot:(1578,cp.props(1,slot))
 for d in a.geometry.data['robos']:
  cls=robo.MayaChieftain if mid==1 else robo.RoboActions;ident=a.new_id(5);a.actors[ident]=cls(a,ident,copy.deepcopy(d),d['camp'],tuple(d['position']))
 if mid==17:fast.install(a)
 a.player,a.bot=a.actors[1],a.actors[2];metrics.initialize(a,1000);ready=1000 if mid==19 else 4000;a.pk['intro_until']=ready
 if mid!=19:a.pk['intro_buffs']=[(i,a.new_id(6),a.new_id(6),a.new_id(6))for i in (1,2)]
 if mid==70:escort.install(a)
 objects.install(a)
 if mid==40:portals.install(a)
 if mid==21:light.install(a)
 if mid in (17,21,30,40,70):a.pk['air_drop_due_at']=61000
 if mid==1:maya.install(a)
 if mid in (30,40):death.install(a,1000)
 a.queue(ready if mid!=19 else ready+50,a._map_tick)
 for actor in a.actors.values():a.queue(ready,actor.on_spawn)
 if mid in (1,17,19):a.queue(ready+200,a._pk_tick)
 return a

def snap(a):
 d=snapshot(a);d['finished']=a.pk['finished'];d['winner']=a.pk.get('winner',0);d['round_phase']=a.pk.get('round_phase','');d['stats']={str(k):list(v)for k,v in a.pk['stats'].items()}
 for row in d['actors']:row['maximum']=str(a.actors[row['id']].max_hp)
 if a.geometry.id==70:d['progress']=[escort.progress(x,clock[0])for x in a.actors.values()if x.info.get('bomb_cart')]
 d['objects']=[list(struct.unpack('<IIhhiBiIiH',bytes.fromhex(s)))[:2]for s in a.objects.values()]
 return d
cases=[]
def make(mid,kind):
 poses=[(36,36),(36,36)];a=world_last(mid,poses);actions=[];traces=[]
 def action(now,kind='advance',actor=1,value=None):
  clock[0]=now
  if kind=='transition':a.pk['scores'][1]=2
  a.tick(now);obj=a.actors[actor]
  if kind=='damage':obj.damage(cm.D(value['raw']),now,target=a.actors[value['target']],school=value.get('school','true'),allow_friendly=value.get('friendly',False))
  elif kind=='place':obj.position=tuple(value);obj.motion=None
  elif kind=='buff':obj._buff(value['template'],now,value.get('target',actor),duration=value['duration'])
  elif kind=='escort':obj.position=next(x for x in a.actors.values()if x.info.get('bomb_cart')and x.camp==obj.camp).position_at(now);obj.motion=None
  elif kind=='transition':a.pk['scores'][1]=2;death.transition(a,now)
  actions.append(dict(now=now,kind=kind,actor=actor,value=value));traces.append(snap(a))
 ready=a.pk['intro_until'];action(ready)
 if kind=='robo-combat':
  robot=next(x for x in a.actors.values()if x.info.get('robo')and x.camp==1)
  point=min((p for p in [(robot.spawn[0]+dx,robot.spawn[1]+dy)for dx in range(-288,289,24)for dy in range(-288,289,24)]if 120<math.dist(robot.spawn,p)<300 and a.geometry.can_walk_to(p)and a.geometry.wall_contact(robot.spawn,p)is None),key=lambda p:(math.dist(robot.spawn,p),p))
  action(ready+1,'place',2,list(point))
  for now in range(ready+20,ready+12001,20):action(now)
  assert any(cm.D(next(r for r in t['actors']if r['id']==2)['hp'])<a.actors[2].max_hp for t in traces)
 elif kind in ('patrol','patrol-stun'):
  npc=next(x for x in a.actors.values()if x.info.get('mascot')and x.camp==1)if kind=='patrol-stun' else None
  for now in range(ready+20,ready+12001,20):
   if kind=='patrol-stun' and now==ready+1800:action(now,'buff',2,dict(template=511205,target=npc.id,duration=1000))
   else:action(now)
 elif kind=='mascot-respawn':
  npc=next(x for x in a.actors.values()if x.info.get('mascot')and x.camp==1)
  action(ready+1,'damage',2,dict(target=npc.id,raw='100000'));action(ready+30000);action(ready+30001);action(ready+40001)
  assert npc.alive and npc.generation==1 and npc.has_buff(249,clock[0])
 elif kind=='heal':
  npc=next(x for x in a.actors.values()if x.info.get('mascot')and x.camp==1)
  point=min((p for p in [(npc.spawn[0]+dx,npc.spawn[1]+dy)for dx in range(-180,181,24)for dy in range(-180,181,24)]if a.geometry.can_walk_to(p)and a.geometry.wall_contact(npc.spawn,p)is None),key=lambda p:(math.dist(npc.spawn,p),p))
  action(ready+1,'place',1,list(point));action(ready+2,'damage',2,dict(target=1,raw='1500'))
  # Source patrol can move: follow its visible pose immediately before healing clock.
  action(ready+9900);action(ready+9901,'place',1,list(npc.position_at(clock[0])));action(ready+10000)
  assert a.actors[1].hp>a.actors[1].max_hp-1500
 elif kind=='chief':
  chief=next(x for x in a.actors.values()if x.info.get('chieftain')and x.camp!=a.pk['maya_quest']['hunter']);hunter=3-chief.camp
  action(ready+1,'damage',hunter,dict(target=chief.id,raw='100000'))
  action(ready+30001);action(ready+30002,'damage',hunter,dict(target=chief.id,raw='100000'))
  assert a.pk['maya_quest']['finished'] and a.pk['scores'][hunter]==5
 elif kind in ('nest','nest-hit'):
  box=next(x for x in a.actors.values()if getattr(x,'spider_nest',None));
  for i in range(4):action(ready+i+1,'damage',1,dict(target=box.id,raw='100000'))
  action(ready+5);assert any(x.alive for x in a.actors.values()if x.info.get('map_spider'))
  if kind=='nest-hit':
   spider=next(x for x in a.actors.values()if x.info.get('map_spider')and x.alive);action(ready+6,'place',1,list(spider.position_at(clock[0])))
  for now in range(ready+20,ready+4001,20):action(now)
  if kind=='nest-hit':assert a.actors[1].hp<a.actors[1].max_hp and sum(a.pk['scores'].values())==0
 elif kind=='quest-timeout':action(ready+90000);assert a.pk['maya_quest']['finished']
 elif kind=='energy':
  tower=next(x for x in a.actors.values()if x.info.get('energy_tower')and x.camp==1)
  for x in list(a.actors.values()):
   if x.info.get('energy_barrier'):
    for i in range(4):action(clock[0]+1,'damage',1,dict(target=x.id,raw='100000'))
  action(clock[0]+1,'place',1,list(tower.spawn));action(clock[0]+50);action(clock[0]+200)
  assert a.actors[1].has_buff(10001321,clock[0])
 elif kind in ('electric','electric-stealth'):
  tower=next(x for x in a.actors.values()if x.info.get('electric_tower')and x.camp==2)
  point=min((p for p in [(tower.spawn[0]+dx,tower.spawn[1]+dy)for dx in range(-432,433,24)for dy in range(-432,433,24)]if 120<math.dist(tower.spawn,p)<400 and a.geometry.can_walk_to(p)and a.geometry.wall_contact(tower.spawn,p)is None),key=lambda p:(math.dist(tower.spawn,p),p))
  action(ready+1,'place',1,list(point))
  for now in range(ready+20,ready+6001,20):
   if kind=='electric-stealth' and now==ready+220:action(now,'buff',1,dict(template=358902,duration=10000))
   else:action(now)
  if kind=='electric':assert a.actors[1].hp<a.actors[1].max_hp
  else:assert a.actors[1].hp==a.actors[1].max_hp
 elif kind in ('cart-contest','cart-kill','cart-finish'):
  cart=next(x for x in a.actors.values()if x.info.get('bomb_cart')and x.camp==1);action(ready+1,'escort',1);action(ready+50)
  if kind=='cart-contest':
   action(ready+51,'place',2,list(cart.position_at(clock[0])));action(ready+100);action(ready+101,'damage',2,dict(target=cart.id,raw='1000',school='physical'));action(ready+102,'place',1,[36,36]);action(ready+103,'damage',2,dict(target=cart.id,raw='1000',school='physical'));action(ready+150)
  elif kind=='cart-kill':
   action(ready+51,'damage',2,dict(target=cart.id,raw='100000'));action(ready+10050);action(ready+10051)
  else:
   for now in range(ready+100,ready+180001,100):
    action(now,'escort',1)
    if a.pk['finished']:break
   assert a.pk['finished']
 elif kind=='vent-hit':
  action(ready+30000);v=a.pk['vents'][0];action(ready+30001,'place',1,list(v['pos']))
  for now in range(ready+30020,ready+37101,20):action(now)
  assert a.actors[1].hp<a.actors[1].max_hp
 elif kind.startswith('survival'):
  c=death.center(a)
  if kind=='survival-kill':
   action(ready+1,'damage',1,dict(target=2,raw='100000'));action(ready+2);assert a.pk['round_phase']=='result'
  else:
   action(ready+1,'place',1,list(c));action(ready+1,'place',2,[36,36])
   for now in range(ready+50,ready+110001,50):
    action(now)
    if a.pk['round_phase']=='result':break
   assert a.pk['round_phase']=='result'
 else:raise AssertionError(kind)
 cases.append(dict(name=str(mid)+'-'+kind,map=mid,positions=poses,setup=locals().get('setup',[]),actions=actions,traces=traces))
make(19,'patrol');make(19,'robo-combat');make(17,'patrol');make(17,'patrol-stun');make(17,'mascot-respawn');make(17,'heal');make(1,'chief');make(1,'nest');make(1,'nest-hit');make(1,'quest-timeout');make(21,'energy');make(21,'electric');make(21,'electric-stealth');make(40,'vent-hit')
for k in ('cart-contest','cart-kill','cart-finish'):make(70,k)
for mid in (30,40):
 for k in ('survival-kill','survival-hazard'):make(mid,k)
names=('battle_runtime','pk_rules','map_objects','robo_actions','fastfood_map','maya_map','lightning_map','totem_objectives','escort_mode','cow_objectives','death_mode','death_city','bot_ai','map_portals','combat_geometry','combat_math')
report=dict(scope=__doc__,source_sha256={n:hashlib.sha256((src/(n+'.py')).read_bytes()).hexdigest()for n in names},cases=cases)
(root/'tests/fixtures/map-last-source.json').write_text(json.dumps(report,separators=(',',':')),encoding='utf-8')
print('PASS last PvP source fixture',len(cases),'cases',sum(len(c['traces'])for c in cases),'states')
