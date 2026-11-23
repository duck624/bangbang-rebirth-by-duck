"""Pure TankActions common control methods with copied static table rows; no game imports."""
import ast
from decimal import Decimal
import json
from pathlib import Path
import random
import types
root=Path(__file__).resolve().parents[1];source=root.parent/'BangBang_Offline'/'server'
raw=(source/'battle_runtime.py').read_text(encoding='utf-8');tree=ast.parse(raw)
cls=next(n for n in tree.body if isinstance(n,ast.ClassDef) and n.name=='TankActions')
rows=json.loads((root/'content'/'templates'/'BuffTemplate_table.json').read_text(encoding='utf-8'))
buffs={int(r['nBuffId']):r for r in rows}
names={'blocked','skill_sealed','cc_immune','_speed','attr_bonus','fire_interval'}
class NoImport(ast.NodeTransformer):
 def visit_ImportFrom(self,node):return None
funcs=NoImport().visit(ast.Module(body=[n for n in cls.body if isinstance(n,ast.FunctionDef) and n.name in names],type_ignores=[]));ast.fix_missing_locations(funcs)
def bonus(actor,attrs):return Decimal(actor.x['crystalAttackSpeedBonus'] if 10 in attrs else actor.x['crystalSpeedBonus'])
scope=dict(D=Decimal,table_row=lambda table,**keys:buffs[keys['nBuffId']],bonus=bonus,
 weaken_factor=lambda actor,attrs,now:Decimal(actor.x['guildAttackSpeedFactor'] if 10 in attrs else actor.x['guildSpeedFactor']),beam_active=lambda actor,now:actor.x['worldBossBeam'],
 local_dooku_enabled=lambda source:source.info['dooku'])
exec(compile(funcs,'<pure source control>','exec'),scope)
class Participant:
 def __init__(self,x):
  self.x=x;self.id=x['actorId'];self.info={'tank_id':x['tankId'],'pve_npc':x['pveNpc']};self.stats={'iSpeed':str(x['baseSpeed']),'iFireInterv':str(x['baseFireInterval'])}
  self.forced_until=x['forcedUntil'];self.dora_travel=x['doraTravel'];self.dracula_ritual=x['draculaRitual'];self.caocao_hostage=x['caoCaoHostage']
  self.active_buffs={(self.id,b['template']):(b['instance'],b['end']) for b in x['buffs']}
  self.buff_started={b['template']:b['started'] for b in x['buffs']};self.buff_stacks={b['template']:b['stacks'] for b in x['buffs']};self.buff_sources={b['template']:b['caster'] for b in x['buffs']}
  self.arena=types.SimpleNamespace(geometry=types.SimpleNamespace(id=40002 if x['worldBossBeam'] else 19),forced_basic_actor=x['forcedBasicActor'],actors={})
  for id in set(self.buff_sources.values()):self.arena.actors[id]=types.SimpleNamespace(info={'pve_npc':id in x['nuclearPveCasters'],'dooku':id in x['localDookuSlowCasters']},shot_skill=1000065)
  for name in names:setattr(self,name,types.MethodType(scope[name],self))
 @property
 def alive(self):return self.x['alive']
 def in_stasis(self):return self.x['stasis']
 def has_buff(self,t,now):return (self.id,t) in self.active_buffs and self.active_buffs[(self.id,t)][1]>now
 def buff_types(self,now):return {int(buffs[t]['nEffectType']) for (owner,t),(_,end) in self.active_buffs.items() if owner==self.id and end>now}
rng=random.Random(2026112204);cases=[]
special={30106,50347,247,50311,310122,341212,384223,362107,350112,320311,314303,314304,311313,510711,358607}
pool=[id for id,row in buffs.items() if int(row['nEffectType']) in {201,30,35,36,39,45,54,62,66}]
for _ in range(1200):
 ids=rng.sample(pool,rng.randrange(0,12));ids=list(dict.fromkeys(ids+[t for t in special if t in buffs and rng.randrange(30)==0]))
 x=dict(actorId=1,tankId=10000064,alive=rng.randrange(20)!=0,stasis=rng.randrange(20)==0,draculaRitual=rng.randrange(20)==0,caoCaoHostage=rng.randrange(20)==0,
  worldBossBeam=rng.randrange(20)==0,doraTravel=rng.randrange(20)==0,forcedBasicActor=rng.choice([0,1,2]),forcedUntil=rng.choice([0,4000]),baseSpeed=rng.randrange(50,600),baseFireInterval=rng.randrange(50,2000),
  crystalSpeedBonus=rng.choice(['0','.15','-.5']),crystalAttackSpeedBonus=rng.choice(['0','.1','.3']),guildSpeedFactor=rng.choice(['1','.5','.75']),guildAttackSpeedFactor=rng.choice(['1','.5','.75']),
  pveNpc=rng.choice([True,False]),localDookuSlowCasters=[2],nuclearPveCasters=[3],
  buffs=[dict(template=t,instance=400000000+i,caster=rng.choice([1,2,3]),started=rng.randrange(1000),end=rng.choice([1500,4000,8000]),stacks=rng.randrange(1,4)) for i,t in enumerate(ids)])
 actor=Participant(x);now=3000
 expected=dict(speed=actor._speed(now),interval=actor.fire_interval(now),blocked=[actor.blocked(a,now) for a in ('move','attack')],
  sealed=[actor.skill_sealed(s,now) for s in (0,1,2,10,4)],immune=[actor.cc_immune(now,slow=s) for s in (False,True)])
 cases.append(dict(input=x,expected=expected))
out=root/'tests'/'fixtures'/'python-control-golden.json';out.write_text(json.dumps(dict(vectors=cases),indent=2),encoding='utf-8');print(f'{len(cases)} control/speed vectors -> {out}')
