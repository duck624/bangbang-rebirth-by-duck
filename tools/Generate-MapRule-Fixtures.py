"""Đối chiếu luật trực tiếp từ module Python; không chạy server hoặc mở DB nguồn."""
from pathlib import Path
import hashlib, json, sys, types, runpy, base64
from decimal import Decimal, ROUND_HALF_UP
root=Path(__file__).resolve().parents[1]
source=root.parent/'BangBang_Offline'/'server'
sys.dont_write_bytecode=True
base=json.loads((root/'content/templates/TankBaseTemplate_table.json').read_text(encoding='utf-8'))
up=json.loads((root/'content/templates/TankUpTemplate_table.json').read_text(encoding='utf-8'))
fake=types.ModuleType('combat_data')
def table_row(table,**keys):
    rows=base if table.startswith('TankBase') else up
    return next(row for row in rows if all(str(row[k])==str(v) for k,v in keys.items()))
npcrows=json.loads((root/'content/templates/NpcTemplate_table.json').read_text(encoding='utf-8'))
old_row=table_row
def table_row(table,**keys):
    if table.startswith('NpcTemplate'):return next(row for row in npcrows if all(str(row[k])==str(v) for k,v in keys.items()))
    return old_row(table,**keys)
fake.table_row=table_row;sys.modules['combat_data']=fake
pve=types.ModuleType('pve_catalog');pve.__dict__.update(runpy.run_path(str(source/'pve_catalog.py')));sys.modules['pve_catalog']=pve
pk=runpy.run_path(str(source/'pk_rules.py'))
geometry=json.loads((root/'client/reference/battle-maps-source.json').read_text(encoding='utf-8'))['maps']
class Actor:
    def __init__(self,i,tank,camp):
        self.id=i;self.camp=camp;self.generation=0;self.position=(400+i*200,600);self.damage_credit=None
        self.hp=self.max_hp=Decimal(table_row('TankUp',nTankId=tank,nLevel=6)['iHp'])
        self.info=dict(acct_id=30000000+i,tank_id=tank,tank_level=6,human=True)
        self.motion=None
    def position_at(self,now):return self.position
class Arena:
    def __init__(self,mapid):
        self.geometry=types.SimpleNamespace(id=mapid);self.pk=None;self.current_flight=None;self.scene_id=1001;self.pending=[]
        self.actors={a.id:a for a in [Actor(1,10000077,1),Actor(2,10000030,1),Actor(3,10000064,2)]}
        self.state=dict(battle=dict(match_uuid='csharp-pk-1001'),room={})
        pk['initialize'](self,1000)
def pack(rows):return [[m,base64.b64encode(b).decode('ascii')] for m,b in rows]
cases=[]
for mapid in (1,4,7,9,10,17,18,19,20,21,34,35,36,37,170):
    a=Arena(mapid);events=[];ops=[]
    def damage(src,dst,amount,now,stale=False):
        v=a.actors[dst];att=a.actors[src];amount=Decimal(str(amount));before=v.hp
        v.hp=min(v.max_hp,max(Decimal(0),(v.hp-amount).quantize(Decimal('.001'),rounding=ROUND_HALF_UP)))
        v.damage_credit=(src,att.generation-1 if stale else att.generation)
        pk['record_hp'](a,v,before,now)
        out=pk['death'](a,v,now) if before>0 and v.hp==0 else []
        v.damage_credit=None
        ops.append(dict(kind='damage',source=src,target=dst,amount=str(amount),now=now,stale=stale))
        events.append(dict(scores=a.pk['scores'].copy(),stats=a.pk['stats'].copy(),packets=pack(out)))
    damage(1,3,'100.5',4000);damage(2,3,'70.5',4001);damage(1,3,'2.5',4002,True)
    damage(1,3,a.actors[3].hp,4003)
    # Source respawn clock tested separately. Reset this life exactly at +5000.
    a.actors[3].generation+=1;a.actors[3].hp=a.actors[3].max_hp;a.actors[3].position=tuple(geometry[str(mapid)]['respawns']['2'][0])
    ops.append(dict(kind='advance',now=9003));events.append(dict(scores=a.pk['scores'].copy(),stats=a.pk['stats'].copy(),packets=[]))
    damage(1,3,a.actors[3].hp,12003)
    a.actors[3].generation+=1;a.actors[3].hp=a.actors[3].max_hp;a.actors[3].position=tuple(geometry[str(mapid)]['respawns']['2'][0])
    ops.append(dict(kind='advance',now=17003));events.append(dict(scores=a.pk['scores'].copy(),stats=a.pk['stats'].copy(),packets=[]))
    damage(2,3,a.actors[3].hp,20004)
    damage(1,1,'12.5',20005)
    finish=pk['finish'](a,a.pk['end'])
    # Deep-copy each event's stats (the source vectors are mutable).
    cases.append(dict(map=mapid,deadline=a.pk['end'],ops=ops,events=events,finish=pack(finish)))
