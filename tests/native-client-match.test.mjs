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
    AbortController,DOMException,performance,atob,btoa,crypto:webcrypto,setTimeout,clearTimeout,setInterval,clearInterval,queueMicrotask,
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
  const name='jsduel_'+randomUUID().replaceAll('-','').slice(0,12);await client.register(name,'Native-client-test-874');return client;
}
async function until(predicate,message){
  const end=performance.now()+12000;
  while(!predicate()){if(performance.now()>end)throw new Error('Timed out: '+message);await new Promise(done=>setTimeout(done,20));}
}
let host,guest;
try{
  host=await makeClient();guest=await makeClient();
  await host.saveBotSetup({mode:'test',allies:[],enemies:[],bot_ai:'legacy',bot_ai_allies:'legacy',bot_ai_enemies:'legacy'});
  const duels=[{host:10000077,guest:10000064,slot:2},
    {host:10000019,guest:10000003,slot:1},{host:10000001,guest:10000032,slot:10},
    {host:10000029,guest:10000019,slot:10},{host:10000032,guest:10000064,slot:2},{host:10000033,guest:10000003,slot:0},
    {host:10000031,guest:10000019,slot:1},{host:10000002,guest:10000031,slot:1},
    {host:10000008,guest:10000002,slot:10},{host:10000038,guest:10000003,slot:1},
    {host:10000039,guest:10000032,slot:1},{host:10000047,guest:10000039,slot:10},{host:10000041,guest:10000047,slot:1},
    {host:10000043,guest:10000041,slot:1},{host:10000048,guest:10000043,slot:10},{host:10000051,guest:10000048,slot:10},{host:10000063,guest:10000051,slot:1},
    {host:10000100,guest:10000063,slot:1},{host:10000045,guest:10000100,slot:1},
    {host:10000069,guest:10000045,slot:10},{host:10000089,guest:10000069,slot:1},
    {host:10000090,guest:10000089,slot:1},{host:10000065,guest:10000090,slot:1},
    {host:10000103,guest:10000065,slot:1},{host:10000107,guest:10000103,slot:1},
    {host:10000105,guest:10000107,slot:1},{host:10000112,guest:10000105,slot:1},
    {host:10000037,guest:10000032,slot:0},{host:10000073,guest:10000032,slot:1},
    {host:10000085,guest:10000032,slot:10},{host:10000034,guest:10000032,slot:1},
    {host:10000050,guest:10000032,slot:10},{host:10000035,guest:10000032,slot:10},
    {host:10000059,guest:10000032,slot:1},{host:10000074,guest:10000032,slot:10},
    {host:10000079,guest:10000032,slot:0},{host:10000049,guest:10000032,slot:1},
    {host:10000053,guest:10000032,slot:1},
    {host:10000058,guest:10000032,slot:0},
    {host:10000071,guest:10000032,slot:0},
    {host:10000086,guest:10000032,slot:0},
    {host:10000104,guest:10000032,slot:0},
    {host:10000036,guest:10000032,slot:2},
    {host:10000046,guest:10000032,slot:0},
    {host:10000066,guest:10000032,slot:2},
    {host:10000067,guest:10000032,slot:1},
    {host:10000075,guest:10000032,slot:10},
    {host:10000078,guest:10000032,slot:0},
    {host:10000088,guest:10000032,slot:1},
    {host:10000096,guest:10000032,slot:0},
    {host:10000099,guest:10000032,slot:10},
    {host:10000101,guest:10000032,slot:0},
    {host:10000102,guest:10000032,slot:1},
    {host:10000042,guest:10000032,slot:1},
    {host:10000081,guest:10000032,slot:1},
    {host:10000060,guest:10000032,slot:10},
    {host:10000062,guest:10000032,slot:1},
      {host:10000082,guest:10000032,slot:0},
      {host:10000044,guest:10000032,slot:0},
      {host:10000061,guest:10000032,slot:0,setup:10},
      {host:10000070,guest:10000032,slot:1},
      {host:10000076,guest:10000032,slot:1},
      {host:10000092,guest:10000032,slot:0},
      {host:10000093,guest:10000032,slot:0},
      {host:10000052,guest:10000032,slot:0},
      {host:10000095,guest:10000032,slot:0},
      {host:10000030,guest:10000032,slot:0},
      {host:10000040,guest:10000032,slot:1},
      {host:10000108,guest:10000032,slot:0},
      {host:10000109,guest:10000032,slot:2},
      {host:10000110,guest:10000032,slot:1},
      {host:10000114,guest:10000032,slot:0},
      {host:10000072,guest:10000032,slot:0},
      {host:10000083,guest:10000032,slot:0},
      {host:10000098,guest:10000032,slot:0},
      {host:10000106,guest:10000032,slot:0},
      {host:10000111,guest:10000032,slot:0},
      {host:10000094,guest:10000032,slot:2,setup:2,setupDelay:100},
      {host:10000097,guest:10000032,slot:1},
      {host:10000113,guest:10000032,slot:1},
      {host:10000056,guest:10000032,slot:1},
      {host:10000084,guest:10000032,slot:1},
      {host:10000087,guest:10000032,slot:1},
      {host:10000054,guest:10000032,slot:1},
      {host:10000057,guest:10000032,slot:0},
      {host:10000080,guest:10000032,slot:1},
      {host:10000091,guest:10000032,slot:1},
      {host:10000115,guest:10000032,slot:1},
      {host:10000055,guest:10000032,slot:10}];
  assert.equal(host.nativeBattleTankIds.length,91,'server provides the explicit tested executor allowlist');
  for(let round=0;round<duels.length;round++){
    const duel=duels[round];console.log(`ROUND ${round+1}/${duels.length} tank${duel.host}/slot${duel.slot}`);
    await host.createRoom();const code=host.state.multiplayer.room.code;
    await guest.joinRoomCode(code);await guest.setReady(true);await host.startMatch();
    await until(()=>guest.state.play.phase==='selecting','guest selection');
    await host.selectTank(duel.host);await guest.selectTank(duel.guest);
    await host.confirmTank();await guest.confirmTank();
    try{await until(()=>host.canControl()&&guest.canControl(),`both original JS clients complete scene barrier tank${duel.host}/round${round+1}`);}
    catch(error){console.log('BARRIER STATE',JSON.stringify({host:{phase:host.state.play.phase,error:host.state.play.error,received:host.state.play.scene?.received,objectsReady:host.combat?.objectsReady},guest:{phase:guest.state.play.phase,error:guest.state.play.error,received:guest.state.play.scene?.received,objectsReady:guest.combat?.objectsReady}}));throw error;}
    assert.equal(host.combat.selfObjectId,1);assert.equal(guest.combat.selfObjectId,2);
    assert.equal(host.state.play.scene.mapId,101);assert.equal(guest.combat.objectsReady,true);
    if(duel.setup!==undefined){
      const target=guest.combat.actors[2];assert.equal(host.useSkill(duel.setup,2,target.x,target.y),true);
      // Angel changes form via its actual500ms dash; wait for that source motion, never stretch attack range.
      const ready=performance.now()+(duel.setupDelay??650);await until(()=>performance.now()>=ready&&(duel.setupDelay!==undefined||Math.hypot(host.combat.actors[1].x-target.x,host.combat.actors[1].y-target.y)<216),'source setup completed');
    }
    const victim=guest.combat.actors[2],hp=victim.hp;
    assert.equal(host.useSkill(duel.slot,2,victim.x,victim.y),true);
    await until(()=>guest.combat.actors[2].hp<hp,`server damage reduced by original combat state: tank${duel.host}/slot${duel.slot}/round${round+1}`);
    await until(()=>host.combat.actors[2].hp===guest.combat.actors[2].hp,'viewers converge on the same authoritative HP');
    assert.ok(host.combat.skills['1']['2'],'native Space timer enters the real source hotbar model');
    if([10000032,10000045,10000053,10000046,10000042].includes(duel.host))assert.equal(host.combat.skills['1']['10'],undefined,'source two-active tank has no invented R');
    if(round===0){
      const account=guest.state.accountId,damagedHp=guest.combat.actors[2].hp;
      guest.disconnect();if(guest.closingGame)await guest.closingGame;
      await until(()=>host.state.multiplayer.room.seats.some(s=>s.account_id===account&&!s.connected),'server observes guest transport disconnect');
      await guest.restore();await until(()=>guest.canControl(),'original client resumes existing authoritative match');
      assert.equal(guest.combat.selfObjectId,2);assert.equal(guest.combat.actors[2].hp,damagedHp,'reconnect never resets damaged actor HP');
      assert.equal(guest.state.multiplayer.room.code,code,'reconnect retains the same room');
    }
    await host.leaveRoom();await guest.leaveRoom();
    assert.equal(host.state.play.phase,'lobby');assert.equal(guest.state.play.phase,'lobby');
    assert.equal(host.combat,null);assert.equal(guest.combat,null);
  }
  await guest.useActualAssetGate();
  await host.createRoom();await guest.joinRoomCode(host.state.multiplayer.room.code);await guest.setReady(true);await host.startMatch();
  await until(()=>guest.state.play.phase==='selecting','asset-rejection fixture selection');
  await host.selectTank(10000077);await guest.selectTank(10000064);await host.confirmTank();await guest.confirmTank();
  await until(()=>guest.state.play.render?.phase==='error','actual source map101 asset rejection');
  assert.equal(guest.state.play.phase,'loading','unsupported renderer never acknowledges entry into a blank scene');
  assert.equal(guest.canControl(),false);assert.match(guest.state.play.render.message,/tài nguyên/);
  await host.leaveRoom();await guest.leaveRoom();
  assert.equal(guest.state.play.phase,'lobby','missing art still permits returning to lobby');
  console.log('PASS actual source asset gate rejects map101 before scene acknowledgement; error and leave remain available. The headless duel is not visual gameplay acceptance.');
  console.log('PASS original-JS native duels: ninety-one explicit source kits across eighty-nine matches, actual load barrier, source hotbar/HP reducers, authoritative remote damage, same-room reconnect preserving HP and repeated leave/rejoin without restart. No pixel QA.');
}finally{
  for(const client of [host,guest])if(client){try{await client.logout();}catch{client.disconnect();}if(client.closingGame)await client.closingGame;}
}
