"""Test-only original BattleMap methods, injected with exported STATIC geometry.
No original storage/server imports, accounts, network, runtime game or native DLL."""
import ast
from collections import Counter
from functools import lru_cache
import hashlib
import json
import math
from pathlib import Path
import random

root=Path(__file__).resolve().parents[1]
source=root.parent/'BangBang_Offline'/'server'
maps=json.loads((root/'client'/'reference'/'battle-maps-source.json').read_text(encoding='utf-8'))['maps']
npcs=json.loads((root/'content'/'templates'/'NpcTemplate_table.json').read_text(encoding='utf-8'))
def table_row(table,**keys):
    assert table=='NpcTemplate_table.xml'
    rows=[r for r in npcs if all(r.get(k)==str(v) for k,v in keys.items())]
    assert len(rows)==1
    return dict(rows[0])
geometry_ast=ast.parse((source/'combat_geometry.py').read_text(encoding='utf-8'))
geometry_funcs=[n for n in geometry_ast.body if isinstance(n,ast.FunctionDef) and n.name in {'point_at','rect_contact'}]
scope=dict(math=math,Counter=Counter,lru_cache=lru_cache,create_index=lambda *args:None,table_row=table_row,
    database_path=lambda:'static-only',_definition=lambda database,map_id:maps[str(map_id)])
exec(compile(ast.Module(body=geometry_funcs,type_ignores=[]),'<pure geometry>','exec'),scope)
map_ast=ast.parse((source/'battle_map.py').read_text(encoding='utf-8'))
classes=[n for n in map_ast.body if isinstance(n,ast.ClassDef) and n.name=='BattleMap']
exec(compile(ast.Module(body=classes,type_ignores=[]),'<pure BattleMap>','exec'),scope)
rng=random.Random(2026112201);vectors=[]
for id_text,definition in maps.items():
    ident=int(id_text);m=scope['BattleMap'](ident)
    for _ in range(12):
        a=(rng.randrange(m.width+1),rng.randrange(m.height+1))
        b=(rng.randrange(m.width+1),rng.randrange(m.height+1))
        vectors.append(dict(map=ident,start=a,end=b,walkable=m.can_walk_to(a),walk_step=m.can_walk_step(a,b),
            walk_end=m.walk_end(a,b),clip=m.clip_tank_motion(a,b),wall=m.wall_contact(a,b),movement_wall=m.wall_contact(a,b,35.999)))
    for camp,points in definition['spawns'].items():
        for p in points[:3]:
            a=tuple(p);b=(a[0]+24,a[1]+24)
            vectors.append(dict(map=ident,start=a,end=b,walkable=m.can_walk_to(a),walk_step=m.can_walk_step(a,b),
                walk_end=m.walk_end(a,b),clip=m.clip_tank_motion(a,b),wall=m.wall_contact(a,b),movement_wall=m.wall_contact(a,b,35.999)))
output=root/'tests'/'fixtures'/'python-battle-map-golden.json'
output.write_text(json.dumps(dict(source_sha256=hashlib.sha256((source/'battle_map.py').read_bytes()).hexdigest(),vectors=vectors),indent=2),encoding='utf-8')
print(f'{len(maps)} maps, {len(vectors)} geometry vectors -> {output}')
