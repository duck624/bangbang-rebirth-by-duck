"""Only pure booster/military arithmetic; inject copied static templates, never import game storage."""
import ast
from collections import defaultdict
from decimal import Decimal
import json
from pathlib import Path
import random
import types

root=Path(__file__).resolve().parents[1];src=root.parent/'BangBang_Offline'/'server'
def rows(table):return json.loads((root/'content'/'templates'/(table+'.json')).read_text(encoding='utf-8'))
items={int(r['nItemId']):r for r in rows('ItemTemplate_table')};pets={int(r['nId']):r for r in rows('BoosterTemplate_table')}
costs={(int(r['nType']),int(r['nLevel'])):int(r['iCostMax']) for r in rows('ConsumeLevelTemplate_table')}
def pet(containers,ident):
    item=next(i for i in containers['5'] if i['uuid']==ident)
    return item,pets[int(items[item['template_id']]['iReuseA'])]
scope=dict(D=Decimal,_pet=pet,catalog=lambda:(items,pets,{},costs))
tree=ast.parse((src/'boosters.py').read_text(encoding='utf-8'))
exec(compile(ast.Module(body=[n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name=='attributes'],type_ignores=[]),'<pure helper>','exec'),scope)
rng=random.Random(2026112202);helper=[]
for ident,row in items.items():
    if row.get('nType')!='36' or int(row.get('iReuseA','0')) not in pets:continue
    for _ in range(10):
        template=pets[int(row['iReuseA'])];level=rng.randrange(1,int(template['iLevelLimit'])+1)
        rank=rng.randrange(0,9);up=rng.randrange(0,9)
        rmax=costs.get((2,rank+1),0);umax=costs.get((1,up+1),0)
        item=dict(uuid='helper-test',template_id=ident,level=level,rank=rank,up_level=up,rank_cost=rng.randrange(max(1,rmax)),up_cost=rng.randrange(max(1,umax)))
        helper.append(dict(input=item,expected=scope['attributes'](item)))
groups=defaultdict(list)
for r in rows('CrystalAttrTemplate_table'):groups[int(r['nAttrGroupId'])].append((int(r['nAttrType']),int(r['nValueType']),r['fAttrValue']))
ranks=[]
for r in rows('MilitaryRankTemplate_table'):
    attrs=[]
    for key in ('nAttrGroupId','nSpecAttrGroupId'):
        if int(r.get(key,'0')):attrs.extend(groups[int(r[key])])
    ranks.append((int(r.get('nTankStar','0')),int(r['nRankId']),r['szRankName'],tuple(attrs)))
ranks.sort()
scope=dict(D=Decimal,defaultdict=defaultdict,storage=types.SimpleNamespace(database_path=lambda:'static-only'),_catalog=lambda _:ranks)
tree=ast.parse((src/'military_rank.py').read_text(encoding='utf-8'))
exec(compile(ast.Module(body=[n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name=='build'],type_ignores=[]),'<pure military>','exec'),scope)
military=[dict(stars=s,expected=scope['build'](s)) for s in sorted({0,1,455,10000,*[r[0] for r in ranks]})]
output=root/'tests'/'fixtures'/'python-frozen-build-golden.json';output.write_text(json.dumps(dict(helper=helper,military=military),indent=2),encoding='utf-8')
print(f'{len(helper)} helper + {len(military)} military vectors -> {output}')
