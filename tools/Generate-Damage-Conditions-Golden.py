"""Extract the source's coefficient stage, ending BEFORE HP mutation/hooks.
The test does not import battle_runtime or start the source server."""
import ast
from decimal import Decimal
import hashlib
import json
from pathlib import Path
import random
import sys
import types

root=Path(__file__).resolve().parents[1];source=root.parent/'BangBang_Offline'/'server'
raw=(source/'battle_runtime.py').read_bytes();tree=ast.parse(raw)
cls=next(n for n in tree.body if isinstance(n,ast.ClassDef) and n.name=='TankActions')
damage=next(n for n in cls.body if isinstance(n,ast.FunctionDef) and n.name=='damage')
body=[]
for statement in damage.body:
 if isinstance(statement,ast.ImportFrom):continue
 body.append(statement)
 if isinstance(statement,ast.Assign) and any(isinstance(t,ast.Name) and t.id=='amount' for t in statement.targets):
  body.append(ast.parse('return amount').body[0]);break
damage.body=body
immune=next(n for n in cls.body if isinstance(n,ast.FunctionDef) and n.name=='damage_immune')
# Source world-boss beam check belongs to its controller. Sample its result explicitly.
immune.body=immune.body[1:]
scope=dict(D=Decimal,damage_amount=lambda raw,**kwargs:{'raw':str(raw),**kwargs},critical=lambda *a,**k:False)
pure=ast.Module(body=[damage,immune],type_ignores=[]);ast.fix_missing_locations(pure)
exec(compile(pure,'<pure source damage coefficient stage>','exec'),scope)
class Participant:
 def __init__(self,x):
  self.x=x;self.id=x['id'];self.camp=x['id'];self.info={'tank_id':x['tankId'],'damage_immune':x['damageImmune'],'bomb_cart':x['escortedBombCart']}
  self.hp=Decimal(x['hp']);self.max_hp=Decimal(x['maxHp']);self.mp=x['mp'];self.buff_stacks={int(k):v for k,v in x['stacks'].items()};self.buff_sources={int(k):v for k,v in x['sources'].items()}
  self.skill_damage_multiplier=Decimal(x['skillDamageMultiplier']);self.pve_armor_constant=Decimal(x['pveArmorConstant'])
  self.pk_safe_until=x['spawnSafeUntil'];self.portal_safe_until=x['portalSafeUntil'];self.arena=types.SimpleNamespace(pk=None,geometry=types.SimpleNamespace(id=19))
  self.damage_immune=types.MethodType(scope['damage_immune'],self)
 @property
 def alive(self):return self.hp>0
 def in_stasis(self):return False
 def has_buff(self,t,now):return t in self.x['buffs']
 def combat_stat(self,key,now):return Decimal(self.x[{'iArmor':'armor','iEgArmor':'energyArmor','iCentesis':'penetration','iEgCtsis':'energyPenetration'}[key]])
 def attr_bonus(self,attrs,now):assert attrs==(34,);return Decimal(self.x['percentPenetration'])
 def burning_count(self,now):return self.x['burningCount']
 def damage_bonus(self,target):return Decimal(self.x['damageBonus'])
 def _new_id(self,*a):return 999
 def escorted(self,now):return self.x['escortedBombCart']
rng=random.Random(2026112203)
all_ids=sorted({n.value for n in ast.walk(pure) if isinstance(n,ast.Constant) and type(n.value) is int and n.value>10000})
vectors=[]
math_module=types.ModuleType('source_combat_math_condition_fixture');sys.modules[math_module.__name__]=math_module
math_tree=ast.parse((source/'combat_math.py').read_text(encoding='utf-8'))
allowed={'__future__','dataclasses','decimal','functools','typing'}
assert all(n.module in allowed for n in ast.walk(math_tree) if isinstance(n,ast.ImportFrom))
assert not any(isinstance(n,ast.Import) for n in ast.walk(math_tree))
exec(compile(math_tree,'<pure math fixture>','exec'),math_module.__dict__)
def participant(id):
 buffs=rng.sample(all_ids,rng.randrange(0,min(len(all_ids),30)))
 return dict(id=id,tankId=rng.choice([10000105,10000064,10000077]),hp=str(rng.randrange(1,100000)/100),maxHp='1500',mp=rng.randrange(201),
  buffs=buffs,stacks={str(t):rng.randrange(1,4) for t in buffs},sources={str(t):rng.choice([1,2,3]) for t in buffs},burningCount=rng.randrange(11),
  skillDamageMultiplier=rng.choice(['1','.7','.2']),escortedBombCart=rng.randrange(5)==0,armor=str(rng.randrange(-100,1000)),energyArmor=str(rng.randrange(-100,1000)),
  penetration=str(rng.randrange(300)),energyPenetration=str(rng.randrange(300)),percentPenetration=rng.choice(['0','.1','.2','.4']),damageBonus=rng.choice(['1','1.1','1.25']),
  pveArmorConstant=rng.choice(['300','450','750']),damageImmune=rng.randrange(20)==0,spawnSafeUntil=rng.choice([0,2000]),portalSafeUntil=rng.choice([0,2000]))
for i in range(1500):
 a,b=participant(1),participant(2);s,t=Participant(a),Participant(b)
 args=dict(school=rng.choice(['physical','energy','true']),basic=rng.choice([True,False]),periodic=rng.choice([True,False]),ignore_armor=rng.choice([True,False]),inverse_armor=rng.choice([True,False]),ignore_reductions=rng.randrange(5)==0)
 if i%20==0:b['buffs']=[];b['damageImmune']=False;b['spawnSafeUntil']=b['portalSafeUntil']=0;t=Participant(b)
 result=scope['damage'](s,Decimal('123.456'),1000,target=t,**args)
 def encode(value):
  if isinstance(value,Decimal):return str(value)
  if isinstance(value,dict):return {k:encode(v) for k,v in value.items()}
  if isinstance(value,(tuple,list)):return [encode(v) for v in value]
  return value
 final=math_module.damage_amount(**result)
 vectors.append(dict(source=a,target=b,input=args,expected=encode(result),damage=str(final)))
output=root/'tests'/'fixtures'/'python-damage-conditions-golden.json'
output.write_text(json.dumps(dict(source_sha256=hashlib.sha256(raw).hexdigest(),vectors=vectors),indent=2),encoding='utf-8')
print(f'{len(vectors)} original damage condition vectors -> {output}')
