"""Test-only deterministic vectors. Never used by the C# runtime or started as a game server."""
import ast
import dataclasses
import hashlib
import json
from pathlib import Path
import random
import sys
import types
from decimal import Decimal

root = Path(__file__).resolve().parents[1]
source = root.parent / 'BangBang_Offline' / 'server' / 'combat_math.py'
raw = source.read_bytes()
tree = ast.parse(raw, str(source))
# The reviewed module contains only pure arithmetic, dataclasses, standard imports.
# Reject a changed import boundary rather than starting the original application.
allowed = {'__future__', 'dataclasses', 'decimal', 'functools', 'typing'}
for node in ast.walk(tree):
    if isinstance(node, ast.Import):
        assert all(alias.name in allowed for alias in node.names)
    if isinstance(node, ast.ImportFrom):
        assert node.module in allowed
module = types.ModuleType('combat_math_golden_source')
sys.modules[module.__name__] = module
exec(compile(tree, str(source), 'exec'), module.__dict__)

def encode(value):
    if isinstance(value, Decimal): return str(value)
    if dataclasses.is_dataclass(value): return encode(dataclasses.asdict(value))
    if isinstance(value, dict): return {str(k): encode(v) for k, v in value.items()}
    if isinstance(value, (list, tuple, set, frozenset)): return [encode(v) for v in value]
    return value

rng = random.Random(20261122)
vectors = []
def add(name, args, expected): vectors.append(dict(kind=name, input=encode(args), expected=encode(expected)))
for _ in range(450):
    args = dict(raw=str(rng.randrange(0, 2000000)/1000), school=rng.choice(['physical','energy','true']),
        armor=str(rng.randrange(-150000,1000000)/100), reduction_pct=str(rng.randrange(101)/100),
        reduction_flat=str(rng.randrange(500)), penetration_pct=str(rng.randrange(101)/100), penetration_flat=str(rng.randrange(500)),
        source_condition_multiplier=str(rng.randrange(500)/100), target_class_multiplier=str(rng.randrange(500)/100),
        outgoing_bonus=str(rng.randrange(-150,250)/100), incoming_bonus=str(rng.randrange(-150,250)/100),
        reductions=[str(rng.randrange(101)/100) for _ in range(3)],
        can_critical=True, critical=False, immune=rng.randrange(10)==0, inverse_armor=rng.choice([True,False]),
        armor_constant=str(rng.choice([300,450,750])))
    if args['school']!='true': args['critical']=rng.choice([True,False])
    add('damage', args, module.damage_amount(**args))
for _ in range(100):
    args=dict(raw=str(rng.randrange(100000)/100),hp=str(rng.randrange(100000)/100),max_hp='1500',
              outgoing_bonus=str(rng.randrange(-150,300)/100),incoming_bonus=str(rng.randrange(-150,300)/100),
              wound_reductions=[str(rng.randrange(101)/100) for _ in range(3)])
    add('heal',args,module.heal(**args))
for _ in range(100):
    shields=[module.Shield('s'+str(i),str(rng.randrange(100000)/100),rng.choice(['all','physical','energy','true']),rng.randrange(3000)) for i in range(7)]
    args=dict(amount=str(rng.randrange(500000)/100),hp=str(rng.randrange(30000)/100),shields=shields,school=rng.choice(['physical','energy','true']),now_ms=1500)
    add('hit', args,module.apply_damage(**args))
for _ in range(50):
    maximum=rng.randrange(1,9); c=module.Charges(maximum,maximum,rng.randrange(1,20000))
    gap=rng.randrange(0,2000); elapsed=rng.randrange(0,100000)
    add('charges',dict(maximum=maximum,recharge=c.recharge_ms,gap=gap,elapsed=elapsed),c.spend(gap).advance(elapsed))
for a,b in [('1','3'),('2','7'),('1e40','3.14159265358979323846264338327950288419716939937510'),
            ('-1.0005','1'),('999999999999999999999999999999999999999999999999999999999999','7'),('1e-50','3')]:
    with module.localcontext(module.CTX):
        add('decimal',dict(a=a,b=b),dict(add=Decimal(a)+Decimal(b),mul=Decimal(a)*Decimal(b),div=Decimal(a)/Decimal(b)))
output=root/'tests'/'fixtures'/'python-combat-math-golden.json'
output.write_text(json.dumps(dict(source='server/combat_math.py',sha256=hashlib.sha256(raw).hexdigest(),vectors=vectors),ensure_ascii=False,indent=2),encoding='utf-8')
print(f'{len(vectors)} pure arithmetic vectors -> {output}')
