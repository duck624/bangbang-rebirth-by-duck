"""Extract pure launch calculations, no source arena/imports started."""
import ast
from decimal import Decimal
import json
import math
from pathlib import Path
import random
import types
root=Path(__file__).resolve().parents[1];src=root.parent/'BangBang_Offline'/'server'
tree=ast.parse((src/'battle_runtime.py').read_text(encoding='utf-8'));cls=next(n for n in tree.body if isinstance(n,ast.ClassDef) and n.name=='TankActions')
fn=next(n for n in cls.body if isinstance(n,ast.FunctionDef) and n.name=='shoot');body=[]
for n in fn.body:
 if isinstance(n,ast.Assign) and any(isinstance(t,ast.Name) and t.id=='ident' for t in n.targets):break
 body.append(n)
body+=ast.parse('return dict(start=start,end=dest,duration=duration,speed=speed)').body;fn.body=body;ast.fix_missing_locations(fn)
rng=random.Random(2026112205);rows=json.loads((root/'content'/'templates'/'SkillTemplate_table.json').read_text(encoding='utf-8'));templates={}
for row in rows:
 if int(row.get('iLifeTime','0'))>0 and int(row.get('iFlyRange','0'))>0:templates[int(row['nId'])]=row
current=None;scope=dict(D=Decimal,math=math,point_at=lambda a,b,t:tuple(x+(y-x)*t for x,y in zip(a,b)),table_row=lambda *a,**k:templates[k['nId']])
exec(compile(ast.Module(body=[fn],type_ignores=[]),'<pure shoot launch>','exec'),scope)
class Actor:
 def attr_bonus(self,attrs,now):return Decimal(current['bonus'])
cases=[];ids=list(templates)
for _ in range(1200):
 x=dict(template=rng.choice(ids),start=[rng.randrange(2000),rng.randrange(2000)],aim=[rng.randrange(2000),rng.randrange(2000)],now=1000,
 target=rng.choice([True,False]),fixed=rng.choice([True,False]),speedMultiplier=rng.choice([.5,1,1.5,2]),bonus=rng.choice(['-.99','-.5','0','.25','.5','1']),rangeMultiplier=rng.choice(['.5','1','1.5']))
 current=x;row=templates[x['template']]
 result=scope['shoot'](Actor(),x['template'],tuple(x['start']),tuple(x['aim']),1000,Decimal(100),school='physical',target=types.SimpleNamespace(id=2) if x['target'] else None,
  fixed_destination=x['fixed'],speed_multiplier=x['speedMultiplier'],range_multiplier=Decimal(x['rangeMultiplier']))
 cases.append(dict(input=x,definition=dict(life=int(row['iLifeTime']),range=int(row['iFlyRange'])),expected=result))
out=root/'tests'/'fixtures'/'python-projectile-golden.json';out.write_text(json.dumps(dict(vectors=cases),indent=2),encoding='utf-8');print(f'{len(cases)} projectile launch vectors -> {out}')
