// Real C# sockets + untouched original JS room/combat reducers, independent accounts.
// Scene asset preparation is a DOM-free hook only: this does NOT certify browser pixels/art.
import fs from 'node:fs/promises';
import path from 'node:path';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import {webcrypto,randomUUID} from 'node:crypto';
import {browserSocketFor} from './native-websocket.mjs';
const [root,base,mapArg='50']=process.argv.slice(2),mapId=Number(mapArg),url=new URL('/html5/',base);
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
  const end=performance.now()+180000;
  while(!predicate()){if(performance.now()>end)throw new Error('Timed out: '+message);await new Promise(done=>setTimeout(done,20));}
}
let guest;
try{
 guest=await makeClient();console.log('READY synthetic visual companion');
 let room;
 const end=performance.now()+180000;
 while(!room&&performance.now()<end){await guest.refreshHall();room=guest.state.play.rooms.find(r=>r.mapId===mapId);if(!room)await new Promise(d=>setTimeout(d,500));}
 assert.ok(room,'browser host creates isolated selected-map room');await guest.joinRoomCode(String(room.roomId));await guest.setReady(true);console.log('JOINED and READY');
 await until(()=>guest.state.play.phase==='selecting','browser host starts selection');await guest.selectTank(10000064);await guest.confirmTank();console.log('SELECTED source Ichigo');
 await until(()=>guest.canControl(),'browser host finishes real asset preparation');console.log('ENTERED actual C# selected map');
 await new Promise(done=>setTimeout(done,180000));
}finally{if(guest){try{await guest.logout();}catch{guest.disconnect();}if(guest.closingGame)await guest.closingGame;}}
