"""Actual source map objects/projectiles with isolated static tables and an explicit clock.
No Python server process, database, player save, network, UI or DLL is opened.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode=True
# Reuse only the reviewed pure-source loader, stopping before any kit or trace generation.
loader=Path(__file__).with_name('Generate-Duel-Golden.py').read_text(encoding='utf-8').split('melee=load(')[0]
exec(compile(loader,'<pure source fixture loader>','exec'),globals())
import copy
from fractions import Fraction
pve=load('pve_catalog')
metrics=load('pk_rules',extra=dict(struct=struct,Fraction=Fraction,PVE_MAPS=pve.MAPS,table_row=table_row))
runtime.PVE_MAPS=pve.MAPS
stub('battle_persistence',STATIC=frozenset(('arena','clock','state','stats')))
# This source module explicitly excludes all PvP maps from protected bomb-puzzle rules.
puzzles=load('pve_bomb_puzzles');assert all(i not in puzzles.PUZZLES for i in (9,10,37))
objects=load('map_objects',extra=dict(math=math,struct=struct,deepcopy=copy.deepcopy,TankActions=runtime.TankActions,table_row=table_row,D=cm.D,quantize=cm.quantize,rect_contact=cg.rect_contact,scene=cp.scene))
flags=load('occupy_rules',extra=dict(math=math,struct=struct,human=bp.human,private=bp.private))
totems=load('totem_objectives',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,table_row=table_row,D=cm.D,scene=cp.scene))
cows=load('cow_objectives',extra=dict(human=bp.human,math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,point_at=cg.point_at,scene=cp.scene,move_event=cp.move_event,stop_move=cp.stop_move))
# Map36 bonus application is identity-preserving when no 414/30102 pickup was collected.
quicksand=load('quicksand_map',functions={'apply_bonuses'},extra=dict(D=cm.D,BONUSES=(10400231,10400232,10400233)))
class Tape:
 def random(self):return .9
 def choice(self,seq):return seq[min(len(seq)-1,int(self.random()*len(seq)))]
clock=[1000]
def world(mapid,positions):
 clock[0]=1000;a=runtime.BattleArena.__new__(runtime.BattleArena)
 a.state={'room':{'map_id':mapid},'battle':{'scene_id':1001}};a.human_states={};a.clock=lambda:clock[0]
 a.geometry=bm.BattleMap(mapid);a.scene_id=1001;a.rng=Tape();a.pk=None;a.serial=a.event_serial=0
 a.active_buffs={};a.objects={};a.pending=[];a.bot_brains={};a.bot_attacks=False;a.tank_test=False;a.actors={}
 for i,camp in ((1,1),(2,2)):
  info=dict(acct_id=30000000+i,name='Map '+str(i),tank_id=10000019,tank_level=6,tank_strength=0,human=True,in_room=True)
  a.actors[i]=runtime.TankActions(a,i,info,camp,tuple(positions[i-1]));a.actors[i]._cooldown=lambda slot: (1578,cp.props(1,slot))
 a.player,a.bot=a.actors[1],a.actors[2];metrics.initialize(a,1000);a.pk['intro_until']=1000 if mapid in (18,20)else 4000
 if mapid not in (18,20):a.pk['intro_buffs']=[(i,a.new_id(6),a.new_id(6),a.new_id(6))for i in (1,2)]
 if mapid==18:totems.install(a)
 if mapid in (20,36):cows.install(a)
 objects.install(a)
 if mapid in (7,9,10,37):flags.install(a)
 if mapid in (4,12,14,17,21,30,40,34,35,36,50,70,169):a.pk['air_drop_due_at']=61000
 ready=a.pk['intro_until'];a.queue(ready if ready==4000 else ready+50,a._map_tick)
 for actor in a.actors.values():a.queue(ready,actor.on_spawn)
 return a

def snapshot(a):
 projectiles={}
 for due,order,callback,args in a.pending:
  if not args or args[0]!='flight':continue
  f=args[1][0];projectiles[f['id']]={'id':f['id'],'owner':callback.__self__.id,'template':f['template'],'end':list(f['end']),'speed':f['speed']}
 return dict(now=clock[0],actors=[dict(id=x.id,hp=str(x.hp),generation=x.generation,position=list(x.position_at(clock[0])),buffs=sorted([dict(template=t,caster=x.buff_sources.get(t,0),end=end)for(owner,t),(_,end)in a.active_buffs.items()if owner==x.id and(end<0 or end>clock[0])],key=lambda b:b['template']))for x in a.actors.values()],
  turrets=[dict(id=x.id,hits=x.turret_hits,target=list(x.turret_target)if x.turret_target else None,next=x.turret_next_shot_at,serial=x.turret_shot_serial)for x in a.actors.values()if x.info.get('map_turret')],
  projectiles=sorted(projectiles.values(),key=lambda x:x['id']),scores=[a.pk['scores'][1],a.pk['scores'][2]],stats={str(i):v[:]for i,v in a.pk['stats'].items()},
  flags=[list(struct.unpack_from('<4iI',flags.snapshot(a)[1],2+20*i))for i in range(len(a.pk.get('flags',[])))])
cases=[]
def case(mapid,kind):
 defs=maps[str(mapid)]['npcs']
 turret=next(n for n in defs if int(table_row('NpcTemplate_table.xml',nTemplateId=n['template'])['iType'])==4 and (kind.startswith('fixed')or table_row('NpcTemplate_table.xml',nTemplateId=n['template'])['nPropsId']=='301'))
 target=2 if turret['camp']==1 else 1;other=3-target;direction=1 if turret['x']<maps[str(mapid)]['width']/2 else -1
 near=(turret['x']+direction*(240 if kind.startswith('homing')else 120),turret['y']);far=(turret['x']+direction*900,turret['y'])
 poses=[(36,36),(36,36)];poses[target-1]=near
 a=world(mapid,poses);actions=[];traces=[]
 def action(now,kind='advance',actor=target,value=None):
  clock[0]=now;a.tick(now)
  if kind=='place':a.actors[actor].position=tuple(value);a.actors[actor].motion=None
  elif kind=='stealth':a.actors[actor]._buff(358902,now,duration=2000)
  elif kind=='vanish':a.actors[actor].info.update(untargetable=True,damage_immune=True)
  elif kind=='kill_turret':a.actors[other].damage(cm.D(10000000),now,target=a.actors[(3<<26)|turret['instance']],school='true',allow_friendly=True)
  actions.append(dict(now=now,kind=kind,actor=actor,value=value));traces.append(snapshot(a))
 action(4000)
 for now in range(4020,12001,20):
  if kind=='homing-chase'and now==4040:action(now,'place',value=far)
  elif kind=='homing-stealth'and now==4040:action(now,'stealth')
  elif kind=='homing-vanish'and now==4040:action(now,'vanish')
  elif kind=='homing-owner-dead'and now==4040:action(now,'kill_turret')
  elif kind=='fixed-miss'and now==4040:action(now,'place',value=far)
  elif kind in ('homing-chase','fixed-miss')and now==5200:action(now,'place',value=near)
  else:action(now)
 cases.append(dict(name=str(mapid)+'-'+kind,map=mapid,positions=[list(p)for p in poses],turret=turret['instance'],actions=actions,traces=traces))
for mid in (9,10,37):case(mid,'fixed-stationary')
case(10,'fixed-miss')
for kind in ('homing-chase','homing-stealth','homing-vanish','homing-owner-dead'):case(37,kind)
def explosion_case(friendly):
 definitions=[n for n in maps['37']['npcs']if n.get('explosion')and n['template']==5034]
 first,second=definitions[:2]
 def rectangle(n):
  row=table_row('NpcTemplate_table.xml',nTemplateId=n['template']);w,h=int(row['iWidth']),int(row['iHeight'])
  return(n['x']-w/2,n['y']-h/2,n['x']+w/2,n['y']+h/2)
 apos=(first['x'],first['y']);bpos=(second['x'],second['y']);ar,br=rectangle(first),rectangle(second)
 before=bm.BattleMap(37);before.remove_objects([ar]);after=bm.BattleMap(37);after.remove_objects([ar,br])
 candidates=[]
 for dx in range(-132,145,12):
  for dy in range(-132,145,12):
   point=(apos[0]+dx,apos[1]+dy)
   if math.dist(apos,point)>144 or math.dist(bpos,point)>144 or not before.can_walk_to(point):continue
   wall=before.wall_contact(apos,point);block=cg.rect_contact(apos,point,[br])
   if wall is not None and block is not None and abs(wall-block)<1e-8 and after.wall_contact(bpos,point)is None:candidates.append(point)
 assert candidates,'Source map has a legal tank pose shielded by the second barrel'
 point=min(candidates,key=lambda p:(math.dist(apos,p),p));victim=1 if friendly else 2
 poses=[(36,36),(36,36)];poses[victim-1]=point;a=world(37,poses);actions=[];traces=[]
 def action(now,kind='advance',actor=1,target=None,raw=None):
  clock[0]=now;a.tick(now)
  value=None
  if kind=='damage':
   value={'target':target,'raw':str(raw)};a.actors[actor].damage(cm.D(raw),now,target=a.actors[target],school='true',allow_friendly=True)
  actions.append(dict(now=now,kind=kind,actor=actor,value=value));traces.append(snapshot(a))
 action(4000)
 if friendly:action(4000,'damage',2,1,a.actors[1].hp-100)
 action(4000,'damage',1,(3<<26)|second['instance'],200)
 hp=a.actors[victim].hp
 action(4001,'damage',1,(3<<26)|first['instance'],1000000)
 assert a.actors[(3<<26)|second['instance']].hp==0,'Source blast destroys the pre-damaged shielding barrel'
 assert a.actors[victim].hp<hp,'Secondary source blast reaches the exposed legal tank pose'
 if friendly:assert a.pk['stats'][2][3]==0,'Earlier enemy damage earns no assist on the friendly environmental death'
 for now in range(4020,6001,20):action(now)
 cases.append(dict(name='37-chain-blast-'+('friendly'if friendly else'enemy'),map=37,positions=[list(p)for p in poses],turret=0,actions=actions,traces=traces))
explosion_case(False);explosion_case(True)
def objective_case(mapid,variant):
 poses=[(36,36),(36,36)];a=world(mapid,poses);actions=[];traces=[]
 objective=next(x for x in a.actors.values()if x.info.get('totem')or x.info.get('cow_object')and x.route)
 def action(now,kind='advance',actor=1,value=None):
  clock[0]=now;a.tick(now)
  target=a.actors[actor]
  if kind=='place':target.position=tuple(value);target.motion=None
  elif kind=='damage':target.damage(cm.D(value['raw']),now,target=a.actors[value['target']],school='true',allow_friendly=True)
  elif kind=='buff':target._buff(value['template'],now,value['target'],duration=value['duration'])
  elif kind=='escort':
   target.position=objective.position_at(now);target.motion=None
  actions.append(dict(now=now,kind=kind,actor=actor,value=value));traces.append(snapshot(a))
 if mapid==18:
  action(1000)
  action(1001,'damage',2,{'target':objective.id,'raw':str(objective.hp-100)})
  action(1002,'buff',1,{'target':objective.id,'template':359201,'duration':1000})
  action(1003,'buff',2,{'target':objective.id,'template':50353,'duration':1000})
  action(1004,'damage',2,{'target':objective.id,'raw':'1000000'})
  action(31003);action(31004);action(31005,'damage',2,{'target':objective.id,'raw':'25'})
  assert a.pk['scores'][2]==1 and a.pk['stats'][2][1]==0 and a.pk['stats'][2][2]==1
 else:
  escort=3-objective.camp;ready=a.pk['intro_until'];action(ready);action(ready,'escort',escort)
  for now in range(ready+50,ready+45001,50):
   if variant=='escort-stop'and now==ready+4000:action(now,'place',escort,[36,36])
   elif variant=='escort-stop'and ready+4000<now<ready+6500:action(now)
   elif variant=='escort-hidden'and now==ready+4000:action(now,'buff',escort,{'target':escort,'template':358902,'duration':1000})
   elif objective.alive:action(now,'escort',escort)
   else:action(now)
  assert max(a.pk['scores'].values())>0,'Real source route reaches barn and resets'
 cases.append(dict(name=str(mapid)+'-'+variant,map=mapid,positions=[list(p)for p in poses],turret=0,actions=actions,traces=traces))
objective_case(18,'totem-respawn')
for mid in (20,36):
 for variant in ('escort-stop','escort-hidden'):objective_case(mid,variant)
report=dict(scope='Actual TankActions, MapObject, BattleArena tick and map geometry; no DB/UI; no commercial-server or bot-AI claim',source_sha256={name:hashlib.sha256((src/(name+'.py')).read_bytes()).hexdigest() for name in ('map_objects','battle_runtime','pk_rules','occupy_rules','combat_geometry','combat_math','totem_objectives','cow_objectives')},cases=cases)
(root/'tests/fixtures/map-combat-source.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('PASS actual source map combat',len(cases),'cases',sum(len(c['traces'])for c in cases),'checkpoints')
