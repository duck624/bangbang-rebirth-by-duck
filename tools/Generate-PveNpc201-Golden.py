"""Actual PveNpc/TankActions weapons and collision in explicit synthetic terrain.
No AI, mission settlement, helpers/builds, DB, sockets, UI or native DLL. M28 numeric
inputs come from the independently source-checked balance fixture, not invented NPC stats.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode=True
prefix=Path(__file__).with_name('Generate-Duel-Golden.py').read_text(encoding='utf-8').split('melee=load(')[0]
exec(compile(prefix,'<reviewed pure combat loader>','exec'),globals())
import copy
foundation=json.loads((root/'tests/fixtures/pve-foundation-source.json').read_text(encoding='utf-8'))
balance=next(c for c in foundation['cases'] if c['request']==201)
numeric={r['template']:r for r in balance['npcs'] if r['camp']==0}
catalog=load('pve_catalog');runtime.PVE_MAPS=catalog.MAPS;runtime.sync_hint=lambda *a:[]
stub('pve_balance',npc_stats=lambda a,t,camp=0:dict(numeric[t]['stats']),armor_constant=lambda a,t:cm.D(numeric[t]['armor']),
     enemy_multiplier=lambda a,t,key,camp=0:cm.D(numeric[t]['outgoing']) if key=='enemy_damage_multiplier' else cm.D('1.5'),frozen_profile=lambda a:None)
stub('pve_support',MAPS=(),explode=lambda *a:[])
stub('pve_bosses',configure=lambda *a:None,interrupt=lambda *a:[])
stub('pve_dooku',interrupt=lambda *a:[],enabled=lambda *a:False)
stub('pve_shots',on_hit=lambda *a:[])
stub('pk_rules',record_hp=lambda *a:None,death=lambda *a:[],finish=lambda *a:[])
stub('map_objects',enhance_shot=lambda *a:[],launch_extra=lambda *a:[])
visible=load('bot_ai',functions={'_visible_kind','_visible_line','observable'},extra=dict(math=math))
melee=load('melee_common',functions={'in_strip'},extra=dict(math=math))
pve=load('pve_npc',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,table_row=table_row,D=cm.D,scene=cp.scene,point_at=cg.point_at,rect_contact=cg.rect_contact,in_strip=melee.in_strip))
class Tape:
 def random(self):return .9
clock=[1000]
NPC=(5<<26)|1
def world(template,kind):
 maps['201']=copy.deepcopy(maps['101']);m=maps['201'];m.update(width=2000,height=2000,bounds=[36,36,1964,1964],walls=[],movement_walls=[],npcs=[],spawns={'1':[[800,600]],'2':[[600,600]]},respawns={'1':[[800,600]],'2':[[600,600]]})
 if kind=='wall':m['walls']=[[690,36,710,1964]]
 a=runtime.BattleArena.__new__(runtime.BattleArena);a.state={'room':{'map_id':201,'room_type':4},'battle':{'scene_id':1001}};a.human_states={};a.clock=lambda:clock[0]
 a.geometry=bm.BattleMap(201);a.scene_id=1001;a.rng=Tape();a.serial=a.event_serial=0;a.active_buffs={};a.objects={};a.pending=[];a.bot_brains={};a.bot_attacks=False;a.tank_test=False
 a.pk=dict(begin=1000,end=1000000,intro_until=1000,finished=False,stats={1:[0]*21},scores={1:0,2:0})
 info=dict(acct_id=30000001,name='Target',tank_id=10000019,tank_level=6,tank_strength=0,human=True,in_room=True)
 target=runtime.TankActions(a,1,info,1,(1050,600) if kind=='range' else (800,600))
 point={1102:10,1109:27,1115:10,1120:6}[template]
 npc=pve.PveNpc(a,NPC,dict(point=point,npc_template=template),0,(600,600))
 a.actors={1:target,NPC:npc};a.player,a.bot=target,npc
 return a
def snapshot(a):
 flights={}
 for due,order,callback,args in a.pending:
  if args and args[0]=='flight':
   f=args[1][0];flights[f['id']]=dict(template=f['template'],end=list(f['end']),speed=f['speed'])
 npc=a.actors[NPC]
 return dict(hp=[str(a.actors[i].hp) for i in (1,NPC)],next=npc.cooldowns[0],
     positions=[list(a.actors[i].position_at(clock[0])) for i in (1,NPC)],flights=sorted(flights.values(),key=lambda f:(f['template'],f['end'],f['speed'])))
cases=[]
for template,kind in [(t,'normal') for t in (1102,1109,1115,1120)]+[(1120,k)for k in ('move','stun','kill')]+[(1115,k)for k in ('wall','range','shield')]+[(t,'incoming')for t in (1102,1109,1115,1120)]:
 clock[0]=1000;a=world(template,kind);ops=[];traces=[]
 def action(now,op,value=None):
  clock[0]=now;a.tick(now);target,npc=a.actors[1],a.actors[NPC]
  if op=='cast':npc.cast(0,npc.position_at(now),target.position_at(now),target.id,now)
  elif op=='buff':a.actors[value['actor']]._buff(value['template'],now,duration=value['duration'])
  elif op=='place':target.position=tuple(value);target.motion=None
  elif op=='damage':target.damage(cm.D(value['raw']),now,target=npc,school=value['school'])
  ops.append(dict(now=now,op=op,value=value));traces.append(snapshot(a))
 if kind=='incoming':action(1000,'damage',dict(raw='40',school='physical'))
 if kind=='shield':action(1000,'buff',dict(actor=1,template=351401,duration=5000))
 action(1000,'cast');action(1100,'cast')
 for now in range(1120,6421,20):
  if now==1500 and kind=='move':action(now,'place',[850,700])
  elif now==1500 and kind=='stun':action(now,'buff',dict(actor=NPC,template=50353,duration=2500))
  elif now==1500 and kind=='kill':action(now,'damage',dict(raw='1000000',school='true'))
  else:action(now,'advance')
 cases.append(dict(template=template,kind=kind,ops=ops,traces=traces))
out=dict(schema=1,scope=__doc__,sourceSha256={n:hashlib.sha256((src/n).read_bytes()).hexdigest()for n in ('pve_npc.py','battle_runtime.py','melee_common.py','combat_math.py')},cases=cases)
(root/'tests/fixtures/pve-npc201-weapons-source.json').write_text(json.dumps(out,separators=(',',':')),encoding='utf-8')
print('PASS original PveNpc201 weapons:',len(cases),'cases,',sum(len(c['ops'])for c in cases),'physics checkpoints; no DB/runtime Python')
