"""Đối chiếu đúng hàm Python PvE, chỉ đọc template JSON; không mở DB/tài khoản nguồn."""
from pathlib import Path
import decimal
import hashlib
import json
import runpy
import sys
import types

sys.dont_write_bytecode = True
root = Path(__file__).resolve().parents[1]
source = root.parent / 'BangBang_Offline/server'
catalog = runpy.run_path(str(source / 'pve_catalog.py'))
sys.modules['pve_catalog'] = types.ModuleType('pve_catalog')
sys.modules['pve_catalog'].__dict__.update(catalog)
tables = {}
def row(name, **keys):
    name = name.removesuffix('.xml')
    if name not in tables:
        tables[name] = json.loads((root / 'content/templates' / (name + '.json')).read_text(encoding='utf-8-sig'))
    matches = [r for r in tables[name] if all(r[k] == str(v) for k, v in keys.items())]
    if len(matches) != 1:
        raise ValueError((name, keys, len(matches)))
    return dict(matches[0])
data = types.ModuleType('combat_data'); data.table_row = row
math = types.ModuleType('combat_math'); math.D = decimal.Decimal
sys.modules['combat_data'] = data; sys.modules['combat_math'] = math
# pve_balance itself does not write anything; its cached config is read from its real source location.
balance = runpy.run_path(str(source / 'pve_balance.py'))
geometry = json.loads((root / 'client/reference/battle-maps-source.json').read_text(encoding='utf-8'))['maps']
class Arena:
    pass
cases = []
for request in catalog['REQUEST_MAPS']:
    mid, difficulty = catalog['resolve_request'](request)
    room = catalog['solo_room'](request)
    frozen = balance['profile_for_room'](room)
    arena = Arena(); arena.geometry = types.SimpleNamespace(id=mid)
    arena.state = dict(room=room, battle=dict(pve_balance=frozen))
    templates = sorted({t for s in geometry[str(mid)]['pve_spawns'] for t in s['templates'] if t != 255})
    npcs = []
    for template in templates:
        for camp in (0, 1):
            npcs.append(dict(template=template, camp=camp,
                stats=balance['npc_stats'](arena, template, camp=camp),
                armor=str(balance['armor_constant'](arena, template)),
                outgoing=str(balance['enemy_multiplier'](arena, template, 'enemy_damage_multiplier', camp=camp))))
    cases.append(dict(request=request, map=mid, difficulty=difficulty, quality=frozen['quality'],
        recommended=frozen['recommended_power'], minimum=frozen['minimum_power'], npcs=npcs))
names = ['pve_catalog.py', 'pve_balance.py', 'pve_balance_config.json']
fixture = dict(schema=1, scope='Unmodified Python functions with read-only exported static table adapter; no DB or gameplay acceptance',
    sourceSha256={n: hashlib.sha256((source/n).read_bytes()).hexdigest() for n in names},
    tableSha256={n: hashlib.sha256((root/'content/templates'/(n+'.json')).read_bytes()).hexdigest() for n in sorted(tables)}, cases=cases)
out = root / 'tests/fixtures/pve-foundation-source.json'
out.write_text(json.dumps(fixture, ensure_ascii=False, indent=2), encoding='utf-8')
print('PASS source PvE balance fixture:', len(cases), 'requests,', sum(len(c['npcs']) for c in cases), 'NPC/camp rows; no DB opened')
