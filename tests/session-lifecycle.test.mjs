import assert from 'node:assert/strict';
import {makeNativeClient,until} from './native-test-client.mjs';
const [root,base]=process.argv.slice(2);
const makeClient=()=>makeNativeClient(root,base);
let host,guest;
async function begin(mode='occupy_desert'){
 await host.saveBotSetup({mode,allies:[],enemies:[],bot_ai:'legacy',bot_ai_allies:'legacy',bot_ai_enemies:'legacy'});
 await host.createRoom();const code=host.state.multiplayer.room.code;
 await guest.joinRoomCode(code);await guest.setReady(true);await host.startMatch();
 await until(()=>guest.state.play.phase==='selecting','both selecting');return code;
}
async function confirm(){
 await host.selectTank(10000077);await guest.selectTank(10000064);await host.confirmTank();await guest.confirmTank();
}
try{
 host=await makeClient();guest=await makeClient();
 // A restore supersedes an old pending action; its finally must not change the new view.
 let release;const held=new Promise(resolve=>{release=resolve;});
 const stale=host.action('old-session',['lobby'],()=>held);
 const restored=await host.restore();release('obsolete result');assert.equal(await stale,null,'old action cannot publish a result into the new session');
 assert.equal(restored,true);assert.equal(host.state.play.busy,'');
 assert.equal(host.state.flow.generation,host.generation);
 console.log('PASS restore supersedes pending action without a stuck busy flag');
 const roomCommand=host.roomCommand.bind(host);let releaseStatus;
 host.state.multiplayer.received=false;
 host.roomCommand=(action,...args)=>action==='status'?new Promise(resolve=>{releaseStatus=resolve;}):roomCommand(action,...args);
 const oldCreate=host.createRoom(),cancelled=assert.rejects(oldCreate,/Phiên phòng đã thay đổi/);
 await until(()=>releaseStatus,'pending room preflight');host.roomCommand=roomCommand;
 await host.restore();releaseStatus();await cancelled;
 assert.equal(host.state.multiplayer.room,null);assert.equal(host.state.play.phase,'lobby');
 console.log('PASS pending room creation cannot create a room in a superseding session');
 const observed=host.gate,sequence=observed.sequence,receive=observed.socket.onmessage;let messages=0;
 observed.socket.onmessage=event=>{messages++;receive(event);};
 for(let round=0;round<3;round++){
  await begin();await confirm();await until(()=>host.canControl()&&guest.canControl(),'both controllable');
  const hp=guest.combat.actors[guest.combat.selfObjectId].hp;
  const target=guest.combat.actors[guest.combat.selfObjectId];
  assert.equal(host.useSkill(2,target.objectId,target.x,target.y),true);
  await until(()=>guest.combat.actors[guest.combat.selfObjectId].hp<hp,'remote damage');
  await host.leaveRoom();await guest.leaveRoom();
  assert.equal(host.state.play.phase,'lobby');assert.equal(guest.state.play.phase,'lobby');
  assert.equal(host.combat,null);assert.equal(guest.combat,null);
 }
 observed.socket.onmessage=receive;
 const nativeFrames=observed.sequence-sequence;
 assert.ok(messages<nativeFrames,'available native frames are coalesced without a batching timer');
 console.log('PASS three consecutive battle/damage/leave cycles on the same sockets; native frames',nativeFrames,'WebSocket messages',messages);
 for(let round=0;round<3;round++){
  await begin('pk_maya');await confirm();await until(()=>host.canControl()&&guest.canControl(),'Maya entry');
  const geometry=await host.originalGeometry(1);await new Promise(resolve=>setTimeout(resolve,3300));
  host.move(3,geometry);
  assert.equal(host.state.phase,'ready');assert.equal(guest.state.phase,'ready');
  await host.leaveRoom();await guest.leaveRoom();
 }
 console.log('PASS three Maya entry/asset-geometry/active-map/leave cycles without restarting clients');
 await begin();await guest.leaveRoom();
 await until(()=>host.state.play.phase==='room','selection cancelled to waiting room');
 await host.leaveRoom();assert.equal(guest.state.play.phase,'lobby');
 console.log('PASS participant leaves selection; host can leave or start a fresh room');
 // One asset loader intentionally stays pending, like a slow browser.
 let finishAssets;host.testSetSceneLoader(()=>new Promise(resolve=>{finishAssets=resolve;}));
 await begin();await confirm();await until(()=>finishAssets&&host.state.play.phase==='loading','slow load');
 await host.leaveRoom();await guest.leaveRoom();
 finishAssets({supported:true});await new Promise(resolve=>setTimeout(resolve,100));
 assert.equal(host.state.play.phase,'lobby');assert.equal(host.combat,null);
 host.testSetSceneLoader(async()=>({supported:true}));
 await begin();await confirm();await until(()=>host.canControl()&&guest.canControl(),'next battle after cancelled loader');
 const code=host.state.multiplayer.room.code,guestAccount=guest.state.accountId;
 guest.disconnect();if(guest.closingGame)await guest.closingGame;
 await until(()=>host.state.multiplayer.room.seats.some(s=>s.account_id===guestAccount&&!s.connected),'peer disconnect');
 assert.equal(await guest.restore(),true);await until(()=>guest.canControl(),'same battle reconnect');
 assert.equal(guest.state.multiplayer.room.code,code);
 await host.leaveRoom();await guest.leaveRoom();
 console.log('PASS cancelled asset completion cannot re-enter old map; next match and reconnect work');
 // Server-driven logout closes the transport deliberately, not as an unexplained 1006.
 const gate=host.gate,closed=new Promise(resolve=>{const old=gate.socket.onclose;gate.socket.onclose=e=>{old(e);resolve(e.code);};});
 await host.api('/api/auth/logout','POST');
 assert.equal(await closed,1000,'server session end performs the WebSocket close handshake');
 host.disconnect();
 console.log('PASS server logout uses a normal close handshake');
 const badGate=guest.gate,badClosed=new Promise(resolve=>{const old=badGate.socket.onclose;badGate.socket.onclose=e=>{old(e);resolve(e.code);};});
 badGate.send(Uint8Array.from([1,0]));
 assert.equal(await badClosed,1007,'malformed native frame has an explicit protocol close status');
 guest.disconnect();if(guest.closingGame)await guest.closingGame;
 assert.equal(await guest.restore(),true);assert.equal(guest.state.play.phase,'lobby');
 console.log('PASS invalid native input closes explicitly; a fresh authenticated connection works');
}finally{
 for(const client of [host,guest])if(client){try{await client.logout();}catch{client.disconnect();}if(client.closingGame)await client.closingGame;}
}
