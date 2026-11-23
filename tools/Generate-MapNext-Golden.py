"""Six more PvP maps: execute original pure Python classes with explicit clock/static tables.
No DB, server, UI, user account or third-party binaries. NPC AI uses actual source functions.
The deterministic tape supplies random/choice/randint/gauss; it is not a claim of seeded-MT parity.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode=True
prefix=Path(__file__).with_name('Generate-MapCombat-Golden.py').read_text(encoding='utf-8').split('cases=[]')[0]
exec(compile(prefix,'<reviewed map fixture loader>','exec'),globals())
from collections import deque,OrderedDict
levels=load('battle_levels',extra=dict(human=bp.human,private=bp.private,math=math,struct=struct,lru_cache=lru_cache,table_row=table_row,tank_stats=tank_stats,D=cm.D,database_path=lambda:'static-fixture'))
robo=load('robo_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,scene=cp.scene))
base=load('base_mode',extra=dict(math=math,struct=struct,RoboActions=robo.RoboActions,D=cm.D,actor_contact=cg.actor_contact,point_at=cg.point_at,rect_contact=cg.rect_contact,scene=cp.scene))
winds=load('quicksand_map',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,scene=cp.scene,move_event=cp.move_event))
portals=load('map_portals',extra=dict(math=math,struct=struct,rect_contact=cg.rect_contact,scene=cp.scene,stop_move=cp.stop_move))
obstacles=load('bot_obstacles',functions={'note_blockage'},extra=dict(math=math,rect_contact=cg.rect_contact))
policy=load('bot_policy')
stub('military_rank',cooldown_rate=lambda actor:cm.D(0))
original_crystal_stub=modules['crystal_combat']
build_cd=load('crystal_combat',functions={'cooldown'},extra=dict(D=cm.D,bonus=lambda actor,attrs:cm.D('-.1')))
modules['crystal_combat']=original_crystal_stub
empty=types.SimpleNamespace(TANKS=set(),PEA=10000033)
extras=dict(heapq=heapq,math=math,struct=struct,Counter=Counter,deque=deque,lru_cache=lru_cache,DIRECTIONS=runtime.DIRECTIONS,point_at=cg.point_at,rect_contact=cg.rect_contact,scene=cp.scene,human=bp.human,private=bp.private,bot_obstacles=obstacles)
for i in range(1,21):extras['bot_ai'+str(i).zfill(2)]=empty
bot=load('bot_ai',extra=extras)
# NPCs always use legacy policy; human tank AI remains excluded by original tick's human guard.
class Tape:
 def __init__(self):self.g=None
 def random(self):return .9
 def choice(self,seq):return seq[min(len(seq)-1,int(self.random()*len(seq)))]
 def randint(self,a,b):return a+min(b-a,int(self.random()*(b-a+1)))
 def uniform(self,a,b):return a+(b-a)*self.random()
 def gauss(self,mu,sigma):
  if self.g is None:
   angle=self.random()*math.tau;r=math.sqrt(-2*math.log(1-self.random()));z=math.cos(angle)*r;self.g=math.sin(angle)*r
  else:z=self.g;self.g=None
  return mu+z*sigma

def world_next(mid,poses):
 clock[0]=1000;a=runtime.BattleArena.__new__(runtime.BattleArena)
 a.state={'room':{'map_id':mid},'battle':{'scene_id':1001}};a.human_states={};a.clock=lambda:clock[0];a.geometry=bm.BattleMap(mid);a.scene_id=1001;a.rng=Tape();a.pk=None;a.serial=a.event_serial=0
 a.active_buffs={};a.objects={};a.pending=[];a.bot_brains={};a.bot_attacks=True;a.tank_test=False;a.actors={}
 for i,camp in ((1,1),(2,2)):
  info=dict(acct_id=30000000+i,name='Map '+str(i),tank_id=10000019,tank_level=6,tank_strength=0,human=True,in_room=True)
  a.actors[i]=runtime.TankActions(a,i,info,camp,tuple(poses[i-1]));a.actors[i]._cooldown=lambda slot:(1578,cp.props(1,slot))
 for d in a.geometry.data['robos']:
  ident=a.new_id(5);a.actors[ident]=robo.RoboActions(a,ident,copy.deepcopy(d),d['camp'],tuple(d['position']))
 a.player,a.bot=a.actors[1],a.actors[2];metrics.initialize(a,1000)
 if mid in (12,14,50,169):base.install(a)
 a.pk['intro_until']=4000;a.pk['intro_buffs']=[(i,a.new_id(6),a.new_id(6),a.new_id(6))for i in (1,2)]
 if mid==170:flags.install(a)
 objects.install(a)
 if mid==35:portals.install(a)
 if mid==170:winds.install(a)
 if mid in (12,14,50,169,35):a.pk['air_drop_due_at']=61000
 a.queue(4000,a._map_tick)
 for actor in a.actors.values():a.queue(4000,actor.on_spawn)
 if a.geometry.data['robos']or a.geometry.data.get('base_waves'):a.queue(4200,a._pk_tick)
 return a

def snapshot_next(a):
 trace=snapshot(a)
 # Keep all exact state, but do not duplicate empty scalar defaults of every static prop.
 trace['actors']=[dict(row,level=a.actors[row['id']].info.get('battle_level',1),exp=a.actors[row['id']].info.get('battle_exp',0),maximum=str(a.actors[row['id']].max_hp),attack=str(a.actors[row['id']].stats['iAttack']),cooldowns=dict(a.actors[row['id']].cooldowns))for row in trace['actors']]
 trace['cooldown_samples']=[levels.cooldown(a.actors[1],8000,0),levels.cooldown(a.actors[1],8000,1),levels.cooldown(a.actors[1],8000),build_cd.cooldown(a.actors[1],8000,1)]
 trace['finished']=a.pk['finished'];trace['winner']=a.pk.get('winner',0)
 return trace
cases=[]
def make(mid,kind):
 poses=[(36,36),(36,36)];a=world_next(mid,poses);actions=[];traces=[]
 def action(now,kind='advance',actor=1,value=None):
  clock[0]=now;a.tick(now);obj=a.actors[actor]
  if kind=='damage':obj.damage(cm.D(value['raw']),now,target=a.actors[value['target']],school='true',allow_friendly=True)
  elif kind=='place':obj.position=tuple(value);obj.motion=None
  elif kind=='grant':levels.grant(obj,value,now)
  elif kind=='cast':obj.cast(value['slot'],obj.position_at(now),tuple(value['dest']),value['target'],now)
  elif kind=='followwind':obj.position=next(x for x in a.actors.values()if x.info.get('tornado')).position_at(now);obj.motion=None
  elif kind=='buff':obj._buff(value['template'],now,value.get('target',actor),duration=value['duration'])
  actions.append(dict(now=now,kind=kind,actor=actor,value=value));traces.append(snapshot_next(a))
 action(4000)
 if kind=='structures':
  buildings=[x for x in a.actors.values()if x.info.get('map_turret')or x.info.get('base')]
  locked=next(x for x in buildings if x.camp==2 and x.turret_locked())
  action(4001,'damage',1,dict(target=locked.id,raw='1000000'))
  for x in buildings:
   if x.camp==2 and not x.info.get('base'):
    for t in range(4):action(clock[0]+1,'damage',1,dict(target=x.id,raw='1000000'))
  action(clock[0]+1,'grant',1,20000)
  action(clock[0]+1,'damage',2,dict(target=1,raw='1000000'))
  action(clock[0]+5000)
  action(clock[0]+1,'damage',1,dict(target=next(x.id for x in buildings if x.camp==2 and x.info.get('base')),raw='1000000'))
  assert a.pk['finished'] and a.pk['winner']==1
 elif kind=='deadline':
  # Direct source deadline, with all humans deliberately away from public objectives.
  action(a.pk['end'])
 elif kind=='levels':
  for i in range(1,31):action(4000+i,'grant',1,150)
 elif kind=='wave-shot':
  action(11000)
  robot=next(x for x in a.actors.values()if x.info.get('base_robot')and x.camp==2)
  candidates=[(robot.spawn[0]+x,robot.spawn[1]+y)for x in range(-600,601,24)for y in range(-600,601,24)]
  point=min((p for p in candidates if 180<math.dist(robot.spawn,p)<250 and a.geometry.can_walk_to(p)and a.geometry.wall_contact(robot.spawn,p)is None),key=lambda p:(math.dist(robot.spawn,p),p))
  action(11001,'place',1,list(point));hp=a.actors[1].hp
  action(11002,'cast',robot.id,dict(slot=0,dest=list(point),target=1))
  for now in range(11020,12501,20):action(now)
  assert a.actors[1].hp<hp
 elif kind=='wave':
  for now in range(4020,24001,20):action(now)
  assert any(x.info.get('base_robot')for x in a.actors.values())
 elif kind=='patrol':
  for now in range(4020,20001,20):action(now)
  assert any(x.position_at(clock[0])!=x.spawn for x in a.actors.values()if x.info.get('robo'))
 elif kind=='robo-combat':
  robot=next(x for x in a.actors.values()if x.info.get('robo')and x.camp==2)
  candidates=[(robot.spawn[0]+x,robot.spawn[1]+y)for x in range(-360,361,24)for y in range(-360,361,24)]
  point=min((p for p in candidates if 120<math.dist(robot.spawn,p)<350 and a.geometry.can_walk_to(p)and a.geometry.wall_contact(robot.spawn,p)is None),key=lambda p:(math.dist(robot.spawn,p),p))
  action(4001,'place',1,list(point))
  for now in range(4020,16001,20):action(now)
  assert a.actors[1].hp<a.actors[1].max_hp
 elif kind=='wind':
  action(4000,'followwind')
  for now in range(4050,9001,50):action(now,'followwind')
  action(9001,'buff',1,dict(template=359301,duration=1000))
  for now in range(9050,12001,50):action(now,'followwind')
  assert a.actors[1].hp==a.actors[1].max_hp
  assert any(any(b['template']==10400196 for b in t['actors'][0]['buffs'])for t in traces)
 elif kind=='wind-spawns':
  for now in [60500,61000,120500,121000,180500,181000]:action(now)
 cases.append(dict(name=str(mid)+'-'+kind,map=mid,positions=poses,actions=actions,traces=traces))
for mid in (12,14,50,169):make(mid,'structures')
make(12,'levels');make(50,'wave-shot');make(50,'wave');make(35,'patrol');make(35,'robo-combat');make(170,'wind');make(170,'wind-spawns')
for mid in (12,14,169):make(mid,'deadline')
names=('battle_runtime','pk_rules','map_objects','base_mode','battle_levels','bot_ai','bot_policy','robo_actions','quicksand_map','map_portals','combat_geometry','combat_math','crystal_combat')
report=dict(scope='Actual pure Python source with explicit random tape and clock; no database/human AI/browser pixel or commercial-server parity',source_sha256={n:hashlib.sha256((src/(n+'.py')).read_bytes()).hexdigest()for n in names},cases=cases)
(root/'tests/fixtures/map-next-source.json').write_text(json.dumps(report,separators=(',',':')),encoding='utf-8')
print('PASS next six PvP source fixture',len(cases),'cases',sum(len(c['traces'])for c in cases),'states')
