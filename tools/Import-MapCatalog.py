"""Nhập metadata/map boss tĩnh, không chạy server hay đọc DB/save nguồn."""
from pathlib import Path
import ast, hashlib, json, runpy, sys
sys.dont_write_bytecode=True
root=Path(__file__).resolve().parents[1];source=root.parent/'BangBang_Offline/server'
out=root/'content/maps';out.mkdir(exist_ok=True)
geometry=json.loads((root/'client/reference/battle-maps-source.json').read_text(encoding='utf-8'))['maps']
pve=runpy.run_path(str(source/'pve_catalog.py'))
module=ast.parse((source/'bot_setup.py').read_text(encoding='utf-8'))
modes=next(ast.literal_eval(n.value) for n in module.body if isinstance(n,ast.Assign) and any(isinstance(t,ast.Name) and t.id=='MODE_MAPS' for t in n.targets))
boss=(source/'world_boss_map_40002.json').read_bytes()
if hashlib.sha256(boss).hexdigest()!='030a19ca33a817ec503061c457787807c7be6f8de4d360e34be4509eec7f795b':raise ValueError('World boss geometry differs from source pin')
(out/'world-boss-40002.json').write_bytes(boss)
rows=[]
for key,i in modes.items():
    if i==101:family='backend-test'
    elif key.startswith('occupy_'):family='capture'
    elif key.startswith('base_'):family='base'
    elif key.startswith('death_'):family='survival'
    elif key.startswith('escort_'):family='escort'
    else:family='elimination'
    rows.append(dict(requestId=i,layoutId=i,mode=key,family=family,roomType=2,difficulty=0,ruleStatus='backend-test' if i==101 else 'pending-controller-acceptance',source='bot_setup.py'))
for i in pve['MAPS']:
    rows.append(dict(requestId=i,layoutId=i,mode='pve',family='pve',roomType=4,difficulty=0,name=pve['NAMES'][i],cityId=pve['CITIES'][i],ruleStatus='pending-controller-acceptance',source='pve_catalog.py'))
for i,normal in pve['HARD_TO_NORMAL'].items():
    rows.append(dict(requestId=i,layoutId=normal,mode='pve',family='pve',roomType=4,difficulty=1,name=pve['NAMES'][normal],cityId=pve['CITIES'][normal],ruleStatus='pending-controller-acceptance',source='pve_catalog.py',sourceLimitation='Normal controller and geometry with separate difficulty, as in offline source; not commercial hard-script parity'))
rows.append(dict(requestId=40002,layoutId=40002,mode='world-boss',family='world-boss',roomType=7,difficulty=0,ruleStatus='pending-controller-acceptance',source='world_boss_data.py'))
assert len(rows)==117 and len({row['requestId'] for row in rows})==117
assert all(str(row['layoutId']) in geometry or row['layoutId']==40002 for row in rows)
names=['bot_setup.py','pve_catalog.py','pk_rules.py','occupy_rules.py','base_mode.py','death_mode.py','escort_mode.py','map_portals.py','map_objects.py','world_boss_data.py','world_boss_map_40002.json']
source_hash={name:hashlib.sha256((source/name).read_bytes()).hexdigest() for name in names}
report=dict(schema=1,scope='Original request IDs and geometry; availability does not certify controllers or pixels',sourceSha256=source_hash,counts=dict(playableLayouts=72,pvp=22,pve=49,worldBoss=1,hardAliases=44,backendTest=1,requestIds=117),maps=sorted(rows,key=lambda x:x['requestId']))
(out/'source-map-catalog.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print('PASS static map catalog',report['counts'])
