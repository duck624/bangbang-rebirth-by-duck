"""Chạy nguyên hàm scoring Python trên dữ liệu tổng hợp; không profile/DB/server."""
from pathlib import Path
import decimal
import hashlib
import itertools
import json
import runpy
import sys
import types
sys.dont_write_bytecode=True
root=Path(__file__).resolve().parents[1];source=root.parent/'BangBang_Offline/server'
data=types.ModuleType('combat_data');data.table_row=lambda *a,**k:(_ for _ in ()).throw(ValueError('No table access needed'));sys.modules['combat_data']=data
math=types.ModuleType('combat_math');math.D=decimal.Decimal;sys.modules['combat_math']=math
score=runpy.run_path(str(source/'pve_scoring.py'))
cases=[]
for requested,mid,difficulty in ((201,201,0),(5211,211,1)):
    for helper,damage,deaths,elapsed,won in itertools.product((0,249,250,399,400,499,500,625),('0','64.99','65','84.99','85','100','125'),(0,1,2),(180,270,360,361),(False,True)):
        profile=dict(version=1,policy=score['POLICY'],map_id=mid,requested_map_id=requested,difficulty=difficulty,helper_power=helper,recommended_power=500,target_seconds=180,rules=score['RULES'])
        result=score['metrics'](profile,won=won,damage=decimal.Decimal(damage),damage_total=decimal.Decimal(100),deaths=deaths,elapsed=elapsed)
        cases.append(dict(request=requested,helper=helper,damage=damage,total='100',deaths=deaths,elapsed=elapsed,won=won,result=result))
# Include zero-pool and helper ceiling explicitly.
for hp in ('0','100.123456789012345678901234567'):
    profile=dict(version=1,policy=score['POLICY'],map_id=201,requested_map_id=201,difficulty=0,helper_power=4294967295,recommended_power=1,target_seconds=180,rules=score['RULES'])
    cases.append(dict(request=201,helper=4294967295,damage=hp,total=hp,deaths=0,elapsed=180,won=True,recommendation=1,
        result=score['metrics'](profile,won=True,damage=decimal.Decimal(hp),damage_total=decimal.Decimal(hp),deaths=0,elapsed=180)))
arena=types.SimpleNamespace(player=types.SimpleNamespace(camp=1),actors={},pk={'pve':{}})
score['record_hp'].__globals__['frozen_profile']=lambda a:True
steps=[]
def step(kind,ident,hp='100',after=None,credited=False,**flags):
    if kind=='spawn':
        actor=types.SimpleNamespace(id=ident,camp=flags.pop('camp',0),max_hp=decimal.Decimal(hp),hp=decimal.Decimal(hp),info=dict(pve_npc=True,**flags));arena.actors[ident]=actor
    elif kind=='remove':arena.actors.pop(ident)
    else:
        actor=arena.actors[ident];before=actor.hp;actor.hp=decimal.Decimal(after);score['record_hp'](arena,actor,before,credited)
    damage,total=score['damage_totals'](arena)
    steps.append(dict(kind=kind,id=ident,hp=hp,after=after,credited=credited,flags=flags,camp=arena.actors[ident].camp if ident in arena.actors else 0,
        damage=str(damage),total=str(total)))
step('spawn',101);step('hit',101,after='70',credited=True);step('hit',101,after='100')
step('hit',101,after='80',credited=True);step('hit',101,after='40');step('hit',101,after='90')
step('hit',101,after='35',credited=True);step('spawn',102,hp='50');step('spawn',103,pve_unscored=True)
step('hit',103,after='0',credited=True);step('spawn',104,pve_loop=True);step('hit',104,after='0',credited=True)
step('spawn',105,pve_hostage=True);step('hit',105,after='0',credited=True);step('spawn',106,pve_trap=True)
step('hit',106,after='0',credited=True);step('spawn',107,camp=1);step('hit',107,after='0',credited=True)
step('spawn',108,hp='120');step('hit',108,after='60',credited=True);step('remove',108)
step('spawn',109);step('hit',109,after='0');step('hit',109,after='100');step('hit',109,after='0',credited=True)
step('spawn',110,hp='230')
out=dict(schema=1,sourceSha256=hashlib.sha256((source/'pve_scoring.py').read_bytes()).hexdigest(),cases=cases,ledger=steps)
(root/'tests/fixtures/pve-grading-source.json').write_text(json.dumps(out,ensure_ascii=False,indent=2),encoding='utf-8')
print('PASS source scoring fixture:',len(cases),'grade cases,',len(steps),'HP ledger steps; no DB opened')
