// Actual C# GATE + source result opcode. No injected result or fake acknowledgement.
import assert from 'node:assert/strict';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
import {makeNativeClient} from './native-test-client.mjs';
const[root,base]=process.argv.slice(2);
const{encodeExitBattleEnd}=await import(pathToFileURL(path.join(root,'client/www/html5/combat_protocol.js')).href);
let c;
try{
 c=await makeNativeClient(root,base);
 await c.saveBotSetup({mode:'occupy_desert',allies:[],enemies:[],bot_ai:'legacy',bot_ai_allies:'legacy',bot_ai_enemies:'legacy'});
 await c.createRoom();
 const api=c.api.bind(c);let profileCommands=0;
 c.api=(route,method,body,...args)=>{if(route==='/api/game/commands'&&body?.messageId===613)profileCommands++;return api(route,method,body,...args);};
 await assert.rejects(c.request(c.gate,encodeExitBattleEnd(),p=>p.type==='backToMain'),/Trận chưa có kết quả chính thức/,'unfinished match is rejected by the room authority, not a profile mutation handler');
 assert.equal(profileCommands,0,'C613 must never be sent as a profile mutation');
 await c.leaveRoom();
 const response=await c.request(c.gate,encodeExitBattleEnd(),p=>p.type==='backToMain');
 assert.equal(response.type,'backToMain');assert.equal(c.state.play.phase,'lobby');
 assert.equal(profileCommands,0);
 console.log('PASS result acknowledgement uses actual GATE; active match rejection and repeated lobby acknowledgement never mutate profile');
}finally{if(c){try{await c.logout();}catch{c.disconnect();}if(c.closingGame)await c.closingGame;}}
