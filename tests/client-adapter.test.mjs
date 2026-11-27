// DOM-free integration check: original connection classes + C# HTTP backend.
// Does not exercise browser layout, CSP enforcement, Ruffle, or pixels.
import fs from 'node:fs/promises';
import path from 'node:path';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import {webcrypto,randomUUID} from 'node:crypto';
import {browserSocketFor} from './native-websocket.mjs';

const [root,base] = process.argv.slice(2);
if (!root || !base) throw new Error('Pass project root and isolated test server URL.');
const baseUrl = new URL('/html5/',base);
let cookie = '',loseNextProfileReply=false;
const context = vm.createContext({console,structuredClone,TextEncoder,TextDecoder,URL,URLSearchParams,
  AbortController,DOMException,performance,ArrayBuffer,Uint8Array,DataView,atob,btoa,crypto:webcrypto,setTimeout,clearTimeout,setInterval,clearInterval,queueMicrotask,
  WebSocket:browserSocketFor(baseUrl.origin,()=>cookie),
  location:{href:baseUrl.href,origin:baseUrl.origin,protocol:baseUrl.protocol},
  fetch:async (url,options={}) => {
    const target = new URL(url,baseUrl);
    assert.equal(target.origin,baseUrl.origin,'adapter cannot contact a different server');
    const response = await fetch(target,{...options,headers:{...options.headers,...(cookie?{Cookie:cookie}:{})}});
    const setCookie=response.headers.get('set-cookie');if(setCookie)cookie=setCookie.split(';')[0];
    if(loseNextProfileReply&&target.pathname==='/api/game/commands'){loseNextProfileReply=false;await response.arrayBuffer();throw new TypeError('simulated lost response after server commit');}
    return response;
  }});
const modules=new Map();
async function load(url){
  if(modules.has(url))return modules.get(url);
  const pathname=new URL(url).pathname;
  assert.ok(pathname.startsWith('/html5/')&&!pathname.includes('..'));
  const relative=pathname.slice(1);
  let code;
  for(const folder of ['src/BangBang.Server/wwwroot','client/www']){
    try {code=await fs.readFile(path.join(root,folder,relative),'utf8');break;} catch(error){if(error.code!=='ENOENT')throw error;}
  }
  if(code===undefined)throw new Error(`Module missing: ${relative}`);
  const module=new vm.SourceTextModule(code,{context,identifier:url});modules.set(url,module);
  return module;
}
const module=await load(new URL('csharp_connection.js',baseUrl).href);
await module.link((specifier,parent)=>load(new URL(specifier,parent.identifier).href));
await module.evaluate();
const Connection=module.namespace.M81337Connection;
const storage=new Map();context.localStorage={getItem:key=>storage.get(key)??null,setItem:(key,value)=>storage.set(key,String(value)),removeItem:key=>storage.delete(key)};
let latest;const client=new Connection(state=>latest=state);
assert.equal(await client.restore(),false,'anonymous restore stays on login');
const username='ui_'+randomUUID().replaceAll('-','').slice(0,12),password='Adapter-test-only-438';
await client.register(username,password);
assert.equal(latest.phase,'ready');assert.equal(latest.username,username);assert.ok(latest.accountId>0);
assert.equal(latest.meta.tanks.length,91);assert.ok(latest.meta.tanks.every(t=>t.level===6));
assert.equal(latest.meta.tanks.find(t=>t.tankId===10000064).externalId,463,'native level6 look');
await client.setPrimaryTank(latest.meta.tanks.find(t=>t.tankId===10000064).uuid);
assert.equal(latest.meta.tanks.find(t=>t.selected).tankId,10000064,'server-confirmed selection');
const accountId=latest.accountId;
client.disconnect();await client.restore();
assert.equal(latest.flow.generation,client.generation,'restored presentation uses the active session');
assert.equal(latest.accountId,accountId);assert.equal(latest.meta.tanks.find(t=>t.selected).tankId,10000064,'reload selection');
await client.createRoom();assert.equal(latest.play.phase,'room');assert.equal(latest.multiplayer.room.seats.length,10);
await client.startMatch();assert.equal(latest.play.phase,'selecting');
await client.selectTank(10000077);assert.equal(latest.play.selection.selectedTankId,10000077);
await assert.rejects(client.confirmTank(),/đang chuyển tiếp|Phòng đấu bot hỗ trợ tối đa 5v5/,'unported battle cannot emit a fake start');
await client.leaveRoom();assert.equal(latest.play.phase,'lobby');
await client.createRoom();assert.equal(latest.play.phase,'room');
await client.leaveRoom();assert.equal(latest.play.phase,'lobby','second native room needs no game restart');
await assert.rejects(client.strengthenTank(latest.meta.tanks.find(t=>t.tankId===10000064).uuid),/cường hóa|nguyên liệu/,'upgrade does not bypass source recipes');
loseNextProfileReply=true;
await assert.rejects(client.saveSettingFlags(777),/Chưa rõ kết quả/);
assert.ok([...storage.keys()].some(k=>k.startsWith('bangbang.csharp.pending.')));
client.disconnect();await client.restore();assert.equal(latest.meta.settings.settingFlag,777);
assert.ok(![...storage.keys()].some(k=>k.startsWith('bangbang.csharp.pending.')),'restore resolves committed operation without resending');
await client.saveSettingFlags(123);assert.equal(latest.meta.settings.settingFlag,123);
await client.savePlayerOptions({skillSlot:[]});assert.equal(latest.meta.settings.options.skillSlot.length,0);
const helper=latest.meta.containers[5].items.find(item=>item.templateId===4440004);
assert.ok(helper);await client.equipCompanion(helper.uuid);assert.equal(latest.companions.activeUuid,helper.uuid);
const chip=latest.meta.containers[3].items.find(item=>item.templateId===3700002);
await client.feedCompanion(helper.uuid,chip.uuid);assert.equal(latest.meta.containers[3].items.find(item=>item.templateId===3700002).count,9);
client.disconnect();await client.restore();assert.equal(latest.companions.activeUuid,helper.uuid);
const goods=await client.publicQuery('capi/normalshopquery.php');assert.equal(goods.offers.length,207);
await assert.rejects(client.prepareShop({kind:'buy',goods_id:998005119,payment:'primary',quantity:1}),/Không đủ/,'source shop does not grant free purchases');
await client.logout();assert.equal(latest.phase,'idle');assert.equal(latest.accountId,null);
assert.equal(await client.login(username,'wrong-password'),false,'wrong password stays on login');
assert.equal(await client.login(username,password),true,'login existing C# account');
await client.logout();
console.log('PASS original-class adapter: auth, native level6 look, 91 persisted lv6 tanks, settings, companion feed/equip, source shop, persisted selection, reload, guards and logout');