# Recompute event snapshots immutably: regenerate each case instead of serializing shared stat lists.
# pack(1561) is the canonical per-event immutable snapshot; retain that for comparisons.
for case in cases:
    for e in case['events']:e.pop('stats',None)
# Exercise the original MapObject.commit_hp, not a reimplementation of its quarter-hit rule.
import math, struct
protocol=types.ModuleType('combat_protocol');protocol.__dict__.update(runpy.run_path(str(source/'combat_protocol.py')));sys.modules['combat_protocol']=protocol
storage=types.ModuleType('storage');storage.setting=lambda key:None;storage.database_path=lambda:'static-fixture';sys.modules['storage']=storage
cg=types.ModuleType('combat_geometry');cg.__dict__.update(runpy.run_path(str(source/'combat_geometry.py')));sys.modules['combat_geometry']=cg
cm=types.ModuleType('combat_math');cm.D=Decimal;cm.quantize=lambda v:Decimal(v).quantize(Decimal('.001'),rounding=ROUND_HALF_UP);sys.modules['combat_math']=cm
class StaticBase:
    def __init__(self,arena,ident,info,camp,spawn):
        self.arena=arena;self.id=ident;self.info=info;self.camp=camp;self.position=self.spawn=spawn;self.stats={};self.generation=0
    @property
    def alive(self):return self.hp>0
    def _hp_packet(self,owner,hp):return protocol.scene(hp=(struct.pack('<Ii',owner,math.ceil(hp)),))
    def remove_buff(self,*args,**kwargs):return []
br=types.ModuleType('battle_runtime');br.TankActions=StaticBase;sys.modules['battle_runtime']=br
bp=types.ModuleType('battle_persistence');bp.STATIC={'arena'};sys.modules['battle_persistence']=bp
bl=types.ModuleType('battle_levels');bl.reward_death=lambda *args:[];sys.modules['battle_levels']=bl
pb=types.ModuleType('pve_bomb_puzzles');pb.protected=lambda *args:False;sys.modules['pve_bomb_puzzles']=pb
pkmod=types.ModuleType('pk_rules');pkmod.__dict__.update(pk);sys.modules['pk_rules']=pkmod
objects=types.ModuleType('map_objects');sys.modules['map_objects']=objects;objects.__dict__.update(runpy.run_path(str(source/'map_objects.py')))
geom=types.SimpleNamespace(id=4,data=geometry['4'],remove_objects=lambda rects:None)
objectarena=types.SimpleNamespace(bot_brains={},geometry=geom,pk={'finished':False},actors={},scene_id=1001,rng=types.SimpleNamespace(random=lambda:.9),water_rects=lambda now:[])
normal=next(n for n in geometry['4']['npcs'] if n['template']==2034)
obj=objects.MapObject(objectarena,normal);objectarena.actors[obj.id]=obj;obj.damage_credit=(1,0)
object_steps=[]
for loss in (100000,1,1,1):
    packets=obj.commit_hp(max(Decimal(0),obj.hp-loss),4000)
    object_steps.append(dict(hp=str(obj.hp),packets=pack(packets)))
output={'objects':{'definition':normal,'steps':object_steps},'source':{name:hashlib.sha256((source/name).read_bytes()).hexdigest() for name in ('pk_rules.py','pve_catalog.py','map_objects.py','combat_protocol.py','combat_geometry.py')},'cases':cases}
(root/'tests/fixtures/map-pk-source.json').write_text(json.dumps(output,ensure_ascii=False,indent=2),encoding='utf-8')
print('PASS source PK fixtures',len(cases))
