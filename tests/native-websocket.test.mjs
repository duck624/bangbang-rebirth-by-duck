import assert from 'node:assert/strict';
import {browserSocketFor} from './native-websocket.mjs';
const Socket=browserSocketFor('http://127.0.0.1:12345',()=>''),s=Object.create(Socket.prototype);
let ended=false,messages=0,closed=0,code;
Object.assign(s,{readyState:1,buffer:Buffer.alloc(0),parts:[],socket:{write(){assert.equal(ended,false,'cannot write after close acknowledgement');},end(){ended=true;}},onmessage(){messages++;},onclose(e){closed++;code=e.code;}});
// A TCP chunk can contain the peer close followed by bytes already in flight.
s.feed(Buffer.from([0x88,0x02,0x03,0xe8,0x89,0x00,0x82,0x01,0x01]));
assert.equal(s.readyState,2);assert.equal(messages,0);assert.equal(ended,true);
s.finish();s.finish();assert.equal(closed,1);assert.equal(code,1000);
console.log('PASS test WebSocket close is terminal, suppresses trailing callbacks and reports one normal close');

const stream=Object.create(Socket.prototype);const lengths=[];
Object.assign(stream,{readyState:1,buffer:Buffer.alloc(0),parts:[],onmessage(e){lengths.push(e.data.byteLength);}});
for(const length of [125,126,127,128,32768]){
 const header=Buffer.alloc(length<126?2:4);header[0]=0x82;header[1]=length<126?length:126;
 if(length>=126)header.writeUInt16BE(length,2);
 const frame=Buffer.concat([header,Buffer.alloc(length,0x31)]);
 stream.feed(frame.subarray(0,3));stream.feed(frame.subarray(3));
}
assert.deepEqual(lengths,[125,126,127,128,32768]);
console.log('PASS native test transport parses split payload lengths125/126/127/128/32768 without treating127-byte payload as a64-bit header');
