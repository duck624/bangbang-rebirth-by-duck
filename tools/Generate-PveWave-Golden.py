"""Lịch quái chương1: chạy các hàm/đoạn AST Python gốc, không spawn actor/DB."""
from pathlib import Path
import ast
import decimal
import hashlib
import json
import runpy
import sys
import types
sys.dont_write_bytecode = True
root=Path(__file__).resolve().parents[1]; source=root.parent/'BangBang_Offline/server'
raw=json.loads((root/'client/reference/battle-maps-source.json').read_text(encoding='utf-8'))['maps']
balance=json.loads((root/'tests/fixtures/pve-foundation-source.json').read_text(encoding='utf-8'))
hp={(c['map'],n['template']):decimal.Decimal(n['stats']['iHp']) for c in balance['cases'] if not c['difficulty'] for n in c['npcs'] if n['camp']==0}
math=types.ModuleType('combat_math');math.D=decimal.Decimal;sys.modules['combat_math']=math
data=types.ModuleType('pve_balance');data.hp_for=lambda a,t:max(decimal.Decimal(0),hp[a.geometry.id,t]);sys.modules['pve_balance']=data
proto=types.ModuleType('combat_protocol');proto.scene=lambda **kwargs: (_ for _ in ()).throw(ValueError('Unexpected packet path'));sys.modules['combat_protocol']=proto
module=runpy.run_path(str(source/'pve_chapter1.py'));g=module['_stage'].__globals__
tree=ast.parse((source/'pve_chapter1.py').read_text(encoding='utf-8'))
tick=next(n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name=='tick')
start=next(n for n in tick.body if isinstance(n,ast.If) and "not pve['started']" in ast.unparse(n.test))
bridge=next(n for n in ast.walk(tick) if isinstance(n,ast.If) and ast.unparse(n.test).startswith('mid == 205 and'))
def fragment(node,arena,now):
    env=dict(g,arena=arena,pve=arena.pk['pve'],mid=arena.geometry.id,packets=[],now=now)
    exec(compile(ast.fix_missing_locations(ast.Module(body=[node],type_ignores=[])),'original-pve-chapter1-fragment','exec'),env)
cases=[]
for mid in (204,205,203,206):
    removed=[];g['remove_objects']=lambda a, ids: removed.extend(ids) or []
    arena=types.SimpleNamespace(geometry=types.SimpleNamespace(id=mid,data=raw[str(mid)]),actors={},player=types.SimpleNamespace(camp=1),pk=dict(pve={"spawns":[]},stats={1:[0]*21}))
    g['initialize'](arena);ops=[];states=[];taken=[]
    def run(kind,now,arg=None):
        spawned=[];pve=arena.pk['pve']
        if kind=='start':fragment(start,arena,now)
        elif kind=='stage':g['_stage'](arena,arg,now)
        elif kind=='zone':
            if arg not in pve['zone_done']:
                pve['zone_done'].append(arg)
                z=next(z for z in arena.geometry.data['pve_zones'] if z['fields'][0]==arg)
                g['_scripts'](arena,z['scripts'],now)
        elif kind=='bridge':fragment(bridge,arena,now)
        elif kind=='commands':g['_scripts'](arena,arg,now)
        elif kind=='due':
            old=pve['spawns'];pve['spawns']=[]
            for s in old:
                if s['spawn_due_at']<=now:spawned.append(dict(s));taken.append(dict(s))
                else:pve['spawns'].append(s)
        elif kind=='death':
            s=taken[arg];r=arena.geometry.data['pve_spawns'][s['rule']]
            a=types.SimpleNamespace(camp=1 if s['template'] in (261,263,264,265,266) else r['camp'],info=dict(npc_template=s['template'],pve_rule=s['rule'],pve_loop=s['loop'],pve_remaining=s['remaining']))
            g['death'](arena,a,now)
        ops.append(dict(kind=kind,now=now,arg=arg))
        states.append(dict(stage=pve['stage'],active=pve['active_rules'][:],pending=[dict(s) for s in pve['spawns']],zones=sorted(pve['zone_done']),
            bridge=pve['bridge'],bossDead=pve.get('boss_dead',False),damageTotal=str(pve['damage_total']),removed=removed[:],spawned=spawned))
    run('start',4000);run('start',4001);run('due',4999);run('due',20000)
    for j in range(min(3,len(taken))):run('death',20001+j,j)
    now=25000
    for wave in module['STAGES'][mid]:
        run('stage',now,wave)
        for z in arena.geometry.data['pve_zones']:
            run('zone',now+1,z['fields'][0]);run('zone',now+2,z['fields'][0])
        run('bridge',now+3);run('bridge',now+4)
        run('due',now+10000);now+=15000
    # Trigger/stop manual emitters and confirm future numbered waves stay separate.
    for r in arena.geometry.data['pve_spawns']:
        if r['delay']<0:
            run('commands',now,[[7,r['point'],0,'']]);run('commands',now+1,[[5,r['point'],0,'']]);now+=2
    cases.append(dict(map=mid,ops=ops,states=states))
out=dict(schema=1,scope='Original chapter1 wave functions and exact start/bridge AST fragments; no actor AI, collision, settlement or pixel acceptance',
    sourceSha256=hashlib.sha256((source/'pve_chapter1.py').read_bytes()).hexdigest(),cases=cases)
(root/'tests/fixtures/pve-chapter1-waves-source.json').write_text(json.dumps(out,ensure_ascii=False,indent=2),encoding='utf-8')
print('PASS source wave fixture:',len(cases),'maps,',sum(len(c['ops']) for c in cases),'state transitions; no DB/source writes')
