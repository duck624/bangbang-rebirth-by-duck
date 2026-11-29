"""Map201 mission functions from the real source; actor/AI/wire adapters are explicit stubs, not gameplay acceptance."""
from pathlib import Path
import decimal
import hashlib
import json
import runpy
import struct
import sys
import types
sys.dont_write_bytecode=True
root=Path(__file__).resolve().parents[1];source=root.parent/'BangBang_Offline/server'
catalog=types.ModuleType('pve_catalog');catalog.__dict__.update(runpy.run_path(str(source/'pve_catalog.py')));sys.modules['pve_catalog']=catalog
math=types.ModuleType('combat_math');math.D=decimal.Decimal;sys.modules['combat_math']=math
proto=types.ModuleType('combat_protocol');proto.scene=lambda **kwargs:(1552,b'');sys.modules['combat_protocol']=proto
objects=types.ModuleType('map_objects');objects.install=lambda a:None;objects.rebuild_geometry=lambda a:None;sys.modules['map_objects']=objects
scoring=types.ModuleType('pve_scoring');scoring.freeze_result=lambda a:None;scoring.evaluation=lambda a:None;sys.modules['pve_scoring']=scoring
progress=types.ModuleType('pve_progress');progress.reward_packet=lambda won,state:(1280,b'');sys.modules['pve_progress']=progress
balance=types.ModuleType('pve_balance');balance.frozen_profile=lambda a:None;balance.hp_for=lambda a,t:decimal.Decimal(1);sys.modules['pve_balance']=balance
bot=types.ModuleType('bot_ai');bot.observable=lambda *a:False;bot.stop=lambda *a:[];sys.modules['bot_ai']=bot
move=types.ModuleType('pve_movement');move.patrol_goal=lambda *a:(0,0);move.move=lambda *a:[];sys.modules['pve_movement']=move
tactics=types.ModuleType('pve_tactics');tactics.tick=lambda *a:[];sys.modules['pve_tactics']=tactics
rule=runpy.run_path(str(source/'pve_rules.py'))
geometry=json.loads((root/'client/reference/battle-maps-source.json').read_text(encoding='utf-8'))['maps']['201']
class Actor:
    def __init__(self,a,ident,info,camp,pos):self.arena=a;self.id=ident;self.info=info;self.camp=camp;self.position=pos;self.hp=decimal.Decimal(100);self.motion=None;self.stasis=False
    @property
    def alive(self):return self.hp>0
    def position_at(self,now):return self.position
    def in_stasis(self):return self.stasis
    def on_spawn(self,now):return []
    def _hp_packet(self,ident,hp):self.arena.changes.append(dict(kind='remove',instance=self.id & ((1<<26)-1)));return(1604,b'')
class Npc(Actor):
    def __init__(self,a,ident,info,camp,pos):
        super().__init__(a,ident,dict(info,pve_npc=True),camp,pos);a.changes.append(dict(kind='spawn',point=info['point'],template=info['npc_template']))
    def snapshot(self,now):return(1556,b'')
npc=types.ModuleType('pve_npc');npc.PveNpc=Npc;sys.modules['pve_npc']=npc
cases=[]
for name in ('victory-zone','victory-object','three-deaths','timeout'):
    a=types.SimpleNamespace(geometry=types.SimpleNamespace(id=201,data=geometry),state=dict(room={},battle={'pve_run':'mission-fixture'}),scene_id=1001,pending=[],bot_brains={},changes=[],serial=0)
    a.new_id=lambda kind: (setattr(a,'serial',a.serial+1) or (kind<<26)|a.serial)
    a.queue=lambda *args:None;a._map_tick=lambda now:[]
    a.player=Actor(a,1,dict(acct_id=30000001,tank_id=10000019,tank_level=6),1,(36,36));a.actors={1:a.player}
    for inst in (22,23,24):a.actors[(3<<26)|inst]=Actor(a,(3<<26)|inst,dict(hp=100),0,(36,36))
    rule['install'](a,1000);ops=[];states=[]
    def action(kind,now,point=0,template=0,position=None,alive=True,stasis=False):
        a.changes=[];was=a.pk['finished'];packets=[]
        if kind=='ambush':packets=rule['ambush'](a,now)
        elif kind=='tick':
            a.player.position=tuple(position);a.player.hp=decimal.Decimal(100 if alive else 0);a.player.stasis=stasis
            packets=rule['tick'](a,now)
        elif kind=='npc-death':
            victim=next(x for x in a.actors.values() if x.info.get('pve_npc') and x.info['point']==point and x.info['npc_template']==template)
            victim.hp=decimal.Decimal(0);packets=rule['death'](a,victim,now)
        elif kind=='player-death':packets=rule['death'](a,a.player,now)
        elif kind=='timeout':
            if now>=a.pk['end']:packets=rule['finish'](a,a.pk['end'],False)
        for mid,payload in packets:
            if mid==1560:a.changes.append(dict(kind='life',lives=struct.unpack('<IBi',payload)[2]))
        if not was and a.pk['finished']:a.changes.append(dict(kind='finish',won=a.pk['winner']==1,seconds=a.pk['elapsed'],lives=a.pk['pve']['lives']))
        p=a.pk['pve'];ops.append(dict(kind=kind,now=now,point=point,template=template,position=position,alive=alive,stasis=stasis))
        states.append(dict(stage=p['stage'],triggered=p['triggered'],lives=p['lives'],deaths=a.pk['stats'][1][0],kills=a.pk['stats'][1][2],finished=a.pk['finished'],won=a.pk['winner']==1,
            elapsed=a.pk.get('elapsed',0),pending=[dict(s) for s in p['spawns']],changes=a.changes[:]))
    x,y,w,h=geometry['pve_ambush_zone'];inside=[x,y]
    action('tick',4000,position=[36,36]);action('tick',4001,position=inside,stasis=True);action('tick',4002,position=inside,alive=False)
    if name.startswith('victory'):
        if name.endswith('object'):action('ambush',4010)
        else:action('tick',4010,position=inside)
        action('ambush',4011);action('npc-death',4500,27,1109)
        for t in (5499,5500,6499,6500,9499,9500):action('tick',t,position=[36,36])
        action('npc-death',9600,6,1120);action('ambush',9700);action('tick',9800,position=inside);action('timeout',904000)
    elif name=='three-deaths':
        action('ambush',4500)
        for t in (5000,11000,17000):action('player-death',t)
        action('player-death',18000);action('tick',19000,position=inside)
    else:
        action('timeout',903999);action('timeout',904001);action('timeout',904002);action('tick',904003,position=inside)
    cases.append(dict(name=name,ops=ops,states=states))
out=dict(schema=1,scope='Original pve_rules mission functions only; NPC, AI, scoring and wire adapters intentionally stubbed and separately reviewed',
    sourceSha256=hashlib.sha256((source/'pve_rules.py').read_bytes()).hexdigest(),cases=cases)
(root/'tests/fixtures/pve-201-mission-source.json').write_text(json.dumps(out,ensure_ascii=False,indent=2),encoding='utf-8')
print('PASS source map201 mission fixture:',sum(len(c['ops']) for c in cases),'state transitions; no DB opened')
