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
    const assets=sharedAssets??=new assetsModule.namespace.M6Assets();
    const catalog=await assets.loadCatalog();
    sceneLoader=async(scene,account)=>assetsModule.namespace.sceneDependencies(catalog,scene,account);
  };
  client.getAim=()=>{
    const me=client.combat?.selfObjectId,enemy=Object.values(client.combat?.actors||{}).find(a=>a.objectId!==me);
    return enemy?{x:enemy.x,y:enemy.y}:null;
  };
  const geometries=new Map();let sharedAssets;
  client.originalGeometry=async(mapId)=>{
    if(geometries.has(mapId))return geometries.get(mapId);
    const assetsModule=await load(new URL('m6_assets.js',url).href);
    if(assetsModule.status==='unlinked')await assetsModule.link((s,m)=>load(new URL(s,m.identifier).href));await assetsModule.evaluate();
    const assets=sharedAssets??=new assetsModule.namespace.M6Assets();const catalog=await assets.loadCatalog();
    const geometryModule=await load(new URL('battle_geometry.js',url).href);
    if(geometryModule.status==='unlinked')await geometryModule.link((s,m)=>load(new URL(s,m.identifier).href));await geometryModule.evaluate();
    const geometry=geometryModule.namespace.createBattleGeometry(catalog.maps[String(mapId)],catalog);geometries.set(mapId,geometry);return geometry;
  };
  const name='jsduel_'+randomUUID().replaceAll('-','').slice(0,12);await client.register(name,'Native-client-test-874');return client;
}
async function until(predicate,message){
  const end=performance.now()+12000;
  while(!predicate()){if(performance.now()>end)throw new Error('Timed out: '+message);await new Promise(done=>setTimeout(done,20));}
}
let host,guest;
try{
 host=await makeClient();guest=await makeClient();await host.useActualAssetGate();await guest.useActualAssetGate();
 for(const[mode,map]of [['pk_snow',4],['occupy_desert',7],['pk_polar',34],['occupy_tomb',9],['occupy_freight',10],['occupy_military',37],['pk_totem',18],['pk_cow',20],['pk_mine',36],['base_mineral',12],['base_ruins',14],['pk_fortress',35],['base_town',50],['base_polar',169],['occupy_quicksand',170],['pk_maya',1],['pk_fastfood',17],['pk_robo',19],['pk_lightning',21],['escort_bomb',70],['death_mine',30],['death_city',40],['occupy_desert',7]]){
  await host.saveBotSetup({mode,allies:[],enemies:[],bot_ai:'legacy',bot_ai_allies:'legacy',bot_ai_enemies:'legacy'});
  await host.createRoom();assert.equal(host.state.flow.generation,host.generation,'presentation bound to active session');assert.equal(host.state.flow.mapId,map,'native room map displayed');const code=host.state.multiplayer.room.code;await guest.joinRoomCode(code);await guest.setReady(true);await host.startMatch();
  await until(()=>guest.state.play.phase==='selecting','map selection');
  for(const c of [host,guest]){assert.equal(c.state.flow.roster.length,2,'selection displays both real players');assert.ok(c.state.flow.selection.deadlineAt>Date.now(),'selection countdown uses native deadline');}
  await host.selectTank(10000077);await guest.selectTank(10000064);await host.confirmTank();await guest.confirmTank();
  await until(()=>host.canControl()&&guest.canControl(),'actual source objects-ready barrier');
  assert.equal(host.state.flow.mapId,map,'loading map follows accepted scene');assert.equal(host.state.flow.roster.length,2);assert.equal(host.state.flow.localLoad.stage,'ready','local load lifecycle completes');assert.equal(host.combat.mapId,map);assert.ok(Object.keys(host.combat.objects).length>0,'map has actual NPC snapshots');
  assert.equal(Object.keys(host.combat.stats).length,2,'entry contains real player stats rather than an empty marker');
  assert.equal(Object.keys(host.combat.actors).length,2,'static NPCs never masquerade as player tanks');
  if([7,9,10,37,170].includes(map))assert.equal(Object.keys(host.combat.flags).length,[9,10,170].includes(map)?3:1,'capture maps use actual native flag states');
  if(map===7){
   const enemy=guest.combat.actors[guest.combat.selfObjectId],hp=enemy.hp;assert.equal(host.useSkill(2,enemy.objectId,enemy.x,enemy.y),true);
   await until(()=>guest.combat.actors[guest.combat.selfObjectId].hp<hp,'source Zoro hits nearby actual-map opponent');
  }
  const initial=host.combat.actors[host.combat.selfObjectId],startX=initial.x;
  if(![7,18,20].includes(map))await new Promise(done=>setTimeout(done,3100));
  // Native walking prediction uses the original scene geometry. Server movement is observed on the remote client.
  const moved=host.move(3,await host.originalGeometry(map));
  if(!moved){for(const dir of [1,5,7,0,2,4,6]){const next=host.move(dir,await host.originalGeometry(map));if(next)break;}}
  if(moved)await until(()=>guest.combat.actors[host.combat.selfObjectId].motion||guest.combat.actors[host.combat.selfObjectId].x!==startX,'remote movement packet');
  if([18,20,36].includes(map)){
   const definitions=JSON.parse(await fs.readFile(path.join(root,'client/reference/battle-maps-source.json'),'utf8')).maps[String(map)];
   const authored=map===18?definitions.totems:[...definitions.barns,...definitions.cows];
   const ids=Object.values(guest.combat.objects).filter(o=>(o.objectId>>>26)===5&&!o.removed&&authored.some(d=>d.template===o.templateId)).map(o=>o.objectId).sort((a,b)=>a-b);
   assert.equal(ids.length,map===18?2:4,'source objective IDs exist independently of the two players');
   const account=guest.state.accountId;guest.disconnect();if(guest.closingGame)await guest.closingGame;
   await until(()=>host.state.multiplayer.room.seats.some(s=>s.account_id===account&&!s.connected),'transport observes source objective reconnect');
   await guest.restore();await until(()=>guest.canControl(),'original JS recovers the same objective match');assert.equal(guest.state.multiplayer.room.code,code);
   const npcRows=JSON.parse(await fs.readFile(path.join(root,'content/templates/AINpcTemplate_table.json'),'utf8'));
   const arms=JSON.parse(await fs.readFile(path.join(root,'content/templates/AINpcArmsTemplate_table.json'),'utf8'));
   for(const id of ids){
    const obj=guest.combat.objects[String(id)];assert.ok(obj&&!obj.removed,'reconnect retains existing objective identity');
    if(map===18){const npc=npcRows.find(r=>Number(r.nTemplateId)===obj.templateId);const color=Number(arms.find(r=>r.nTemplateId===npc.nArmsId).iBuffId1);assert.ok(Object.values(obj.buffs).some(b=>b.templateId===color),'totem color survives NPC-before-buff resume ordering');}
    else{assert.equal(obj.hp,-1);assert.equal(obj.maxHp,-1,'cow/barn uses the original no-HP sentinel on reconnect');}
   }
   console.log('PASS native objective reconnect',map,'IDs/color/no-HP snapshot');
  }
  if([30,40].includes(map)){assert.equal(host.combat.deathRound.number,1);assert.equal(host.combat.deathRound.phase,'playing');assert.equal(host.combat.deathRound.alive.camp1,1);assert.equal(host.combat.deathRound.alive.camp2,1);}
  if([21,70].includes(map)){
   const objects=Object.values(guest.combat.objects).filter(o=>(o.objectId>>>26)===5&&!o.removed);assert.equal(objects.length,map===21?4:2);
   const ids=objects.map(o=>o.objectId);const account=guest.state.accountId;guest.disconnect();if(guest.closingGame)await guest.closingGame;
   await until(()=>host.state.multiplayer.room.seats.some(s=>s.account_id===account&&!s.connected),'new objective disconnect');await guest.restore();await until(()=>guest.canControl(),'new objective reconnect');
   for(const id of ids){const o=guest.combat.objects[String(id)];assert.ok(o&&!o.removed);if(map===70)assert.equal(o.maxHp,7500);}
   if(map===21)assert.equal(ids.filter(id=>guest.combat.objects[String(id)].hp===-1).length,2,'two electric towers keep immortal HP sentinel');
   console.log('PASS native new objective reconnect',map,'stable identity/HP');
  }
  await host.leaveRoom();await guest.leaveRoom();assert.equal(host.state.play.phase,'lobby');assert.equal(guest.state.play.phase,'lobby');
  console.log('PASS native map',map,'entry/static objects/stats/leave',map===7?'and actual remote damage':'');
 }
}catch(error){console.error('Native map context',JSON.stringify({map:host?.combat?.mapId,hostError:host?.state?.play?.error,guestError:guest?.state?.play?.error,hostPhase:host?.state?.phase,guestPhase:guest?.state?.phase}));throw error;}finally{for(const client of [host,guest])if(client){try{await client.logout();}catch{client.disconnect();}if(client.closingGame)await client.closingGame;}}
