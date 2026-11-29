"""Map201 actual arena/mission/NPC/AI/objects/scoring integration.
No DB/wire reward settlement or helper build; actors use static no-equipment
inputs. Direct fixture placements/damage drive deterministic lifecycle edges.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode=True
prefix=Path(__file__).with_name('Generate-PveNpc201Ai-Golden.py').read_text(encoding='utf-8').split('specs=')[0]
exec(compile(prefix,'<reviewed pure source AI loader>','exec'),globals())
from copy import deepcopy
balance_profile=dict(map_id=201,requested_map_id=201,difficulty=0,recommended_power=489,pve_tactics_version=1,pve_mob_tactics_version=1)
modules['pve_balance'].frozen_profile=lambda a:balance_profile
modules['pve_balance'].hp_for=lambda a,t:cm.D(numeric[t]['stats']['iHp'])
stub('battle_persistence',STATIC=ast.literal_eval(next(n.value for n in ast.parse((src/'battle_persistence.py').read_text(encoding='utf-8')).body if isinstance(n,ast.Assign) and any(isinstance(v,ast.Name)and v.id=='STATIC'for v in n.targets))))
# Map201 is outside the chapter-owned bomb puzzle scope; no bomb protection.
stub('pve_bomb_puzzles',protected=lambda a,d:False)
objects=load('map_objects',extra=dict(math=math,struct=struct,deepcopy=deepcopy,TankActions=runtime.TankActions,table_row=table_row,D=cm.D,quantize=cm.quantize,rect_contact=cg.rect_contact,scene=cp.scene))
scoring=load('pve_scoring',extra=dict(deepcopy=deepcopy,table_row=table_row,D=cm.D))
rules=load('pve_rules',extra=dict(math=math,struct=struct,D=cm.D,scene=cp.scene,**{n:getattr(catalog,n)for n in ('CHAPTER2','CHAPTER3','CHAPTER4','CHAPTER5','CHAPTER6','CHAPTER7','CHAPTER8','CHAPTER9')}))
pk=load('pk_rules',functions={'record_hp','record_structure_hp','death','finish'},extra=dict(PVE_MAPS=catalog.MAPS,BASE_MAPS=(12,14,50,169)))
gundam=load('gundam_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,table_row=table_row,D=cm.D,props=cp.props,scene=cp.scene,point_at=cg.point_at,TANK_CONTACT_RADIUS=36))
# Only reward packet serialization is excluded. No profile or source DB opens.
stub('pve_progress',reward_packet=lambda won,state:(1280,b''))
def mission_world():
 a=runtime.BattleArena.__new__(runtime.BattleArena);a.state={'room':{'map_id':201,'room_type':4,'pve_difficulty':0},'battle':{'scene_id':1001,'pve_run':'component-201','pve_balance':balance_profile}}
 a.state['battle']['pve_scoring']=scoring.profile_for_run(a.state)
 a.human_states={};a.clock=lambda:clock[0];a.geometry=bm.BattleMap(201);a.scene_id=1001;a.rng=Tape();a.serial=a.event_serial=0;a.active_buffs={};a.objects={};a.pending=[];a.bot_brains={};a.bot_attacks=False;a.tank_test=False;a.pk=None
 a.player=gundam.GundamActions(a,1,dict(acct_id=30000001,name='Player',tank_id=10000019,tank_level=6,tank_strength=0,human=True,in_room=True),1,(684,2316));a.actors={1:a.player}
 rules.install(a,1000);return a
def snap(a):
 p=a.pk;result=p['pve'].get('grading_result_v1');npcs=[x for x in a.actors.values()if x.info.get('pve_npc')]
 return dict(stage=p['pve']['stage'],triggered=p['pve']['triggered'],lives=p['pve']['lives'],finished=p['finished'],winner=p.get('winner',0),elapsed=p.get('elapsed',0),
  player=dict(hp=str(a.player.hp),pos=list(a.player.position_at(clock[0])),generation=a.player.generation,mp=getattr(a.player,'mp',int(a.player.stats.get('iMp',0)))),stats=list(p['stats'][1]),
  npcs=[dict(id=x.id,template=x.info['npc_template'],hp=str(x.hp),pos=list(x.position_at(clock[0])),next=x.cooldowns[0])for x in npcs],
  gates=[a.actors[(3<<26)|i].alive for i in (22,23,24)],serial=a.serial,
  grades=result['grades'] if result else None,damage=result['effective_damage'] if result else None,total=result['eligible_hp']if result else None)
cases=[]
for name in ('victory-zone','victory-object','three-deaths','timeout'):
 clock[0]=1000;a=mission_world();ops=[];traces=[]
 def action(now,kind='advance',value=None):
  clock[0]=now;a.tick(now)
  if kind=='place':a.player.position=tuple(value);a.player.motion=None
  if kind=='kill':
   victim=next(x for x in a.actors.values()if x.info.get('pve_npc')and x.info['npc_template']==value and x.alive);a.player.damage(cm.D(10000000),now,target=victim,school='true')
  if kind=='scenery':
   for _ in range(4):a.player.damage(cm.D(10000000),now,target=a.actors[(3<<26)|27],school='true')
  if kind=='death':
   enemy=next(x for x in a.actors.values()if x.info.get('pve_npc'));enemy.damage(cm.D(10000000),now,target=a.player,school='true')
  ops.append(dict(now=now,kind=kind,value=value));traces.append(snap(a))
 action(1000);action(3999);action(4000)
 if name=='timeout':action(903999);action(904000);action(904100)
 else:
  if name=='victory-object':action(4050,'scenery')
  else:action(4050,'place',[1092,1500])
  action(4100)
  if name=='three-deaths':
   action(4150,'death');action(9149);action(9150);action(11150,'death');action(16150);action(18150,'death');action(24150)
  else:
   action(4150,'kill',1109);action(5149);action(5150);action(6150);action(9149);action(9150)
   for i,t in enumerate((1102,1102,1115,1115,1120)):action(9200+i*50,'kill',t)
   action(20000)
 cases.append(dict(name=name,ops=ops,traces=traces))
out=dict(schema=1,scope=__doc__,sourceSha256={n:hashlib.sha256((src/n).read_bytes()).hexdigest()for n in ('pve_rules.py','pve_scoring.py','map_objects.py','battle_runtime.py','pve_npc.py','gundam_actions.py')},cases=cases)
(root/'tests/fixtures/pve-201-controller-source.json').write_text(json.dumps(out,separators=(',',':')),encoding='utf-8')
print('PASS source integrated map201:',sum(len(c['ops'])for c in cases),'checkpoints; real NPC/AI/objects/scoring, no DB')
