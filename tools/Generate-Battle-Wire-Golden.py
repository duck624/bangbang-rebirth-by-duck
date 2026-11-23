"""Extract only pure source serializers for byte-level C# regression."""
import ast
import json
from pathlib import Path
import struct
root=Path(__file__).resolve().parents[1];source=root.parent/'BangBang_Offline'/'server'
scope=dict(struct=struct)
for file,names in [('combat_protocol.py',{'props','scene','skill_event','move_event','stop_move'}),('battle_entry.py',{'_tank_info'})]:
 tree=ast.parse((source/file).read_text(encoding='utf-8'))
 body=[n for n in tree.body if isinstance(n,ast.FunctionDef) and n.name in names]
 assert len(body)==len(names)
 exec(compile(ast.Module(body=body,type_ignores=[]),'<pure wire>','exec'),scope)
vectors=[]
def add(kind,x,b):vectors.append(dict(kind=kind,input=x,hex=b.hex()))
for level in range(1,7):
 x=dict(obj_id=level,acct_id=30000000+level,name='Người chơi '+str(level),level=level,camp=1 if level%2 else 2,
        position=[444,612],hp=1923,mp=150,max_hp=2500,shield=321,max_mp=200,battle_level=3,battle_exp=127,lives=-1)
 add('actor',x,scope['_tank_info'](**x))
for n in range(20):
 x=dict(skill=351301,slot=2,count=(n%4)-1,end=2**53+123+n,next_charge=2**53+456+n)
 add('props',x,scope['props'](**x))
 x=dict(position=[24.5+n,-18.5-n],speed=175,kind=5,owner=n+1)
 add('move',x,scope['move_event'](**x))
 x=dict(skill=351201,start=[48.5+n,160.5],dest=[100,250.5],target=n+2,owner=n+1,ready=n%2)
 add('skill',x,scope['skill_event'](**x))
m=scope['move_event']((444,612),175,0,1)
f=struct.pack('<IIhhhhhI',(2<<26)+5,1,444,612,780,804,700,351100)
s=scope['skill_event'](351201,(444,612),(780,804),2)
v=[m],[f],[s],[struct.pack('<Ii',2,997)],[struct.pack('<Ii',1,100)],[struct.pack('<I',7)],[struct.pack('<I',8)],[struct.pack('<I',9)],[struct.pack('<Ii',1,200)]
body=scope['scene'](moves=v[0],fires=v[1],skills=v[2],hp=v[3],mp=v[4],blown_bullets=v[5],removed=v[6],expired_bullets=v[7],shields=v[8])[1]
add('scene',{'vectors':[[r.hex() for r in a] for a in v]},body)
output=root/'tests'/'fixtures'/'python-battle-wire-golden.json';output.write_text(json.dumps(dict(vectors=vectors),indent=2),encoding='utf-8')
print(f'{len(vectors)} native battle ABI vectors -> {output}')
