"""Original chapter2-9 schedule/scripts/stage/stop AST; only actor/object adapters are stubbed."""
from pathlib import Path
import ast
import hashlib
import json
import sys
import types
sys.dont_write_bytecode=True
root=Path(__file__).resolve().parents[1];source=root.parent/'BangBang_Offline/server'
maps=json.loads((root/'client/reference/battle-maps-source.json').read_text(encoding='utf-8'))['maps']
catalog=json.loads((root/'content/maps/source-map-catalog.json').read_text(encoding='utf-8'))['maps']
def nodes(name,names,assignments=False):
    tree=ast.parse((source/name).read_text(encoding='utf-8'))
    return [n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name in names or assignments and isinstance(n,ast.Assign)]
cases=[];hashes={}
for mid in [r['layoutId'] for r in catalog if r['family']=='pve' and r['difficulty']==0 and r['layoutId'] not in (201,204,205,203,206)]:
    chapter=next(i for i,ids in enumerate([(211,212,213,401,402,403),(404,405,406,301,302,303),(701,702,703,304,305,306),(501,502,503,504,505,506),(601,602,603,30101,30102,30103),(31201,31202,31203,31301,31302,31303),(31401,31402,31403,31501,31502,31503),(31601,31602)],2) if mid in ids)
    name=f'pve_chapter{chapter}.py' if chapter<8 else 'pve_chapter8_9.py'
    hashes[name]=hashlib.sha256((source/name).read_bytes()).hexdigest()
    removed=[];retired=[]
    a=types.SimpleNamespace(geometry=types.SimpleNamespace(id=mid,data=maps[str(mid)]),actors={},pk={'pve':dict(stage=0,spawns=[],active_rules=[],stopped_rules=[],zone_done=[],disabled_zones=[],escort_done=[],deferred_boss=[])})
    def remove(actor):
        if actor.alive:actor.alive=False;retired.append([actor.id,actor.info['point'],actor.info['npc_template']])
        return []
    env=dict(records=lambda a:a.geometry.data['pve_spawns'],remove_objects=lambda a,ids:removed.extend(ids) or [],_remove_actor=remove)
    shared=nodes('pve_chapter2.py',{'stop_points'})+nodes('pve_chapter4.py',{'stop'})
    exec(compile(ast.fix_missing_locations(ast.Module(body=shared+nodes(name,{'schedule','scripts','stage'},True),type_ignores=[])),name,'exec'),env)
    ops=[];states=[]
    def run(kind,now,arg=None,triggered=False):
        p=a.pk['pve'];spawned=[]
        if kind=='schedule':
            if chapter==3:env['schedule'](a,a.geometry.data['pve_spawns'][arg],now,triggered=triggered)
            else:env['schedule'](a,a.geometry.data['pve_spawns'][arg],now)
        elif kind=='stage':env['stage'](a,arg,now)
        elif kind=='commands':env['scripts'](a,arg,now)
        elif kind=='zone':
            if arg not in p['zone_done']:p['zone_done'].append(arg)
        elif kind=='escort':p['escort_done']=list(range(arg))
        elif kind=='due':
            old=p['spawns'];p['spawns']=[]
            for s in old:
                if s['spawn_due_at']>now:p['spawns'].append(s);continue
                spawned.append(dict(s));r=a.geometry.data['pve_spawns'][s['rule']];ident=len(a.actors)+1
                a.actors[ident]=types.SimpleNamespace(id=ident,alive=True,info=dict(pve_npc=True,pve_loop=s['loop'],pve_rule=s['rule'],point=r['point'],npc_template=s['template']))
        ops.append(dict(kind=kind,now=now,arg=arg,triggered=triggered))
        states.append(dict(stage=p['stage'],active=p['active_rules'][:],stopped=p['stopped_rules'][:],disabled=p['disabled_zones'][:],deferred=p['deferred_boss'][:],
            pending=[dict(s) for s in p['spawns']],removed=removed[:],retired=retired[:],spawned=spawned))
    for r in a.geometry.data['pve_spawns']:
        run('schedule',4000,r['index'],True);run('schedule',4001,r['index'],True)
    run('due',14000)
    for i,z in enumerate(a.geometry.data.get('pve_zones',[])):
        if i<3:run('zone',15000,i)
        run('commands',15001,z['scripts'])
    if chapter<=6:
        stages=sorted({0,1}|{r['wave'] for r in a.geometry.data['pve_spawns'] if 0<=r['wave']<=8})
        for wave in stages:run('stage',20000+wave*1000,wave)
    run('due',50000)
    for r in a.geometry.data['pve_spawns']:
        if r['delay']<0:
            run('commands',60000,[[7,r['point'],0,'']]);run('commands',60001,[[5,r['point'],0,'']]);run('schedule',60002,r['index'],True)
    run('escort',60003,2)
    if mid==31402:
        for r in a.geometry.data['pve_spawns']:
            if 3140209 in r['templates']:run('schedule',60004,r['index'])
    run('due',1000000)
    cases.append(dict(map=mid,chapter=chapter,ops=ops,states=states))
out=dict(schema=1,scope='Exact original phase functions only; does not certify actor AI, objectives, damage, native room or rewards',sourceSha256=hashes,cases=cases)
(root/'tests/fixtures/pve-chapter-waves-source.json').write_text(json.dumps(out,ensure_ascii=False,separators=(',',':')),encoding='utf-8')
print('PASS source chapter2-9 wave fixture:',len(cases),'maps,',sum(len(c['ops']) for c in cases),'states; no source/DB writes')
