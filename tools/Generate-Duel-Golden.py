"""Test-only source Zoro map101 trace with injected static data and an explicit isolated clock.
No Python game process, original DB, accounts, socket, UI or native DLL. Source controllers for
Guild/crystals/map101-only exclusions are empty because the fixture has no equipped builds.
This is not original-commercial-server evidence or a Python fallback for the C# game."""
import ast
import __future__
import builtins
from collections import Counter
from functools import lru_cache
import hashlib
import heapq
import json
import math
from pathlib import Path
import random
import struct
import sys
import types

root=Path(__file__).resolve().parents[1];src=root.parent/'BangBang_Offline'/'server'
kit_name=sys.argv[1] if len(sys.argv)>1 else 'zoro'
kit_names=kit_name.split('-')
assert all(k in ('zoro','ichigo','gundam','ironman','panda','chopper','teddy','pea','captain','groot','spider','ghost','thor','pikachu','legolas','giong','assassin','sontinh','thachsanh','panther','sponge','scorpion','starlord','natsu','mermaid','ox','hikari','firegod','chudu','hulu','athena','hulk','baymax','timehunter','pegasus','phoenix','transformer','diaochan','thuytinh','superman','medusa','joker','fox','falcon','wukong','luffy','edwina','zhaoyun','lubu','mikasa','gilgamesh','kirito','mulan','sniper','saitama','songoku','swordgod','minion','optimus','nezha','naruto','angel','deadpool','kaneki','hades','sasuke','pumpkin','kurumi','darkknight','wolf','shadowblade','stonegod','aquaman','nightwing','apocalypse','strange','simayi','elsa','tsubasa','laclongquan','magneto','timegoddess','erlang','quanvu','zhuge','noel','dracula','doraemon','caocao','daredevil','kakashi') for k in kit_names) and len(kit_names) in (1,2)
if len(kit_names)==1:kit_names*=2
kit_ids={'zoro':10000077,'ichigo':10000064,'gundam':10000019,'ironman':10000001,'panda':10000003,'chopper':10000029,'teddy':10000032,'pea':10000033,'captain':10000031,'groot':10000002,'spider':10000008,'ghost':10000038,'thor':10000039,'pikachu':10000047,'legolas':10000041,'giong':10000043,'assassin':10000048,'sontinh':10000051,'thachsanh':10000063,'panther':10000100,'sponge':10000045,'scorpion':10000069,'starlord':10000089,'natsu':10000090,'mermaid':10000065,'ox':10000103,'hikari':10000107,'firegod':10000105,'chudu':10000112,'hulu':10000037,'athena':10000085,'hulk':10000034,'baymax':10000073,'timehunter':10000050,'pegasus':10000035,'phoenix':10000059,'transformer':10000049,'diaochan':10000074,'thuytinh':10000079,'superman':10000053,'medusa':10000058,'joker':10000071,'fox':10000086,'falcon':10000104,'wukong':10000036,'luffy':10000046,'edwina':10000066,'zhaoyun':10000067,'lubu':10000075,'mikasa':10000078,'gilgamesh':10000088,'kirito':10000096,'mulan':10000099,'sniper':10000101,'saitama':10000102,'songoku':10000042,'swordgod':10000081,'minion':10000060,'optimus':10000062,'nezha':10000082,'naruto':10000044,'angel':10000061,'deadpool':10000070,'kaneki':10000076,'hades':10000092,'sasuke':10000093,'pumpkin':10000052,'kurumi':10000095,'darkknight':10000030,'wolf':10000040,'shadowblade':10000108,'stonegod':10000109,'aquaman':10000110,'nightwing':10000114,'apocalypse':10000072,'strange':10000083,'simayi':10000098,'elsa':10000106,'tsubasa':10000111,'laclongquan':10000094,'magneto':10000097,'timegoddess':10000113,'erlang':10000087,'quanvu':10000056,'zhuge':10000084,'noel':10000054,'dracula':10000057,'doraemon':10000080,'caocao':10000091,'daredevil':10000115,'kakashi':10000055}
with_builds='builds' in sys.argv[2:]
edge='edge' in sys.argv[2:]
summons='summons' in sys.argv[2:]
allies='allies' in sys.argv[2:]
borrow='borrow' in sys.argv[2:]
templates=root/'content'/'templates'
maps=json.loads((root/'client'/'reference'/'battle-maps-source.json').read_text(encoding='utf-8'))['maps']
tables={}
row_cache={}
def rows(name):
 key=name.removesuffix('.xml')
 if key not in tables:tables[key]=json.loads((templates/(key+'.json')).read_text(encoding='utf-8'))
 return tables[key]
def table_row(name,**keys):
 key=(name,tuple(sorted(keys.items())))
 if key in row_cache:return dict(row_cache[key])
 found=[r for r in rows(name) if all(r.get(k)==str(v) for k,v in keys.items())]
 assert found and (len(found)==1 or name in ('SkillTemplate_table.xml','BulletExhibit_table.xml')),(name,keys)
 row_cache[key]=found[-1]
 return dict(found[-1])
def tank_stats(id,level,strength=0):
 assert strength==0
 return table_row('TankUpTemplate_table.xml',nTankId=id,nLevel=level)
modules={}
def stub(name,**values):modules[name]=types.SimpleNamespace(**values)
stub('crystal_combat',apply_flat=lambda *a:None,bonus=lambda *a:0,cooldown=lambda actor,duration,slot=None:duration,critical=lambda *a,**k:False,vamp=lambda *a,**k:0,regenerate=lambda *a:[])
stub('combat_data',table_row=table_row)
stub('bot_loadouts',eligible=lambda *a:False)
stub('guild_combat',weaken_factor=lambda *a:1,apply_passives=lambda *a:None,spawn_passives=lambda *a:[],break_stealth=lambda *a:[],extra_shots=lambda *a:[])
stub('battle_levels',reward_death=lambda *a:[],cooldown=lambda actor,duration,slot=None:duration,enabled=lambda actor:False,row=lambda *a:(_ for _ in ()).throw(AssertionError('Map101 has no battle level rows')))
stub('quanvu_hint',sync=lambda *a:[])
stub('boosters',apply_flat=lambda *a:None)  # Map101 is not PvE; source helper guard contributes no stats.
def custom_import(name,*args,**kwargs):
 if name in modules:return modules[name]
 if name in {'math','struct','heapq','functools','dataclasses','decimal','typing','__future__'}:return builtins.__import__(name,*args,**kwargs)
 raise AssertionError('Unreviewed fixture import: '+name)
def load(name,classes=None,functions=None,extra=None):
 module=types.ModuleType('duel_fixture_'+name);sys.modules[module.__name__]=module
 module.__dict__.update(extra or {});module.__dict__['__builtins__']={**vars(builtins),'__import__':custom_import}
 tree=ast.parse((src/(name+'.py')).read_text(encoding='utf-8'))
 if classes is not None or functions is not None:
  tree.body=[n for n in tree.body if isinstance(n,ast.ClassDef) and n.name in (classes or set()) or isinstance(n,ast.FunctionDef) and n.name in (functions or set())]
 else:tree.body=[n for n in tree.body if not isinstance(n,(ast.Import,ast.ImportFrom))]
 ast.fix_missing_locations(tree);exec(compile(tree,'<source '+name+'>','exec',flags=__future__.annotations.compiler_flag),module.__dict__);modules[name]=module;return module
cm=load('combat_math',extra={k:getattr(custom_import(mod),k) for mod,names in [('decimal',['Decimal','Context','ROUND_HALF_UP','localcontext']),('dataclasses',['dataclass','replace']),('functools',['wraps']),('typing',['Callable','Iterable','Mapping','TypeAlias','TypeVar'])] for k in names})
cg=load('combat_geometry',functions={'actor_contact','point_at','circle_contact','rect_contact'},extra=dict(math=math,TANK_CONTACT_RADIUS=36))
cp=load('combat_protocol',functions={'props','scene','skill_event','move_event','stop_move'},extra=dict(struct=struct))
bp=load('battle_participants',extra=dict(struct=struct))
bm=load('battle_map',classes={'BattleMap'},extra=dict(math=math,Counter=Counter,lru_cache=lru_cache,create_index=lambda *a:None,
 _definition=lambda database,id:maps[str(id)],database_path=lambda:'fixture-static',table_row=table_row,point_at=cg.point_at,rect_contact=cg.rect_contact))
entry=load('battle_entry',functions={'_tank_info'},extra=dict(struct=struct))
runtime=load('battle_runtime',classes={'TankActions','BattleArena'},extra=dict(math=math,struct=struct,heapq=heapq,D=cm.D,Shield=cm.Shield,apply_damage=cm.apply_damage,damage_amount=cm.damage_amount,
 heal=cm.heal,quantize=cm.quantize,table_row=table_row,tank_stats=tank_stats,active_buff_effect_types=lambda ids:{int(table_row('BuffTemplate_table.xml',nBuffId=t)['nEffectType']) for t in ids},
 human=bp.human,private=bp.private,other_viewers=bp.other_viewers,_tank_info=entry._tank_info,self_snapshot_packets=lambda *a:[],scene=cp.scene,stop_move=cp.stop_move,move_event=cp.move_event,skill_event=cp.skill_event,
 rect_contact=cg.rect_contact,actor_contact=cg.actor_contact,point_at=cg.point_at,DIRECTIONS=((-1,-1),(0,-1),(1,-1),(1,0),(1,1),(0,1),(-1,1),(-1,0),(0,0))))
melee=load('melee_common',extra=dict(math=math,struct=struct,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,scene=cp.scene,stop_move=cp.stop_move))
zoro=load('zoro_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,props=cp.props,scene=cp.scene,human=bp.human,private=bp.private,
 aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,piercing_step=melee.piercing_step,prepare_displacement=melee.prepare_displacement))
