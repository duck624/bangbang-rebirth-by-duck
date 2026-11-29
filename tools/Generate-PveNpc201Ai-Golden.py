"""Actual M43 NPC perception/patrol/navigation/weapons on unmodified map201.
Isolated static tables and clock; no source DB, accounts, process, socket or UI.
Mission/settlement/build hooks are excluded. This is an AI component trace.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode=True
prefix=Path(__file__).with_name('Generate-PveNpc201-Golden.py').read_text(encoding='utf-8').split('cases=[]')[0]
exec(compile(prefix,'<reviewed pure NPC loader>','exec'),globals())
from collections import deque
modules['pve_balance'].frozen_profile=lambda a:dict(pve_tactics_version=1,pve_mob_tactics_version=1,map_id=201)
policy=load('bot_policy')
obstacles=load('bot_obstacles',functions={'note_blockage'},extra=dict(math=math))
stub('bot_ai14',PEA=10000033)
ai=load('bot_ai',classes={'Navigation'},functions={'_visible_kind','_visible_line','observable','stop','walk'},
    extra=dict(math=math,struct=struct,heapq=heapq,Counter=Counter,deque=deque,lru_cache=lru_cache,
    DIRECTIONS=runtime.DIRECTIONS,point_at=cg.point_at,rect_contact=cg.rect_contact,scene=cp.scene,bot_obstacles=obstacles,bot_ai14=modules['bot_ai14']))
rules=load('pve_rules',functions={'_patrol'},extra=dict(math=math))
movement=load('pve_movement',extra=dict(math=math,struct=struct))
tactics=load('pve_tactics',extra=dict(math=math,rect_contact=cg.rect_contact,frozen_profile=modules['pve_balance'].frozen_profile))
Tape.choice=lambda self,values:values[min(len(values)-1,int(self.random()*len(values)))]
def ai_world(template,start,target,point,friend):
 a=runtime.BattleArena.__new__(runtime.BattleArena);a.state={'room':{'map_id':201,'room_type':4},'battle':{'scene_id':1001}};a.human_states={};a.clock=lambda:clock[0]
 a.geometry=bm.BattleMap(201);a.scene_id=1001;a.rng=Tape();a.serial=1;a.event_serial=0;a.active_buffs={};a.objects={};a.pending=[];a.bot_brains={};a.bot_attacks=False;a.tank_test=False
 a.pk=dict(begin=1000,end=1000000,intro_until=1000,finished=False,stats={1:[0]*21},scores={1:0,2:0})
 human=runtime.TankActions(a,1,dict(acct_id=30000001,name='Target',tank_id=10000019,tank_level=6,tank_strength=0,human=True,in_room=True),1,tuple(target))
 npc=pve.PveNpc(a,NPC,dict(point=point,npc_template=template),0,tuple(start));a.actors={1:human,NPC:npc};a.player,a.bot=human,npc
 if friend:a.actors[NPC+1]=pve.PveNpc(a,NPC+1,dict(point=point,npc_template=1102),0,tuple(friend));a.serial=2
 a.bot_brains[NPC]=dict(path=[],notice_at=0)
 return a
def state(a):
 npc=a.actors[NPC];brain=a.bot_brains[NPC];s=brain.get('pve_tactics',{})
 return dict(pos=list(npc.position_at(clock[0])),hp=str(a.player.hp),next=npc.cooldowns[0],notice=s.get('notice_at'),plan=s.get('next_tick_at'),
  memory=s.get('end'),target=s.get('target'),last=s.get('position'),goal=brain.get('goal'),patrolling=brain.get('pve_patrolling',False),maneuvers=s.get('maneuver'),route=npc.route_point)
# Authored route spawns + real central arena cover. All placements are fixture
# inputs; AI must not teleport or read the hidden target after those moves.
specs=[(t,'combat',[1092,1236],[1092,1500],27,None)for t in (1102,1109,1115,1120)]
specs += [(1102,'patrol',[804,252],[684,2316],10,None),
 (1109,'lost',[1092,1236],[1092,1500],27,None),
 (1109,'allied',[1092,1236],[1092,1500],27,[1092,1284]),
 (1115,'stun',[1092,1236],[1092,1500],27,None),
 (1102,'hidden',[804,252],[684,2316],10,None)]
cases=[]
for template,kind,start,target,point,friend in specs:
 clock[0]=1000;a=ai_world(template,start,target,point,friend);ops=[];traces=[]
 for now in range(1000,11001,50):
  clock[0]=now;a.tick(now);op='tick';value=None
  if kind=='lost' and now==2200:op='place';value=[684,2316];a.player.position=tuple(value);a.player.motion=None
  if kind=='hidden' and now==2200:op='place';value=[1092,1500];a.player.position=tuple(value);a.player.motion=None
  if kind=='stun' and now==2200:op='stun';value=2000;a.actors[NPC]._buff(50353,now,duration=value)
  tactics.tick(a.actors[NPC],a.bot_brains[NPC],now)
  ops.append(dict(now=now,op=op,value=value));traces.append(state(a))
 cases.append(dict(template=template,kind=kind,start=start,target=target,point=point,friend=friend,ops=ops,traces=traces))
out=dict(schema=1,scope=__doc__,sourceSha256={n:hashlib.sha256((src/n).read_bytes()).hexdigest()for n in ('pve_tactics.py','pve_movement.py','pve_rules.py','bot_ai.py','bot_policy.py','bot_obstacles.py','pve_npc.py')},cases=cases)
(root/'tests/fixtures/pve-npc201-ai-source.json').write_text(json.dumps(out,separators=(',',':')),encoding='utf-8')
print('PASS actual source NPC201 AI:',len(cases),'cases,',sum(len(c['ops'])for c in cases),'checkpoints')
