// Real C# round packets decoded by the unchanged source JS reducer. No DOM/pixel claim.
import fs from 'node:fs/promises';
import path from 'node:path';
import vm from 'node:vm';
import assert from 'node:assert/strict';
const root=process.argv[2],cache=new Map();
const context=vm.createContext({console,structuredClone,TextDecoder,TextEncoder,ArrayBuffer,Uint8Array,DataView,performance});
async function load(name){
 if(cache.has(name))return cache.get(name);
 const module=new vm.SourceTextModule(await fs.readFile(path.join(root,'client/www/html5',name),'utf8'),{context,identifier:name});
 cache.set(name,module);return module;
}
const entry=new vm.SourceTextModule("export * from './combat_state.js'; export {decodePacket} from './protocol_m4.js';",{context,identifier:'entry.js'});
await entry.link((s,m)=>load(path.posix.normalize(path.posix.join(path.posix.dirname(m.identifier),s))));await entry.evaluate();
const {createCombatState,applyCombatPacket,decodePacket}=entry.namespace;
const cases=JSON.parse(await fs.readFile(path.join(root,'.run/survival-wire.json'),'utf8'));
for(const c of cases){
 const state=createCombatState({sceneId:1001,mapId:c.map,roomType:3},30000001,1000);
 const apply=(state,frames,now)=>{for(const f of frames){const bytes=Uint8Array.from(Buffer.from(f.payload,'base64'));const p=decodePacket({msgId:f.id,payload:bytes});if(p)applyCombatPacket(state,p,now);}};
 apply(state,c.initial,4000);assert.equal(state.selfObjectId,1);assert.equal(state.deathRound.number,1);assert.equal(state.deathRound.phase,'playing');
 apply(state,c.winner,4001);assert.equal(state.scores.camp1,1);assert.equal(state.deathRound.phase,'result');assert.equal(state.deathRound.alive.camp2,0);
 apply(state,c.reset,9001);assert.equal(state.scores.camp1,1);assert.equal(state.deathRound.number,2);assert.equal(state.deathRound.phase,'playing');
 assert.equal(state.actors['1'].hp,state.actors['1'].maxHp);assert.equal(state.actors['2'].hp,state.actors['2'].maxHp);
 assert.equal(state.objectsReady,true);assert.equal(state.selfSnapshotReceived,true);assert.ok(Object.values(state.objects).some(o=>!o.removed));assert.equal(Object.keys(state.projectiles).length,0);
 const restored=createCombatState({sceneId:1001,mapId:c.map,roomType:3},30000001,9001);apply(restored,c.reconnect,9001);
 assert.equal(restored.scores.camp1,1);assert.equal(restored.deathRound.number,2);assert.equal(restored.actors['2'].hp,state.actors['2'].hp);
 console.log('PASS source JS survival map'+c.map+': one trophy, reset self/opponent/map, next round and reconnect');
}