visibility=load('bot_ai',functions={'_visible_kind','_visible_line','observable','team_visible'},extra=dict(math=math))
ichigo=load('ichigo_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,table_row=table_row,rect_contact=cg.rect_contact,
 props=cp.props,scene=cp.scene,enemies=melee.enemies,in_strip=melee.in_strip,piercing_step=melee.piercing_step))
gundam=load('gundam_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,table_row=table_row,
 TANK_CONTACT_RADIUS=36,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
ironman=load('ironman_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,table_row=table_row,
 TANK_CONTACT_RADIUS=36,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement,human=bp.human,private=bp.private))
panda=load('panda_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,table_row=table_row,
 TANK_CONTACT_RADIUS=36,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
chopper=load('chopper_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,table_row=table_row,
 TANK_CONTACT_RADIUS=36,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
teddy=load('teddy_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,table_row=table_row,
 actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene))
pea=load('pea_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,
 actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,props=cp.props,scene=cp.scene,friendly=bp.friendly))
captain=load('captain_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,
 actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene))
groot=load('groot_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,
 actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene))
spider=load('spider_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene))
ghost=load('ghost_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,table_row=table_row,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
thor=load('thor_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene))
pikachu=load('pikachu_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene))
legolas=load('legolas_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,TANK_CONTACT_RADIUS=36,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement))
giong=load('giong_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
assassin=load('assassin_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement))
sontinh=load('sontinh_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement))
thachsanh=load('thachsanh_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,table_row=table_row,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
panther=load('panther_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement))
sponge=load('sponge_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene))
scorpion=load('scorpion_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement))
starlord=load('starlord_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement))
natsu=load('natsu_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement))
mermaid=load('mermaid_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,replace=custom_import('dataclasses').replace,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
ox=load('ox_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,replace=custom_import('dataclasses').replace,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
hikari=load('hikari_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement))
firegod=load('firegod_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
chudu=load('chudu_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
hulu=load('hulu_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
athena=load('athena_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
hulk=load('hulk_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
baymax=load('baymax_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,table_row=table_row,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement))
timehunter=load('timehunter_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,table_row=table_row,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement))
pegasus=load('pegasus_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
phoenix=load('phoenix_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
transformer=load('transformer_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
diaochan=load('diaochan_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
thuytinh=load('thuytinh_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,prepare_displacement=melee.prepare_displacement))
superman=load('superman_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private))
medusa=load('medusa_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private))
joker=load('joker_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private))
fox=load('fox_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private))
falcon=load('falcon_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private))
wukong=load('wukong_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private))
luffy=load('luffy_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private))
edwina=load('edwina_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private))
zhaoyun=load('zhaoyun_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private))
lubu=load('lubu_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,point_at=cg.point_at,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private))
stub('borrowed_e',owner_executor=lambda arena,info:arena.actors.get(info['owner']) if info.get('borrow_session') is None else (_ for _ in ()).throw(AssertionError('Borrowing not in fixture')))
mikasa=load('mikasa_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
gilgamesh=load('gilgamesh_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
kirito=load('kirito_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
mulan=load('mulan_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
sniper=load('sniper_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
saitama=load('saitama_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
songoku=load('songoku_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
swordgod=load('swordgod_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
minion=load('minion_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
optimus=load('optimus_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
nezha=load('nezha_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
naruto=load('naruto_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
angel=load('angel_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
deadpool=load('deadpool_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
kaneki=load('kaneki_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
hades=load('hades_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
sasuke=load('sasuke_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
pumpkin=load('pumpkin_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
kurumi=load('kurumi_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
darkknight=load('darkknight_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
wolf=load('wolf_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
shadowblade=load('shadowblade_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
stonegod=load('stonegod_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
aquaman=load('aquaman_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
nightwing=load('nightwing_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
apocalypse=load('apocalypse_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
strange=load('strange_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
simayi=load('simayi_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
elsa=load('elsa_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
tsubasa=load('tsubasa_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
laclongquan=load('laclongquan_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
magneto=load('magneto_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
timegoddess=load('timegoddess_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
erlang=load('erlang_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
quanvu=load('quanvu_actions',extra=dict(_table_row=table_row,TANK_CONTACT_RADIUS=36,math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
zhuge=load('zhuge_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
noel=load('noel_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
dracula=load('dracula_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
doraemon=load('doraemon_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
caocao=load('caocao_actions',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
daredevil=load('daredevil_actions',extra=dict(heapq=heapq,math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
borrow_rules=load('borrowed_e_rules',extra=dict(math=math,D=cm.D,quantize=cm.quantize,TankActions=runtime.TankActions))
borrow_e=load('borrowed_e',extra=dict(struct=struct,lru_cache=lru_cache,TankActions=runtime.TankActions,tank_action_classes=lambda:runtime.tank_action_classes(),D=cm.D,props=cp.props))
borrow_k=load('kakashi_borrowing',extra=dict(math=math,struct=struct,TankActions=runtime.TankActions,tank_action_classes=lambda:runtime.tank_action_classes(),executor=borrow_e.executor,D=cm.D,props=cp.props,scene=cp.scene))
kakashi=load('kakashi_actions',extra=dict(BorrowedKits=borrow_k.BorrowedKits,StrangeShadow=strange.StrangeShadow,math=math,struct=struct,TankActions=runtime.TankActions,D=cm.D,quantize=cm.quantize,replace=custom_import('dataclasses').replace,HuluTurret=hulu.HuluTurret,actor_contact=cg.actor_contact,circle_contact=cg.circle_contact,rect_contact=cg.rect_contact,point_at=cg.point_at,table_row=table_row,props=cp.props,move_event=cp.move_event,scene=cp.scene,stop_move=cp.stop_move,prepare_displacement=melee.prepare_displacement,accept_water_reclip=melee.accept_water_reclip,aimed=melee.aimed,enemies=melee.enemies,in_strip=melee.in_strip,in_cone=melee.in_cone,piercing_step=melee.piercing_step,human=bp.human,private=bp.private,friendly=bp.friendly))
build=None
if with_builds:
 modules['bot_loadouts'].eligible=lambda *a:True
 load('military_rank',functions={'apply_flat','equipped','cooldown_rate'},extra=dict(D=cm.D,FLAT={1:('iAttack','iEgAtk'),3:('iCentesis','iEgCtsis'),6:('iArmor',),7:('iEgArmor',),12:('iHp',)}))
 load('crystal_combat',extra=dict(D=cm.D,eligible=lambda *a:True))
 ranks=json.loads((root/'tests'/'fixtures'/'python-frozen-build-golden.json').read_text(encoding='utf-8'))['military']
 military=next(r['expected'] for r in ranks if r['stars']==455)
 build=dict(crystals=[[4,1,'12'],[8,1,'8'],[12,1,'125'],[16,2,'-.05'],[26,1,'12'],[28,2,'.1'],[29,2,'.1']],military=military)

clock=[1000];arena=runtime.BattleArena.__new__(runtime.BattleArena)
arena.state={'room':{'map_id':101},'battle':{'scene_id':1001}};arena.human_states={};arena.clock=lambda:clock[0]
arena.geometry=bm.BattleMap(101);arena.scene_id=1001;arena.rng=random.Random(0);arena.pk=None;arena.serial=arena.event_serial=0
random_values=[.1,.9,.2,.8,.01,.99]
class RandomTape:
 def __init__(self):self.calls=0
 def choice(self,seq):return seq[min(len(seq)-1,int(self.random()*len(seq)))]
 def uniform(self,a,b):return a+(b-a)*self.random()
 def random(self):
  value=random_values[self.calls%len(random_values)];self.calls+=1;return value
if any(k in kit_names for k in ('gundam','thachsanh','panther','sponge','scorpion','starlord','natsu','mermaid','ox','hikari','firegod','chudu','hulu','athena','hulk','baymax','timehunter','pegasus','phoenix','transformer','diaochan','thuytinh','superman','medusa','joker','fox','falcon','wukong','luffy','edwina','zhaoyun','lubu','mikasa','gilgamesh','kirito','mulan','sniper','saitama','songoku','swordgod','minion','optimus','nezha','naruto','angel','deadpool','kaneki','hades','sasuke','pumpkin','kurumi','darkknight','wolf','shadowblade','stonegod','aquaman','nightwing','apocalypse','strange','simayi','elsa','tsubasa','laclongquan','magneto','timegoddess','erlang','quanvu','zhuge','noel','dracula','doraemon','caocao','daredevil','kakashi')):arena.rng=RandomTape()
arena.active_buffs={};arena.objects={};arena.pending=[];arena.bot_brains={};arena.bot_attacks=False;arena.tank_test=False
arena.actors={}
for id in (1,2):
 actor_kit=kit_names[id-1]
 info=dict(acct_id=30000000+id,name=kit_name+' '+str(id),tank_id=kit_ids[actor_kit],tank_level=6,tank_strength=0,human=True,in_room=True)
 if build:info.update(build)
 actor={'zoro':zoro.ZoroActions,'ichigo':ichigo.IchigoActions,'gundam':gundam.GundamActions,'ironman':ironman.IronManActions,'panda':panda.PandaActions,'chopper':chopper.ChopperActions,'teddy':teddy.TeddyActions,'pea':pea.PeaActions,'captain':captain.CaptainActions,'groot':groot.GrootActions,'spider':spider.SpiderActions,'ghost':ghost.GhostActions,'thor':thor.ThorActions,'pikachu':pikachu.PikachuActions,'legolas':legolas.LegolasActions,'giong':giong.GiongActions,'assassin':assassin.AssassinActions,'sontinh':sontinh.SonTinhActions,'thachsanh':thachsanh.ThachSanhActions,'panther':panther.PantherActions,'sponge':sponge.SpongeActions,'scorpion':scorpion.ScorpionActions,'starlord':starlord.StarLordActions,'natsu':natsu.NatsuActions,'mermaid':mermaid.MermaidActions,'ox':ox.OxActions,'hikari':hikari.HikariActions,'firegod':firegod.FireGodActions,'chudu':chudu.ChuDuActions,'hulu':hulu.HuluActions,'athena':athena.AthenaActions,'hulk':hulk.HulkActions,'baymax':baymax.BaymaxActions,'timehunter':timehunter.TimeHunterActions,'pegasus':pegasus.PegasusActions,'phoenix':phoenix.PhoenixActions,'transformer':transformer.TransformerActions,'diaochan':diaochan.DiaoChanActions,'thuytinh':thuytinh.ThuyTinhActions,'superman':superman.SupermanActions,'medusa':medusa.MedusaActions,'joker':joker.JokerActions,'fox':fox.FoxActions,'falcon':falcon.FalconActions,'wukong':wukong.WukongActions,'luffy':luffy.LuffyActions,'edwina':edwina.EdwinaActions,'zhaoyun':zhaoyun.ZhaoYunActions,'lubu':lubu.LuBuActions,'mikasa':mikasa.MikasaActions,'gilgamesh':gilgamesh.GilgameshActions,'kirito':kirito.KiritoActions,'mulan':mulan.MulanActions,'sniper':sniper.SniperActions,'saitama':saitama.SaitamaActions,'songoku':songoku.SongokuActions,'swordgod':swordgod.SwordGodActions,'minion':minion.MinionActions,'optimus':optimus.OptimusActions,'nezha':nezha.NezhaActions,'naruto':naruto.NarutoActions,'angel':angel.AngelActions,'deadpool':deadpool.DeadpoolActions,'kaneki':kaneki.KanekiActions,'hades':hades.HadesActions,'sasuke':sasuke.SasukeActions,'pumpkin':pumpkin.PumpkinActions,'kurumi':kurumi.KurumiActions,'darkknight':darkknight.DarkKnightActions,'wolf':wolf.WolfActions,'shadowblade':shadowblade.ShadowbladeActions,'stonegod':stonegod.StoneGodActions,'aquaman':aquaman.AquamanActions,'nightwing':nightwing.NightWingActions,'apocalypse':apocalypse.ApocalypseActions,'strange':strange.StrangeActions,'simayi':simayi.SimayiActions,'elsa':elsa.ElsaActions,'tsubasa':tsubasa.TsubasaActions,'laclongquan':laclongquan.LacLongQuanActions,'magneto':magneto.MagnetoActions,'timegoddess':timegoddess.TimeGoddessActions,'erlang':erlang.ErlangActions,'quanvu':quanvu.QuanVuActions,'zhuge':zhuge.ZhugeActions,'noel':noel.NoelActions,'dracula':dracula.DraculaActions,'doraemon':doraemon.DoraemonActions,'caocao':caocao.CaoCaoActions,'daredevil':daredevil.DaredevilActions,'kakashi':kakashi.KakashiActions}[actor_kit](arena,id,info,1 if allies else id,(444+144*(id-1),612) if allies else arena.geometry.spawn(id));arena.actors[id]=actor
runtime.tank_action_classes=lambda:{kit_ids[k]:v for k,v in {'zoro':zoro.ZoroActions,'ichigo':ichigo.IchigoActions,'gundam':gundam.GundamActions,'ironman':ironman.IronManActions,'panda':panda.PandaActions,'chopper':chopper.ChopperActions,'teddy':teddy.TeddyActions,'pea':pea.PeaActions,'captain':captain.CaptainActions,'groot':groot.GrootActions,'spider':spider.SpiderActions,'ghost':ghost.GhostActions,'thor':thor.ThorActions,'pikachu':pikachu.PikachuActions,'legolas':legolas.LegolasActions,'giong':giong.GiongActions,'assassin':assassin.AssassinActions,'sontinh':sontinh.SonTinhActions,'thachsanh':thachsanh.ThachSanhActions,'panther':panther.PantherActions,'sponge':sponge.SpongeActions,'scorpion':scorpion.ScorpionActions,'starlord':starlord.StarLordActions,'natsu':natsu.NatsuActions,'mermaid':mermaid.MermaidActions,'ox':ox.OxActions,'hikari':hikari.HikariActions,'firegod':firegod.FireGodActions,'chudu':chudu.ChuDuActions,'hulu':hulu.HuluActions,'athena':athena.AthenaActions,'hulk':hulk.HulkActions,'baymax':baymax.BaymaxActions,'timehunter':timehunter.TimeHunterActions,'pegasus':pegasus.PegasusActions,'phoenix':phoenix.PhoenixActions,'transformer':transformer.TransformerActions,'diaochan':diaochan.DiaoChanActions,'thuytinh':thuytinh.ThuyTinhActions,'superman':superman.SupermanActions,'medusa':medusa.MedusaActions,'joker':joker.JokerActions,'fox':fox.FoxActions,'falcon':falcon.FalconActions,'wukong':wukong.WukongActions,'luffy':luffy.LuffyActions,'edwina':edwina.EdwinaActions,'zhaoyun':zhaoyun.ZhaoYunActions,'lubu':lubu.LuBuActions,'mikasa':mikasa.MikasaActions,'gilgamesh':gilgamesh.GilgameshActions,'kirito':kirito.KiritoActions,'mulan':mulan.MulanActions,'sniper':sniper.SniperActions,'saitama':saitama.SaitamaActions,'songoku':songoku.SongokuActions,'swordgod':swordgod.SwordGodActions,'minion':minion.MinionActions,'optimus':optimus.OptimusActions,'nezha':nezha.NezhaActions,'naruto':naruto.NarutoActions,'angel':angel.AngelActions,'deadpool':deadpool.DeadpoolActions,'kaneki':kaneki.KanekiActions,'hades':hades.HadesActions,'sasuke':sasuke.SasukeActions,'pumpkin':pumpkin.PumpkinActions,'kurumi':kurumi.KurumiActions,'darkknight':darkknight.DarkKnightActions,'wolf':wolf.WolfActions,'shadowblade':shadowblade.ShadowbladeActions,'stonegod':stonegod.StoneGodActions,'aquaman':aquaman.AquamanActions,'nightwing':nightwing.NightWingActions,'apocalypse':apocalypse.ApocalypseActions,'strange':strange.StrangeActions,'simayi':simayi.SimayiActions,'elsa':elsa.ElsaActions,'tsubasa':tsubasa.TsubasaActions,'laclongquan':laclongquan.LacLongQuanActions,'magneto':magneto.MagnetoActions,'timegoddess':timegoddess.TimeGoddessActions,'erlang':erlang.ErlangActions,'quanvu':quanvu.QuanVuActions,'zhuge':zhuge.ZhugeActions,'noel':noel.NoelActions,'dracula':dracula.DraculaActions,'doraemon':doraemon.DoraemonActions,'caocao':caocao.CaoCaoActions,'daredevil':daredevil.DaredevilActions,'kakashi':kakashi.KakashiActions}.items()}
arena.player,arena.bot=arena.actors[1],arena.actors[2]
for actor in arena.actors.values():actor.on_spawn(clock[0])
def snapshot():
 result=[]
 for a in list(arena.actors.values()):
  if a.info.get('npc_template'):continue
  buffs=[]
  for (owner,t),(ident,end) in arena.active_buffs.items():
   if owner==a.id and end>clock[0]:buffs.append(dict(template=t,end=end,stacks=a.buff_stacks.get(t,1),caster=a.buff_sources.get(t,0)))
  result.append(dict(id=a.id,hp=str(a.hp),generation=a.generation,position=list(a.position_at(clock[0])),speed=a._speed(clock[0]),interval=a.fire_interval(clock[0]),
   cooldowns={str(k):v for k,v in a.cooldowns.items()},charges=a.space_count if a.info['tank_id'] in (10000077,10000048,10000069,10000074) else a.e_count if a.info['tank_id'] in (10000064,10000033,10000031,10000039,10000041,10000107,10000112,10000073,10000058,10000071,10000086,10000067,10000078,10000081,10000060,10000052,10000108,10000098,10000111,10000054,10000115) else a.r_count if a.info['tank_id'] in (10000029,10000008,10000047,10000103,10000085,10000035,10000049,10000076,10000040,10000114,10000106,10000056) else -1,nextCharge=a.space_next_charge if a.info['tank_id'] in (10000077,10000048,10000069,10000074) else a.e_next_charge if a.info['tank_id'] in (10000064,10000033,10000031,10000039,10000041,10000107,10000112,10000073,10000058,10000071,10000086,10000067,10000078,10000081,10000060,10000052,10000108,10000098,10000111,10000054,10000115) else a.r_next_charge if a.info['tank_id'] in (10000029,10000008,10000047,10000103,10000085,10000035,10000049,10000076,10000040,10000114,10000106,10000056) else 0,
   mp=getattr(a,'mp',0),hidden=a.info.get('untargetable',False),immune=a.info.get('damage_immune',False),
   shields=[dict(template=s.shield_id,remaining=str(s.remaining),end=s.expires_ms) for s in a.shields],
   max_hp=str(a.max_hp),
   stats={k:str(a.combat_stat(k,clock[0])) for k in ('iAttack','iEgAtk','iArmor','iEgArmor')},
   buffs=sorted(buffs,key=lambda b:b['template'])))
 for actor,row in zip((a for a in arena.actors.values() if not a.info.get('npc_template')),result):
  if actor.info['tank_id'] in (10000094,10000097,10000113,10000056,10000084,10000087,10000054,10000057,10000080,10000091,10000115,10000055):row['hotbar']=[list(struct.unpack_from('<IBbQQ',actor._cooldown(slot)[1])) for slot in (0,1,2,10)]
  if actor.info['tank_id']==10000048 and actor.has_buff(322302,clock[0]):row['charges'],row['nextCharge']=-1,0
 return result
def source_busy(a):
 if a.info["tank_id"]==10000055:return bool(a.ready or a.dash or a.vanish) or any(v.blocked("attack",clock[0]) and not runtime.TankActions.blocked(v,"attack",clock[0]) for v in a.borrowed_views())
 if a.info["tank_id"]==10000056:return False
 if a.info["tank_id"]==10000091:return bool(a.ready or a.dash or a.hostage)
 if a.info["tank_id"] in (10000113,10000087):return False
 id=a.info['tank_id']
 if id==10000114:return bool(a.ready or a.channel)
 if id in (10000072,10000083,10000111):return bool(a.ready or getattr(a,'dash',None))
 if id==10000098:return False
 if id==10000106:return bool(a.ready or a.channel)
 if id==10000040:return bool(a.dash)
 if id==10000108:return bool(a.ready or a.dash)
 if id==10000109:return bool(a.ready or a.burrow or a.attach or a.dash)
 if id==10000110:return bool(a.ready or a.dash)
 if id==10000092:return bool(a.ready or a.vanish)
 if id==10000093:return bool(a.ready or a.dash)
 if id==10000030:return bool(a.channel)
 if id in (10000052,10000095):return bool(a.ready)
 if id in (10000082,):return bool(a.ready or a._vanished())
 if id==10000044:return bool(a.ready or a.dash)
 if id==10000061:return bool(a.ready or a.sanctuary)
 if id==10000070:return bool(a.ready or a.rebirth)
 if id==10000076:return False
 if id==10000078:return bool(a.ready or a.hook)
 if id in (10000088,10000042,10000081,10000062):return False
 if id==10000096:return bool(a.ready or a.dash or a.vanish)
 if id in (10000099,10000102):return bool(a.ready or a.dash)
 if id in (10000101,10000060):return bool(a.ready)
 return getattr(a,'ready',None) is not None or (a.info['tank_id'] not in (10000112,10000058,10000066) and getattr(a,'channel',None) is not None) or (a.info['tank_id'] not in (10000053,10000104) and getattr(a,'dash',None) is not None) or getattr(a,'roll',None) is not None or getattr(a,'combo',None) is not None or getattr(a,'jump',None) is not None or getattr(a,'egg',None) is not None or getattr(a,'vanish',None) is not None or bool(getattr(a,'form',None) and a.form.get('phase')=='gathering')
traces=[]
batch79=json.loads((root/'tests/fixtures/batch79-scenarios.json').read_text(encoding='utf-8'))['kits']
actions=[]
def action(dt,owner,slot,operation='cast',value=None):
 clock[0]+=dt;arena.tick(clock[0]);a=arena.actors[owner];target=a if a.info['tank_id'] in (10000029,10000037) and slot==1 or a.info['tank_id']==10000085 and slot in (1,2) or a.info['tank_id']==10000031 and slot==10 else arena.actors[3-owner];dest=target.position_at(clock[0])
 if operation=='cast' and value is not None:
  if 'target' in value:target=arena.actors[value['target']]
  dest=tuple(value.get('aim',target.position_at(clock[0])))
 if operation=='cast':a.cast(slot,a.position_at(clock[0]),dest,target.id,clock[0])
 elif operation=='interrupt':a.interrupt(clock[0])
 elif operation=='aim':
  if a.info['tank_id']==10000096:
   assert a.vanish
   a.vanish['dest']=tuple(value)
  elif a.info['tank_id'] in (10000058,10000067):
   assert a.channel
   a.channel['dest']=tuple(value)
  elif a.info['tank_id']==10000100:
   if a.combo and a.combo['kind']=='r' and a.alive and tuple(value)!=a.position_at(clock[0]):a.combo['aim']=tuple(value)
  else:
   assert a.info['tank_id']==10000001 and a.channel
   a.channel['dest']=tuple(value)
 elif operation=='damage':target.damage(cm.D(value['raw']),clock[0],target=a,school=value['school'])
 elif operation=='buff':target._buff(value,clock[0],a.id)
 elif operation=='move':a.handle(501,struct.pack('<HHBI',*a.position_at(clock[0]),value,arena.scene_id))
 elif operation=='place':a.position,a.motion=tuple(value),None  # Fixture arrangement, not a network command.
 elif operation=='remove':a.remove_buff(value,clock[0])
 elif operation=='motion':a._set_motion(a.position_at(clock[0]),tuple(value['dest']),value['speed'],clock[0])
 elif operation!='advance':raise AssertionError(operation)
 traces.append(dict(time=clock[0],actor=owner,slot=slot,target=target.id,aim=list(dest),operation=operation,value=value,expected=snapshot()))
 if summons or any(k in batch79 or k in ['laclongquan', 'magneto', 'timegoddess', 'quanvu', 'zhuge', 'erlang', 'noel', 'dracula', 'doraemon', 'caocao', 'daredevil', 'kakashi'] for k in kit_names):
  traces[-1]['npcs']=[dict(template=a.info['npc_template'],owner=a.info['owner'],camp=a.camp,hp=str(a.hp),max_hp=str(a.max_hp),position=list(a.position_at(clock[0])),stats={k:str(a.combat_stat(k,clock[0])) for k in ('iAttack','iEgAtk','iArmor','iEgArmor')},buffs=sorted([dict(template=t,end=end,stacks=a.buff_stacks.get(t,1),caster=0 if a.buff_sources.get(t)==a.id else a.buff_sources.get(t)) for (owner,t),(_,end) in arena.active_buffs.items() if owner==a.id and end>clock[0]],key=lambda b:b['template'])) for a in arena.actors.values() if a.info.get('npc_template') and a.alive]
 traces[-1]['objects']=sorted((dict(template=f[1],position=[f[2],f[3]],camp=f[5],owner=f[7]) for f in (struct.unpack_from('<IIhhiBiIiH',bytes.fromhex(v)) for v in arena.objects.values())),key=lambda o:(o['template'],o['owner'],*o['position']))
 if any(k in kit_names for k in ('gundam','thachsanh','panther','sponge','scorpion','starlord','natsu','mermaid','ox','hikari','firegod','chudu','hulu','athena','hulk','baymax','timehunter','pegasus','phoenix','transformer','diaochan','thuytinh','superman','medusa','joker','fox','falcon','wukong','luffy','edwina','zhaoyun','lubu','mikasa','gilgamesh','kirito','mulan','sniper','saitama','songoku','swordgod','minion','optimus','nezha','naruto','angel','deadpool','kaneki','hades','sasuke','pumpkin','kurumi','darkknight','wolf','shadowblade','stonegod','aquaman','nightwing','apocalypse','strange','simayi','elsa','tsubasa','laclongquan','magneto','timegoddess','erlang','quanvu','zhuge','noel','dracula','doraemon','caocao','daredevil','kakashi')):traces[-1]['random_calls']=arena.rng.calls
 if all(k in ('gundam','ironman','panda','thor','pikachu','legolas','giong','assassin','sontinh','thachsanh','panther','sponge','scorpion','starlord','natsu','mermaid','ox','hikari','firegod','chudu','hulu','athena','hulk','baymax','timehunter','pegasus','phoenix','transformer','diaochan','thuytinh','superman','medusa','joker','fox','falcon','wukong','luffy','edwina','zhaoyun','lubu','mikasa','gilgamesh','kirito','mulan','sniper','saitama','songoku','swordgod','minion','optimus','nezha','naruto','angel','deadpool','kaneki','hades','sasuke','pumpkin','kurumi','darkknight','wolf','shadowblade','stonegod','aquaman','nightwing','apocalypse','strange','simayi','elsa','tsubasa','laclongquan','magneto','timegoddess','erlang','quanvu','zhuge','noel','dracula','doraemon','caocao','daredevil','kakashi') for k in kit_names):traces[-1]['ready']=[source_busy(a) for a in arena.actors.values() if not a.info.get('npc_template')]
# Fixed order exercises E windup/scatter/marks, R reflection, Space recharge and repeated lifetimes.
sequence=[(1,1,1),(60,1,0),(700,1,2),(10,2,10),(1000,2,2),(600,1,0),(900,2,0),(1200,1,2),(1100,2,1),(60,2,0),(800,2,2),(2500,1,0),(3000,1,1),(60,1,0)] if kit_name=='zoro' else [
 (1,1,2),(60,1,10),(200,1,1),(60,1,0),(200,1,2),(400,2,2),(60,2,10),(500,2,1),(60,2,0),(600,2,2),(500,1,0),(400,1,1),(60,1,0),(600,2,0),(2500,1,10),(1000,2,10),(9000,1,0),(8000,1,2)]
if kit_name=='gundam':sequence=[(1,1,0),(460,1,0),(460,1,0),(460,1,0),(1,2,1),(500,1,1),(500,2,0),(500,1,0),
 (500,2,2),(250,2,0),(250,1,0),(500,1,2),(550,2,0),(500,1,10),(1000,2,10),(1000,1,0),(3000,2,1),(9000,1,2)]
if kit_name=='ironman':sequence=[(1,1,1),(250,2,10),(250,1,0),(250,2,1),(500,1,10),(500,2,0),(1500,1,2),(250,2,0),
 (250,1,0),(500,2,2),(250,1,2),(500,2,0),(1000,2,2),(1000,1,0),(2500,2,10),(500,1,1),(1000,2,0),(18000,1,2)]
if kit_name=='panda':sequence=[(1,1,2),(250,2,10),(100,1,1),(250,2,1),(250,1,0),(500,2,2),(500,1,10),(250,2,0),
 (500,1,0),(1000,2,0),(1000,1,1),(1000,2,10),(1500,1,0),(1500,2,1),(5000,1,0),(5000,2,2),(9000,1,2),(1000,2,0)]
if kit_name=='panda-gundam':sequence=[(1,1,2),(150,2,1),(100,2,0),(250,1,1),(250,2,0),(500,1,0),(500,2,2),(100,1,10),
 (450,1,0),(500,2,10),(1000,1,0),(1000,2,1),(2000,1,1),(5000,2,0),(10000,1,2),(1000,2,1),(1000,1,0),(500,2,0)]
if kit_name in ('chopper','chopper-panda'):sequence=[(1,1,10),(500,2,0),(500,1,0),(500,1,1),(500,2,2),(500,1,2),(500,2,0),(1500,1,10),
 (1000,2,1),(1000,1,0),(2000,1,1),(500,2,10),(1000,1,10),(500,2,0),(10000,1,2),(5000,2,0),(5000,1,0),(1000,2,10)]
if kit_name in ('teddy','teddy-chopper'):sequence=[(1,1,2),(250,2,0),(250,1,0),(500,2,2),(500,1,0),(500,2,0),(500,1,1),(500,2,1),
 (500,1,0),(1000,2,0),(5000,1,0),(5000,2,1),(10000,1,2),(500,2,0),(500,1,0),(1000,2,2),(1000,1,1),(500,2,0)]
if kit_name in ('pea','pea-panda'):sequence=[(1,1,1),(250,2,0),(750,1,2),(50,1,0),(50,1,0),(100,2,2),(200,1,0),(500,1,10),
 (500,2,0),(1000,1,1),(1000,1,0),(2500,2,1),(2500,1,2),(1000,2,0),(2000,1,10),(5000,1,0),(20000,1,2),(1000,2,0)]
if kit_name in ('captain','captain-pea'):sequence=[(1,1,1),(200,2,0),(500,1,2),(500,2,1),(500,1,0),(500,2,2),(500,1,10),(500,2,0),
 (1000,1,1),(1000,2,0),(1000,1,0),(1000,2,10),(500,1,0),(2500,2,0),(5000,1,1),(5000,2,1),(18000,1,2),(500,2,0)]
if kit_name in ('groot','groot-captain'):sequence=[(1,1,2),(500,2,0),(500,1,10),(500,1,1),(500,2,2),(500,1,0),(500,2,0),(1000,1,0),
 (500,2,1),(1000,1,0),(500,2,10),(1000,1,1),(5000,1,0),(5000,2,0),(15000,1,2),(1000,2,0),(500,1,10),(2000,2,1)]
if kit_name in ('spider','spider-groot'):sequence=[(1,1,10),(200,2,0),(400,1,0),(300,1,1),(500,2,2),(100,1,2),(100,1,10),(500,2,10),
 (500,1,0),(700,1,1),(500,2,1),(1500,1,10),(1000,1,0),(3000,1,1),(5000,1,10),(5000,2,2),(16000,1,2),(1000,2,0)]
if kit_name in ('ghost','ghost-spider'):sequence=[(1,1,1),(400,1,2),(250,2,0),(500,1,0),(500,2,1),(500,1,10),(500,2,2),(500,1,1),
 (1000,2,0),(1000,1,0),(1000,2,10),(1500,1,0),(5000,1,1),(5000,2,0),(16000,1,2),(1000,2,1),(1000,1,10),(500,2,0)]
if kit_name in ('thor','thor-ghost'):sequence=[(1,1,1),(250,2,0),(250,1,0),(500,1,2),(500,2,1),(500,1,10),(500,2,2),(2000,1,1),
 (500,2,0),(1000,1,0),(500,2,10),(1500,1,0),(5000,1,1),(5000,2,0),(16000,1,2),(1000,2,1),(1000,1,10),(500,2,0)]
if kit_name in ('pikachu','pikachu-thor'):sequence=[(1,1,10),(250,2,1),(250,1,0),(500,1,1),(500,2,2),(500,1,2),(500,2,0),(1000,1,10),
 (500,1,0),(500,2,10),(1000,1,0),(1000,2,1),(5000,1,10),(5000,2,0),(16000,1,2),(1000,2,1),(1000,1,10),(500,2,0)]
if kit_name in ('legolas','legolas-pikachu'):sequence=[(1,1,0),(1000,1,0),(1000,1,0),(500,1,1),(500,2,1),(500,1,2),(500,2,2),(1000,1,10),
 (500,1,1),(1000,2,10),(1000,1,0),(1000,2,1),(5000,1,1),(5000,2,0),(16000,1,10),(1000,2,1),(1000,1,2),(500,2,0)]
if kit_name in ('giong','giong-legolas'):sequence=[(1,1,0),(1000,1,0),(1000,1,0),(500,1,1),(500,2,1),(500,1,2),(500,2,2),(2000,1,10),
 (500,1,0),(500,1,0),(1000,1,0),(1000,2,1),(5000,1,1),(5000,2,0),(16000,1,2),(1000,2,1),(1000,1,10),(500,2,0)]
if kit_name in ('assassin','assassin-giong'):sequence=[(1,1,1),(1000,1,0),(500,1,2),(500,1,2),(600,2,0),(500,1,10),(500,1,0),(1000,2,1),
 (1000,1,2),(500,1,2),(1000,1,0),(1000,2,2),(5000,1,1),(5000,2,0),(16000,1,10),(1000,2,1),(1000,1,2),(500,2,0)]
if kit_name in ('sontinh','sontinh-assassin'):sequence=[(1,1,1),(500,1,0),(500,2,1),(500,1,10),(500,1,2),(3000,1,0),(500,2,2),(500,2,2),
 (1000,1,0),(1000,2,0),(1000,1,10),(5000,1,0),(5000,2,10),(5000,1,1),(16000,1,2),(3000,1,0),(1000,2,0),(500,1,10)]
if kit_name in ('thachsanh','thachsanh-sontinh'):sequence=[(1,1,2),(500,1,0),(500,2,1),(500,1,1),(500,1,10),(500,2,0),(1000,1,0),(1000,2,2),
 (3000,1,0),(1000,2,0),(1000,1,1),(3000,1,0),(5000,2,10),(5000,1,10),(16000,1,2),(500,1,0),(1000,2,0),(500,1,1)]
if kit_name in ('panther','panther-thachsanh'):sequence=[(1,1,1),(500,2,0),(500,1,10),(500,2,2),(1000,1,0),(1000,2,1),(1000,1,2),(500,2,0),
 (3000,1,0),(1000,2,10),(5000,1,1),(500,2,0),(5000,1,10),(1000,2,1),(16000,1,2),(1000,2,0),(4000,1,0),(1000,2,0)]
if kit_name in ('sponge','sponge-panther'):sequence=[(1,1,1),(1000,1,2),(500,2,0),(1000,1,0),(1000,2,1),(1000,1,0),(2000,2,10),(1000,1,1),
 (3000,1,0),(1000,2,2),(5000,1,2),(1000,2,0),(5000,1,1),(1000,2,0),(16000,1,2),(1000,2,1),(4000,1,0),(1000,2,0)]
if kit_name in ('scorpion','scorpion-sponge'):sequence=[(1,1,1),(100,1,0),(500,2,0),(1000,1,10),(1500,1,2),(500,2,2),(1000,1,0),(1000,1,2),(1000,2,1),(1000,1,0),(5000,1,10),(5000,2,0),(1000,1,1),(1000,1,0),(16000,1,2),(1000,2,2),(1000,1,0),(1000,2,0)]
if kit_name in ('starlord','starlord-scorpion'):sequence=[(1,1,0),(1000,1,0),(500,1,1),(500,2,1),(500,1,2),(500,2,10),(1000,1,0),(1000,2,2),(3000,1,10),(1000,2,0),(5000,1,1),(5000,2,0),(1000,1,0),(1000,2,1),(16000,1,2),(1000,2,0),(1000,1,10),(1000,2,0)]
if kit_name in ('natsu','natsu-starlord'):sequence=[(1,1,2),(500,1,1),(500,2,0),(1000,1,10),(1000,2,1),(1000,1,0),(1000,1,1),(1000,2,2),(3000,1,0),(1000,2,10),(5000,1,1),(5000,2,0),(1000,1,10),(1000,2,1),(16000,1,2),(1000,1,1),(1000,1,10),(1000,2,0)]
if kit_name in ('mermaid','mermaid-natsu'):sequence=[(1,1,1),(1000,1,10),(500,2,0),(500,1,0),(1000,2,1),(1000,1,2),(1000,2,2),(1000,1,0),(3000,1,10),(1000,2,10),(5000,1,1),(5000,2,0),(1000,1,0),(1000,2,1),(16000,1,2),(1000,2,0),(1000,1,10),(1000,2,0)]
if kit_name in ('ox','ox-mermaid'):sequence=[(1,1,1),(1000,2,0),(1000,1,2),(1500,2,1),(500,1,10),(1000,1,0),(1000,2,2),(1000,1,10),(3000,1,0),(1000,2,10),(5000,1,1),(5000,2,0),(1000,1,0),(1000,2,1),(16000,1,2),(1000,2,0),(1000,1,10),(1000,2,0)]
if kit_name in ('hikari','hikari-ox'):sequence=[(1,1,1),(500,1,10),(1000,2,0),(1000,1,2),(1000,2,1),(1000,1,0),(2000,2,2),(2000,1,1),(3000,1,10),(2000,2,10),(5000,1,0),(5000,2,0),(1000,1,1),(1000,2,1),(16000,1,2),(4000,2,0),(1000,1,10),(1000,2,0)]
if kit_name in ('firegod','firegod-hikari'):sequence=[(1,1,10),(500,1,0),(1000,1,0),(1000,1,0),(500,2,1),(1000,1,1),(1500,2,0),(1000,1,2),(3000,1,0),(2000,2,10),(5000,1,10),(1000,1,0),(1000,1,0),(1000,1,0),(16000,1,2),(4000,2,0),(1000,1,1),(1000,2,0)]
if kit_name in ('chudu','chudu-firegod'):sequence=[(1,1,1),(500,1,10),(1000,2,0),(1000,1,2),(1000,2,1),(1000,1,10),(2000,1,1),(2000,1,0),(3000,1,10),(2000,2,10),(5000,1,10),(5000,2,0),(1000,1,1),(1000,2,1),(16000,1,2),(4000,1,10),(1000,1,10),(1000,2,0)]
if kit_name in ('hulu','hulu-chudu'):sequence=[(1,1,1),(500,1,2),(500,1,0),(500,1,10),(500,2,1),(1000,1,0),(2000,2,2),(2000,1,1),(3000,1,2),(2000,2,10),(5000,1,0),(5000,2,0),(1000,1,1),(1000,2,1),(16000,1,2),(4000,2,0),(1000,1,0),(1000,2,0)]
if kit_name in ('athena','athena-hulu'):sequence=[(1,1,1),(500,1,2),(1000,1,10),(1000,2,1),(1000,1,0),(2000,2,2),(2000,1,10),(3000,1,1),(2000,2,0),(5000,1,2),(5000,2,10),(1000,1,10),(1000,2,0),(16000,1,1),(4000,1,0),(1000,1,10),(1000,2,0),(1000,1,0)]
if kit_name in ('hulk','hulk-athena'):sequence=[(1,1,2),(500,1,1),(500,2,0),(1000,1,10),(1000,2,1),(1000,1,0),(2000,2,2),(2000,1,1),(3000,1,10),(2000,2,10),(5000,1,0),(5000,2,0),(1000,1,1),(1000,2,1),(16000,1,2),(4000,2,0),(1000,1,10),(1000,2,0)]
if kit_name in ('baymax','baymax-hulk'):sequence=[(1,1,1),(500,1,0),(1000,2,1),(1000,1,1),(1000,2,2),(1000,1,2),(2000,2,0),(2000,1,10),(3000,1,0),(2000,2,10),(5000,1,1),(5000,2,0),(1000,1,0),(1000,2,1),(16000,1,2),(4000,2,0),(1000,1,1),(1000,2,0)]
if kit_name in ('timehunter','timehunter-baymax'):sequence=[(1,1,1),(500,1,10),(1000,2,1),(500,1,10),(1000,2,2),(1000,1,2),(2000,2,0),(2000,1,0),(3000,1,1),(2000,2,10),(5000,1,10),(500,1,10),(1000,1,0),(1000,2,1),(16000,1,2),(4000,2,0),(1000,1,1),(1000,2,0)]
if kit_name in ('pegasus','pegasus-timehunter'):sequence=[(1,1,10),(500,2,0),(500,1,1),(1000,1,1),(500,2,1),(1000,1,2),(2000,2,2),(1000,1,0),(3000,1,10),(2000,2,10),(5000,1,1),(1500,1,1),(1000,1,0),(1000,2,1),(16000,1,2),(4000,2,0),(1000,1,10),(1000,2,0)]
if kit_name in ('phoenix','phoenix-pegasus'):sequence=[(1,1,1),(1000,1,1),(1000,2,0),(1000,1,10),(1000,2,1),(1000,1,2),(3000,2,2),(1000,1,0),(3000,1,1),(2000,2,10),(5000,1,0),(5000,2,0),(1000,1,1),(1000,2,1),(16000,1,2),(4000,2,0),(1000,1,10),(1000,2,0)]
if kit_name in ('transformer','transformer-phoenix'):sequence=[(1,1,1),(500,1,10),(1000,1,2),(1000,2,1),(1000,1,0),(2000,2,2),(2000,1,10),(3000,1,1),(2000,2,0),(5000,1,2),(5000,2,10),(1000,1,10),(1000,2,0),(16000,1,1),(4000,1,0),(1000,1,10),(1000,2,0),(1000,1,0)]
if kit_name in ('diaochan','diaochan-phoenix'):sequence=[(1,1,2),(1000,1,1),(1000,2,0),(1000,1,10),(1000,2,1),(1000,1,2),(3000,2,2),(1000,1,0),(3000,1,1),(2000,2,10),(5000,1,0),(5000,2,0),(1000,1,2),(1000,2,1),(16000,1,2),(4000,2,0),(1000,1,10),(1000,2,0)]
if kit_name in ('thuytinh','thuytinh-diaochan'):sequence=[(1,1,1),(500,1,0),(1000,2,0),(1000,1,10),(1000,2,1),(1000,1,2),(3000,2,2),(1000,1,0),(3000,1,1),(2000,1,1),(5000,1,0),(5000,2,0),(1000,1,10),(1000,2,1),(16000,1,2),(4000,2,0),(1000,1,10),(1000,2,0)]
if borrow:
 assert kit_names[0]=='kakashi' and kit_names[1]!='kakashi'
 for cycle in range(3):
  action(35000 if cycle else 0,1,0,'advance')
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612])
  action(1,1,1);action(1,1,1,value={"target":1} if kit_names[1]=="hulu" else None)
  for delay in (20,30,100,200,400,800):action(delay,1,1,value={"target":1} if kit_names[1]=="hulu" else None)
  action(0,1,0);action(1000,1,0);action(1000,1,0)
  action(0,1,0,'damage',{'raw':'200','school':'energy'})
  action(1000,1,0,'advance');action(4000,1,0,'advance');action(10000,1,0,'advance')
  action(0,1,0,'damage',{'raw':'1000000','school':'true'});action(100,1,0,'advance');action(0,1,0,'remove',330132)
  action(0,1,0,'damage',{'raw':'1000000','school':'true'});action(2100,1,0,'advance')
elif summons:
 assert kit_name in ('hulu','joker','minion')
 action(0,1,0,'place',[444,612]);action(0,2,0,'place',[636,612]);action(1,1,1 if kit_name=='minion' else 10)
 for i in range(1,14):action(1000,1,0,'advance')
 action(0,1,1 if kit_name=='minion' else 10);action(1000,2,0);action(1000,1,0,'advance');action(9000,1,0,'advance')
elif edge and kit_name in [p[0] for p in json.loads((root/'tests/fixtures/batch91-plan.json').read_text(encoding='utf-8'))]:
 action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612])
 action(1,1,1);action(25,1,0,'interrupt');action(2000,1,0,'advance')
 action(10000,1,1);action(50,1,0,'advance');action(500,1,1);action(1000,1,0)
 action(0,1,2);action(100,1,0,'advance');action(1000,1,2);action(3000,1,0,'advance')
 action(0,1,10);action(100,1,0,'advance');action(1500,1,0,'advance')
 action(0,1,0,'damage',{'raw':'500','school':'energy'})
 action(0,1,0,'buff',301204);action(1000,1,0,'advance');action(10000,1,0,'advance')
 action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612])
 action(0,1,1);action(20,1,0,'damage',{'raw':'1000000','school':'true'})
 action(0,1,0,'remove',330132);action(0,1,0,'damage',{'raw':'1000000','school':'true'})
 action(2100,1,0,'advance');action(31000,1,0,'advance');action(0,1,1);action(10000,1,0,'advance')
elif edge:
 assert kit_name in ('gundam','ironman','panda','chopper','teddy','pea','captain','groot','spider','ghost','thor','pikachu','legolas','giong','assassin','sontinh','thachsanh','panther','sponge','scorpion','starlord','natsu','mermaid','ox','hikari','firegod','chudu','hulu','athena','hulk','baymax','timehunter','pegasus','phoenix','transformer','diaochan','thuytinh','superman','medusa','joker','fox','falcon','wukong','luffy','edwina','zhaoyun','lubu','mikasa','gilgamesh','kirito','mulan','sniper','saitama','songoku','swordgod','minion','optimus','nezha','naruto','angel','deadpool','kaneki','hades','sasuke','pumpkin','kurumi','darkknight','wolf','shadowblade','stonegod','aquaman','nightwing','apocalypse','strange','simayi','elsa','tsubasa','laclongquan','magneto','timegoddess','erlang','quanvu','zhuge','noel','dracula','doraemon','caocao','daredevil','kakashi')
 if kit_name in batch79:
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612])
  for row in batch79[kit_name]['edge']:action(*row)
  action(5000,1,0,'advance')
  for _ in range(8):action(1,1,0,'damage',{'raw':'1000000','school':'true'})
  action(2500,1,0,'advance');action(0,1,0,'move',3);action(1000,1,0,'advance')
 elif kit_name in ('mikasa', 'gilgamesh', 'kirito', 'mulan', 'sniper', 'saitama', 'songoku', 'swordgod', 'minion', 'optimus'):
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612])
  if kit_name=='mikasa':
   action(1,1,1);action(400,1,0,'advance');action(0,1,2);action(1500,1,2);action(0,1,10);action(150,1,0,'advance');action(0,1,0,'damage',{'raw':'1000','school':'energy'});action(4000,1,0,'advance');action(7000,1,10);action(50,1,0,'interrupt');action(150,1,0,'advance')
  elif kit_name=='gilgamesh':
   action(1,1,1);action(300,1,0,'advance');action(0,1,2);action(100,1,0,'interrupt');action(299,1,0,'advance');action(100,1,0,'advance');action(500,1,0,'interrupt');action(3000,1,0,'advance');action(25000,1,2);action(4300,1,0,'advance');action(0,1,10)
  elif kit_name=='kirito':
   action(1,1,0,'damage',{'raw':'1000000','school':'true'});action(3000,1,0,'advance');action(0,1,2);action(500,1,0,'advance');action(0,1,0,'aim',[444,900]);action(1000,1,0,'advance');action(0,1,10);action(50,1,0,'advance');action(400,1,0,'advance');action(100,1,0,'advance');action(0,1,1);action(300,1,0,'advance')
  elif kit_name=='mulan':
   action(1,1,2);action(1000,1,0,'advance');action(0,1,2);action(0,1,0,'interrupt');action(0,1,10);action(500,1,0,'advance');action(0,1,10);action(1000,1,0,'advance');action(6000,1,1);action(1500,1,0,'advance');action(20000,1,2);action(3000,1,0,'advance')
  elif kit_name=='sniper':
   action(1600,1,0,'advance');action(0,1,0);action(2000,1,2);action(0,1,0);action(50,1,0,'advance');action(1250,1,0);action(50,1,0,'advance');action(1250,1,0);action(100,1,0,'advance');action(0,1,10);action(100,1,0,'advance');action(2000,1,0,'move',3);action(16000,1,0,'advance')
  elif kit_name=='saitama':
   action(1,1,0,'damage',{'raw':'3000','school':'true'});action(0,1,2);action(1000,1,0,'advance');action(0,1,2);action(500,1,0,'advance');action(0,1,10);action(300,1,0,'advance');action(6000,1,1);action(100,1,0,'advance');action(500,1,0,'advance');action(16000,1,2);action(3000,1,0,'advance')
  elif kit_name=='songoku':
   action(1,1,1);action(500,1,0,'interrupt');action(500,1,0,'advance');action(0,1,2);action(1000,1,0,'advance');action(0,2,0,'place',[1188,804]);action(12000,1,0,'advance');action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(6000,1,1);action(0,2,0,'damage',{'raw':'1000000','school':'true'});action(1000,1,0,'advance')
  elif kit_name=='swordgod':
   action(1,1,10);action(0,1,1);action(25,1,0,'interrupt');action(1000,1,0,'advance');action(2000,1,0,'move',3);action(1000,1,0,'advance');action(0,1,2);action(0,1,1);action(50,1,0,'advance');action(1500,1,0,'advance');action(0,1,0,'buff',301204);action(10000,1,10)
  elif kit_name=='minion':
   action(1,1,1);action(1000,1,1);action(1000,1,1);action(0,1,2);action(1000,1,0,'advance');action(3000,1,0,'advance');action(0,1,10);action(100,1,0,'interrupt');action(3000,1,10);action(600,1,0,'advance');action(20000,1,0,'advance')
  elif kit_name=='optimus':
   action(1,1,0,'damage',{'raw':'100','school':'true'});action(0,1,10);action(500,1,0,'advance');action(0,1,1);action(500,1,0,'advance');action(1000,1,0,'advance');action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(1,1,0,'damage',{'raw':'1','school':'true'});action(0,1,2);action(500,1,0);action(1000,1,0);action(8000,1,0,'advance')
 elif kit_name in ('superman','medusa','joker','fox','falcon','wukong','luffy','edwina','zhaoyun','lubu'):
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612])
  if kit_name=='superman':
   action(1,1,1);action(100,1,0,'advance');action(0,1,0,'interrupt');action(1000,1,0,'advance');action(0,2,0,'place',[588,612]);action(0,1,0,'place',[444,612]);action(0,1,2);action(1000,1,0,'advance');action(1000,1,0,'advance')
  elif kit_name=='medusa':
   action(1,1,1);action(1500,1,1);action(1500,1,1);action(1000,1,0,'advance');action(0,1,2);action(500,1,0,'advance');action(0,1,0,'aim',[924,612]);action(1000,1,0,'advance');action(0,1,0,'interrupt');action(0,1,10);action(100,1,0,'interrupt');action(500,1,0,'advance')
  elif kit_name=='joker':
   action(1,1,10);action(500,1,0,'advance');action(1500,1,0,'advance');action(0,1,2);action(1000,1,0,'advance');action(0,2,0,'motion',{'dest':[924,612],'speed':240});action(3000,1,0,'advance');action(0,1,1);action(1000,1,0,'advance')
  elif kit_name=='fox':
   action(1,1,1);action(1500,1,1);action(1500,1,1);action(0,1,10);action(1000,1,0,'advance');action(0,1,2);action(25,1,0,'interrupt');action(1500,1,2);action(50,1,0,'advance');action(3000,1,0,'advance');action(10000,1,0,'advance')
  elif kit_name=='falcon':
   action(1,1,2);action(1000,1,0);action(1000,1,0);action(1000,1,0);action(1000,1,0);action(1000,1,0);action(0,1,1);action(100,1,0,'interrupt');action(500,1,0,'advance');action(6000,1,1);action(450,1,0,'advance');action(0,1,10);action(6000,1,0,'advance')
  elif kit_name=='wukong':
   action(1,1,1);action(100,1,0);action(10,1,0,'advance');action(0,1,10);action(100,1,0,'advance');action(0,1,2);action(100,1,0,'interrupt');action(600,1,0,'advance');action(1000,1,0);action(10,1,0,'advance')
  elif kit_name=='luffy':
   action(1,1,1);action(500,1,0,'advance');action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(0,1,2);action(400,1,0,'advance');action(0,1,0,'interrupt');action(600,1,0,'advance');action(0,1,0,'damage',{'raw':'1000000','school':'true'});action(5000,1,0,'advance');action(30000,1,0,'damage',{'raw':'1000000','school':'true'})
  elif kit_name=='edwina':
   action(1,1,1);action(1000,1,0,'advance');action(0,1,1);action(0,1,2);action(100,1,0,'interrupt');action(400,1,0,'advance');action(0,1,10);action(1000,1,0,'advance');action(1000,1,0,'damage',{'raw':'1000000','school':'true'});action(5000,1,0,'advance')
  elif kit_name=='zhaoyun':
   action(1,1,2);action(100,1,0,'advance');action(1000,1,0,'advance');action(0,1,10);action(200,1,0,'advance');action(0,1,0,'aim',[924,612]);action(200,1,0,'advance');action(0,1,0,'interrupt');action(600,1,1);action(100,1,0,'interrupt');action(0,1,0,'damage',{'raw':'1000','school':'true'});action(1000,1,0,'advance')
  elif kit_name=='lubu':
   action(1,1,1);action(50,1,0,'advance');action(0,1,1);action(0,1,0);action(1000,1,10);action(1000,1,2);action(100,1,0,'interrupt');action(1000,1,0,'advance');action(26000,1,2);action(1000,1,0,'advance')
 elif kit_name=='ironman':
  action(1,1,2);action(1000,1,0,'advance');action(0,1,0,'aim',[-1000,2000]);action(400,1,0,'advance');action(0,1,2)
 elif kit_name=='gundam':
  action(1,1,2);action(100,1,0,'interrupt');action(600,1,0,'advance');action(0,1,1)
 elif kit_name=='panda':
  action(1,1,2);action(100,1,0,'advance');action(0,1,0,'damage',{'raw':'200','school':'energy'});action(500,1,0,'advance')
 elif kit_name=='chopper':action(1,1,2);action(500,1,1)
 elif kit_name=='pea':
  action(1,1,1);action(1000,1,10);action(1500,1,0,'advance');action(1000,1,2)
  action(3000,1,0,'advance');action(0,1,0,'move',3);action(3000,1,0,'advance')
 elif kit_name=='captain':action(1,1,2);action(100,1,0,'interrupt');action(1000,1,1);action(500,1,0,'move',3)
 elif kit_name=='hulu':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(0,1,0,'damage',{'raw':'1000','school':'true'});action(1,1,1);action(1200,1,0,'advance');action(0,1,0,'remove',311201);action(1200,1,0,'advance');action(0,1,2);action(0,1,0,'damage',{'raw':'1000000','school':'true'});action(4100,1,0,'advance')
 elif kit_name=='athena':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,1);action(25,1,0,'interrupt');action(9000,1,1);action(50,1,0,'advance');action(0,1,0,'damage',{'raw':'500','school':'true'});action(0,1,2);action(0,1,0,'damage',{'raw':'1000000','school':'true'});action(3000,1,0,'advance');action(0,1,10)
 elif kit_name=='hulk':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,1);action(25,1,0,'interrupt');action(10000,1,2);action(1000,1,0,'damage',{'raw':'1000','school':'physical'});action(7000,1,0,'advance');action(1000,1,1);action(1000,1,10)
 elif kit_name=='baymax':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(0,1,0,'damage',{'raw':'3000','school':'true'});action(1,1,1);action(500,1,0,'advance');action(0,1,0,'remove',347214);action(1000,1,0,'advance');action(0,1,1);action(500,1,0,'advance')
 elif kit_name=='timehunter':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,1);action(100,1,0,'damage',{'raw':'500','school':'true'});action(0,1,0,'place',[780,804]);action(3400,1,0,'advance');action(0,1,10);action(300,1,10);action(50,1,0,'advance');action(3450,1,0,'advance');action(0,1,2);action(200,1,0,'advance');action(300,1,0,'interrupt');action(3300,1,0,'advance')
 elif kit_name=='pegasus':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,1);action(500,1,1);action(500,1,1);action(300,1,0,'advance');action(0,1,2);action(100,1,0,'interrupt');action(21000,1,2);action(3000,1,10)
 elif kit_name=='phoenix':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,2);action(100,1,0,'damage',{'raw':'3000','school':'true'});action(2500,1,0,'advance');action(0,1,1);action(1000,1,1);action(1000,1,0,'advance');action(25000,1,2);action(2500,1,0,'advance')
 elif kit_name=='transformer':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,2);action(50,1,0,'interrupt');action(20000,1,1);action(500,1,10);action(500,1,2);action(1100,1,0,'advance')
 elif kit_name=='diaochan':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,2);action(1000,1,10);action(500,1,0,'advance');action(0,2,0,'remove',348402);action(1500,1,2);action(6000,1,0,'advance')
 elif kit_name=='thuytinh':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[924,612]);action(1,1,1);action(1,2,0);action(1000,1,0,'advance');action(0,1,1);action(0,1,0,'damage',{'raw':'1000000','school':'true'});action(2000,1,0,'advance');action(0,1,2);action(5000,1,0,'advance')
 elif kit_name=='chudu':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,10);action(100,1,0,'interrupt');action(6100,1,10);action(400,1,0,'advance');action(0,1,1);action(300,1,2);action(1500,1,0,'advance');action(1000,1,10);action(9000,1,0,'advance')
 elif kit_name=='firegod':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,1);action(100,1,0,'interrupt');action(8100,1,1);action(900,1,0,'advance');action(0,1,2);action(2100,1,0,'advance');action(0,1,10);action(1000,1,0);action(1000,1,0);action(1000,1,0)
 elif kit_name=='hikari':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,2);action(100,1,0,'interrupt');action(8100,1,2);action(4100,1,0,'advance');action(0,1,10);action(1000,1,1)
 elif kit_name=='mermaid':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,1);action(0,1,0,'damage',{'raw':'1000000','school':'true'});action(1000,1,0,'advance')
  action(2000,1,2);action(100,1,0,'interrupt');action(26000,1,2);action(600,1,10)
 elif kit_name=='ox':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,1);action(500,1,0,'advance');action(1000,1,0,'damage',{'raw':'500','school':'physical'})
  action(3500,1,0,'advance');action(0,1,2);action(100,1,0,'interrupt');action(6000,1,2);action(1100,1,10)
 elif kit_name=='scorpion':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,10);action(1500,1,2);action(1000,1,0,'advance');action(5000,1,0,'advance')
 elif kit_name=='starlord':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,2);action(100,1,0,'interrupt');action(3500,1,0,'advance')
  action(0,1,10);action(25,1,0,'interrupt');action(9000,1,10);action(600,1,0,'advance')
 elif kit_name=='natsu':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,2);action(0,1,1);action(50,1,0,'interrupt');action(1000,1,10)
  action(50,1,0,'interrupt');action(10000,1,1);action(500,1,0,'advance')
 elif kit_name=='panther':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,1);action(100,1,0,'advance');action(0,1,0,'interrupt')
  action(9000,1,10);action(500,1,0,'aim',[-1000,2000]);action(1000,1,0,'advance');action(0,1,2);action(4500,1,0,'advance')
 elif kit_name=='sponge':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,1);action(1000,1,2);action(1000,1,0,'advance')
  action(0,1,0,'damage',{'raw':'1000000','school':'true'});action(9000,1,0,'advance');action(20000,1,2)
 elif kit_name=='thachsanh':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[516,612]);action(1,1,1);action(500,1,0,'advance')
  action(0,1,2);action(0,1,0);action(500,1,0,'advance');action(0,1,0,'buff',301204)
  action(0,1,10);action(500,1,0,'advance');action(500,1,0);action(500,1,1)
  action(1000,1,0,'damage',{'raw':'1000000','school':'true'});action(3000,1,0,'advance')
 elif kit_name=='sontinh':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,0,'damage',{'raw':'1000','school':'true'})
  action(0,1,2);action(100,1,0,'advance');action(0,1,0,'damage',{'raw':'1000000','school':'true'})
  action(2600,1,0,'advance');action(0,1,0);action(100,1,0,'advance');action(0,1,0,'damage',{'raw':'1000000','school':'true'})
  action(3000,1,0,'advance');action(0,1,1);action(500,1,0);action(500,1,10)
  action(1000,1,0,'advance');action(0,1,0,'remove',326341);action(0,1,0,'damage',{'raw':'1000000','school':'true'})
  action(3000,1,0,'advance')
 elif kit_name=='giong':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,0);action(1000,1,0);action(1000,1,0)
  action(500,1,2);action(100,1,0,'interrupt');action(7000,1,2);action(1200,1,0,'advance')
  action(0,1,10);action(100,1,0);action(1000,1,0);action(1000,1,0);action(1000,1,0)
 elif kit_name=='assassin':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[636,612]);action(1,1,1);action(1000,1,0)
  action(500,1,2);action(400,1,2);action(1000,1,0,'advance');action(0,1,10);action(500,1,0)
  action(1000,1,2);action(50,1,0,'buff',301204);action(1000,1,0,'advance');action(1000,1,0,'remove',301204)
  action(1000,1,2);action(50,1,0,'interrupt');action(1000,1,0,'advance')
 elif kit_name=='legolas':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,0);action(1000,1,0);action(1000,1,0)
  action(500,1,10);action(100,1,0,'interrupt');action(1000,1,1);action(1000,1,1);action(1000,1,2)
  action(500,1,0,'damage',{'raw':'1000000','school':'true'});action(4000,1,0,'advance');action(10000,1,10);action(4000,1,0,'advance')
 elif kit_name=='thor':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,2);action(50,1,0,'interrupt')
  action(1000,1,0,'advance');action(10000,1,0,'advance');action(0,1,2);action(500,1,0,'advance')
  action(0,1,0,'damage',{'raw':'1000000','school':'true'});action(900,1,0,'advance');action(3200,1,0,'advance')
  action(2000,1,0,'advance');action(0,1,10);action(500,1,0,'advance');action(100,1,0,'advance')
 elif kit_name=='pikachu':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,10);action(50,1,0,'interrupt')
  action(500,1,0,'advance');action(0,1,1);action(500,1,0,'advance');action(0,1,2);action(2500,1,0,'advance')
  action(0,1,10);action(500,1,0,'advance');action(0,1,0);action(3000,1,0,'advance')
  action(0,1,0,'move',7);action(1000,1,0,'advance')
 elif kit_name=='ghost':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[588,612]);action(1,1,1);action(400,1,2)
  action(1000,1,0,'advance');action(0,1,0,'interrupt');action(0,1,0,'damage',{'raw':'1000000','school':'true'})
  action(0,1,0,'move',3);action(3000,1,0,'advance');action(11000,1,0,'advance')
  action(0,2,0,'place',[900,804]);action(0,1,0,'damage',{'raw':'1000000','school':'true'})
  action(0,1,0,'remove',312111);action(0,1,0,'damage',{'raw':'1000000','school':'true'});action(500,1,0,'advance')
 elif kit_name=='spider':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[636,612]);action(1,1,10)
  action(600,1,0);action(500,1,0,'advance');action(0,1,1);action(500,1,0,'advance')
  action(0,1,2);action(1000,1,10);action(500,1,1);action(1000,1,10);action(500,1,0);action(5000,1,0,'advance')
 elif kit_name=='groot':
  action(0,1,0,'place',[444,612]);action(0,2,0,'place',[540,612]);action(1,1,10)
  action(500,1,0,'advance');action(500,1,0,'advance');action(0,1,0,'buff',323122)
  action(0,1,2);action(1000,1,0,'advance');action(0,2,0,'motion',{'dest':[924,612],'speed':240})
  action(1600,1,0,'advance');action(3000,1,0,'advance')
 else:action(1,1,2);action(500,1,0,'advance')
 action(10,1,0,'damage',{'raw':'2000','school':'physical'})
 action(16000,1,0,'advance');action(0,1,1)
 action(10,1,0,'buff',301204);action(0,1,1)
 action(200,1,0,'damage',{'raw':'1000000','school':'true'})
 action(2100,1,0,'advance');action(30000,1,0,'advance');action(0,1,2);action(600,1,0,'advance')
else:
 for cycle in range(18):
  for dt,owner,slot in sequence:action(dt,owner,slot)
out=root/'tests'/'fixtures'/('python-'+kit_name+('-borrow' if borrow else '')+('-allies' if allies else '')+('-summons' if summons else '')+('-edge' if edge else '')+('-builds' if with_builds else '')+'-duel-golden.json')
out.write_text(json.dumps(dict(borrow_fixture=borrow,source_sha256={k:hashlib.sha256((src/(k+'_actions.py')).read_bytes()).hexdigest() for k in set(kit_names)},actor_kits=kit_names,actor_camps=[1,1] if allies else [1,2],actor_spawns=[[444,612],[588,612]] if allies else None,npc_fixture=summons,scope='map101 '+kit_name+', explicit fixture build, exact source scripts/state; no public runtime',build=build,random_values=random_values if any(k in kit_names for k in ('gundam','thachsanh','panther','sponge','scorpion','starlord','natsu','mermaid','ox','hikari','firegod','chudu','hulu','athena','hulk','baymax','timehunter','pegasus','phoenix','transformer','diaochan','thuytinh','superman','medusa','joker','fox','falcon','wukong','luffy','edwina','zhaoyun','lubu','mikasa','gilgamesh','kirito','mulan','sniper','saitama','songoku','swordgod','minion','optimus','nezha','naruto','angel','deadpool','kaneki','hades','sasuke','pumpkin','kurumi','darkknight','wolf','shadowblade','stonegod','aquaman','nightwing','apocalypse','strange','simayi','elsa','tsubasa','laclongquan','magneto','timegoddess','erlang','quanvu','zhuge','noel','dracula','doraemon','caocao','daredevil','kakashi')) else None,traces=traces),indent=2),encoding='utf-8')
print(f'{len(traces)} {kit_name} duel snapshots -> {out}')
