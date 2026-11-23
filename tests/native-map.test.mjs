// Real C# sockets + untouched original JS room/combat reducers, independent accounts.
// Scene asset preparation is a DOM-free hook only: this does NOT certify browser pixels/art.
import fs from 'node:fs/promises';
import path from 'node:path';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import {webcrypto,randomUUID} from 'node:crypto';
import {browserSocketFor} from './native-websocket.mjs';
const [root,base]=process.argv.slice(2),url=new URL('/html5/',base);
async function makeClient(){
  let cookie='';const storage=new Map(),modules=new Map();
  const context=vm.createContext({console,structuredClone,TextEncoder,TextDecoder,URL,URLSearchParams,ArrayBuffer,Uint8Array,DataView,
    AbortController,DOMException,performance,atob,btoa,crypto:webcrypto,document:{hidden:false,addEventListener(){},removeEventListener(){}},setTimeout,clearTimeout,setInterval,clearInterval,queueMicrotask,
    location:{href:url.href,origin:url.origin,protocol:url.protocol},
    localStorage:{getItem:k=>storage.get(k)??null,setItem:(k,v)=>storage.set(k,String(v)),removeItem:k=>storage.delete(k)},
    WebSocket:browserSocketFor(url.origin,()=>cookie),
    fetch:async(input,options={})=>{
      const target=new URL(input,url);assert.equal(target.origin,url.origin);
      const response=await fetch(target,{...options,headers:{...options.headers,...(cookie?{Cookie:cookie}:{})}});
      const value=response.headers.get('set-cookie');if(value)cookie=value.split(';')[0];return response;
    }});
  async function load(id){
    if(modules.has(id))return modules.get(id);const file=new URL(id).pathname.slice(1);assert.ok(file.startsWith('html5/')&&!file.includes('..'));
    let code;
    for(const folder of ['src/BangBang.Server/wwwroot','client/www'])try{code=await fs.readFile(path.join(root,folder,file),'utf8');break;}catch(error){if(error.code!=='ENOENT')throw error;}
    if(code===undefined)throw new Error('Missing original module '+file);
    const module=new vm.SourceTextModule(code,{context,identifier:id});modules.set(id,module);return module;
  }
  const module=await load(new URL('csharp_connection.js',url).href);await module.link((s,m)=>load(new URL(s,m.identifier).href));await module.evaluate();
  let sceneLoader=async()=>({supported:true,message:'DOM-free fixture; real sockets/reducers'});
  const client=new module.namespace.M81337Connection(()=>{},(...args)=>sceneLoader(...args));
  client.useActualAssetGate=async()=>{
    const assetsModule=await load(new URL('m6_assets.js',url).href);
    if(assetsModule.status==='unlinked')await assetsModule.link((s,m)=>load(new URL(s,m.identifier).href));
    await assetsModule.evaluate();
    const raw=JSON.parse(await fs.readFile(path.join(root,'client/www/html5/m6_asset_catalog.json'),'utf8'));
    sceneLoader=async(scene,account)=>assetsModule.namespace.sceneDependencies(raw,scene,account);
  };
  client.getAim=()=>{
    const me=client.combat?.selfObjectId,enemy=Object.values(client.combat?.actors||{}).find(a=>a.objectId!==me);
    return enemy?{x:enemy.x,y:enemy.y}:null;
  };
  client.originalGeometry=async(mapId)=>{
    const assetsModule=await load(new URL('m6_assets.js',url).href);
    if(assetsModule.status==='unlinked')await assetsModule.link((s,m)=>load(new URL(s,m.identifier).href));await assetsModule.evaluate();
    const assets=new assetsModule.namespace.M6Assets();const catalog=await assets.loadCatalog();
    const geometryModule=await load(new URL('battle_geometry.js',url).href);
    if(geometryModule.status==='unlinked')await geometryModule.link((s,m)=>load(new URL(s,m.identifier).href));await geometryModule.evaluate();
    return geometryModule.namespace.createBattleGeometry(catalog.maps[String(mapId)],catalog);
  };
  const name='jsduel_'+randomUUID().replaceAll('-','').slice(0,12);await client.register(name,'Native-client-test-874');return client;
}
async function until(predicate,message){
  const end=performance.now()+12000;
  while(!predicate()){if(performance.now()>end)throw new Error('Timed out: '+message);await new Promise(done=>setTimeout(done,20));}
}
let host,guest;
try{
 host=await makeClient();guest=await makeClient();
 for(const[mode,map]of [['pk_snow',4],['occupy_desert',7],['pk_polar',34],['occupy_desert',7]]){
  await host.saveBotSetup({mode,allies:[],enemies:[],bot_ai:'legacy',bot_ai_allies:'legacy',bot_ai_enemies:'legacy'});
  await host.createRoom();const code=host.state.multiplayer.room.code;await guest.joinRoomCode(code);await guest.setReady(true);await host.startMatch();
  await until(()=>guest.state.play.phase==='selecting','map selection');await host.selectTank(10000077);await guest.selectTank(10000064);await host.confirmTank();await guest.confirmTank();
  await until(()=>host.canControl()&&guest.canControl(),'actual source objects-ready barrier');
  assert.equal(host.combat.mapId,map);assert.ok(Object.keys(host.combat.objects).length>0,'map has actual NPC snapshots');
  assert.equal(Object.keys(host.combat.stats).length,2,'entry contains real player stats rather than an empty marker');
  assert.equal(Object.keys(host.combat.actors).length,2,'static NPCs never masquerade as player tanks');
  if(map===7){
   assert.equal(Object.keys(host.combat.flags).length,1,'capture map uses native flag state');
   const enemy=guest.combat.actors[guest.combat.selfObjectId],hp=enemy.hp;assert.equal(host.useSkill(2,enemy.objectId,enemy.x,enemy.y),true);
   await until(()=>guest.combat.actors[guest.combat.selfObjectId].hp<hp,'source Zoro hits nearby actual-map opponent');
  }
  const initial=host.combat.actors[host.combat.selfObjectId],startX=initial.x;
  if(map!==7)await new Promise(done=>setTimeout(done,3100));
  // Native walking prediction uses the original scene geometry. Server movement is observed on the remote client.
  const moved=host.move(3,await host.originalGeometry(map));
  if(map!==7)assert.ok(moved,'source geometry permits a genuine step from this spawn');
  if(moved)await until(()=>guest.combat.actors[host.combat.selfObjectId].motion||guest.combat.actors[host.combat.selfObjectId].x!==startX,'remote movement packet');
  await host.leaveRoom();await guest.leaveRoom();assert.equal(host.state.play.phase,'lobby');assert.equal(guest.state.play.phase,'lobby');
  console.log('PASS native map',map,'entry/static objects/stats/leave',map===7?'and actual remote damage':'');
 }
}finally{for(const client of [host,guest])if(client){try{await client.logout();}catch{client.disconnect();}if(client.closingGame)await client.closingGame;}}
