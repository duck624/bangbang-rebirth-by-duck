"""Actual boosters.attributes/apply_flat using read-only exported static rows.
No inventory DB or active account; supplied helper items are synthetic fixtures.
"""
from pathlib import Path
import sys
sys.dont_write_bytecode=True
prefix=Path(__file__).with_name('Generate-PveNpc201-Golden.py').read_text(encoding='utf-8').split('cases=[]')[0]
exec(compile(prefix,'<reviewed pure source loader>','exec'),globals())
flat=ast.literal_eval(next(n.value for n in ast.parse((src/'boosters.py').read_text(encoding='utf-8')).body if isinstance(n,ast.Assign) and any(isinstance(t,ast.Name)and t.id=='FLAT' for t in n.targets)))
static=({int(r['nItemId']):r for r in rows('ItemTemplate_table')},{int(r['nId']):r for r in rows('BoosterTemplate_table')},
 {int(r.get('nLevel',0)):int(r['iExp'])for r in rows('BoosterLevelTemplate_table')},{(int(r['nType']),int(r['nLevel'])):int(r['iCostMax'])for r in rows('ConsumeLevelTemplate_table')})
boosters=load('boosters',functions={'_pet','attributes','apply_flat','is_pve'},extra=dict(D=cm.D,FLAT=flat,PVE_MAPS=catalog.MAPS,catalog=lambda:static))
fixtures=json.loads((root/'tests/fixtures/python-frozen-build-golden.json').read_text(encoding='utf-8'))['helper'];cases=[]
for index,f in enumerate(fixtures):
 item=dict(f['input'],uuid='fixture-helper',count=1,slot_no=0);attrs=boosters.attributes(item)
 build=dict(version=1,map_id=201,uuid=item['uuid'],template_id=item['template_id'],level=item['level'],rank=item['rank'],up_level=item['up_level'],up_cost=item['up_cost'],rank_cost=item['rank_cost'],**attrs)
 base=tank_stats(10000019,6);stats=dict(base);boosters.apply_flat(stats,dict(booster=build),dict(room_type=4,map_id=201))
 fields=('iHp','iAttack','iEgAtk','iArmor','iEgArmor','iCentesis','iEgCtsis')
 assert attrs==f['expected']
 cases.append(dict(item=item,attrs=attrs,stats={k:str(stats[k])for k in fields}))
out=dict(schema=1,scope=__doc__,sourceSha256=hashlib.sha256((src/'boosters.py').read_bytes()).hexdigest(),cases=cases)
(root/'tests/fixtures/pve-helper-source.json').write_text(json.dumps(out,separators=(',',':')),encoding='utf-8')
print('PASS source helper attributes+flat combat:',len(cases),'profiles')
