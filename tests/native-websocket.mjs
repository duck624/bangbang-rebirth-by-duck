// Test-only browser WebSocket surface using Node's HTTP/TCP. No third-party modules,
// no fake server replies. Cookies are sent to the isolated same-origin C# server.
import http from 'node:http';
import {randomBytes,createHash} from 'node:crypto';
export function browserSocketFor(origin,getCookie){
  return class BrowserTestSocket {
    static OPEN=1;static CLOSED=3;
    constructor(url){
      const target=new URL(url),allowed=new URL(origin);
      if(target.protocol!=='ws:'||target.host!==allowed.host)throw new Error('Test WebSocket must stay on isolated origin');
      this.readyState=0;this.buffer=Buffer.alloc(0);this.parts=[];
      const key=randomBytes(16).toString('base64');
      this.request=http.request({hostname:target.hostname,port:target.port,path:target.pathname+target.search,
        headers:{Host:target.host,Connection:'Upgrade',Upgrade:'websocket','Sec-WebSocket-Key':key,'Sec-WebSocket-Version':'13',Origin:origin,Cookie:getCookie()}});
      this.request.on('upgrade',(response,socket,head)=>{
        const expected=createHash('sha1').update(key+'258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64');
        if(response.headers['sec-websocket-accept']!==expected){socket.destroy();return this.fail(new Error('Invalid WebSocket handshake'));}
        this.socket=socket;this.readyState=1;
        socket.on('data',chunk=>{try{this.feed(chunk);}catch(error){this.fail(error);socket.destroy();}});
        socket.on('error',error=>this.fail(error));socket.on('close',()=>this.finish());
        if(head.length)this.feed(head);
      });
      this.request.on('response',response=>{response.resume();this.fail(new Error('WebSocket HTTP '+response.statusCode));});
      this.request.on('error',error=>this.fail(error));this.request.end();
    }
    fail(error){if(process.env.BANGBANG_TEST_SOCKET_DIAGNOSTICS==='1')console.error('Native test transport:',error.name,error.message);this.onerror?.(error);this.finish();}
    finish(){if(this.readyState===3)return;this.readyState=3;this.onclose?.({code:this.closeCode||1006});}
    frame(opcode,payload=Buffer.alloc(0)){
      const body=Buffer.from(payload);if(body.length>65535)throw new Error('Test frame too large');
      const mask=randomBytes(4),header=Buffer.alloc(body.length<126?6:8);header[0]=0x80|opcode;
      let offset=2;if(body.length<126)header[1]=0x80|body.length;else{header[1]=0x80|126;header.writeUInt16BE(body.length,2);offset=4;}
      mask.copy(header,offset);for(let i=0;i<body.length;i++)body[i]^=mask[i%4];
      this.socket?.write(Buffer.concat([header,body]));
    }
    send(value){if(this.readyState!==1)throw new Error('WebSocket not open');this.frame(2,Buffer.from(value));}
    close(code=1000,reason=''){
      if(this.readyState===3)return;if(!this.socket){this.request.destroy();return this.finish();}
      if(this.readyState===2)return;this.readyState=2;this.closeCode=code;
      const reasonBytes=Buffer.from(reason);const body=Buffer.alloc(2+reasonBytes.length);body.writeUInt16BE(code);reasonBytes.copy(body,2);this.frame(8,body);
    }
    feed(chunk){
      this.buffer=Buffer.concat([this.buffer,chunk]);if(this.buffer.length>131072)throw new Error('Test socket buffer exceeded');
      while(this.buffer.length>=2){
        const header=this.buffer[0],masked=!!(this.buffer[1]&0x80),opcode=header&15;let length=this.buffer[1]&127,offset=2;
        if(masked)throw new Error('Server frame must not be masked');
        if(length===126){if(this.buffer.length<4)return;length=this.buffer.readUInt16BE(2);offset=4;}
        else if(length===127){if(this.buffer.length<10)return;const size=this.buffer.readBigUInt64BE(2);if(size>131072n)throw new Error('Frame too large');length=Number(size);offset=10;}
        if(this.buffer.length<offset+length)return;const payload=this.buffer.subarray(offset,offset+length);this.buffer=this.buffer.subarray(offset+length);
        if(opcode===8){this.closeCode=payload.length>=2?payload.readUInt16BE():1000;const reply=this.readyState===1;this.readyState=2;if(reply)this.frame(8,payload);this.buffer=Buffer.alloc(0);this.parts=[];this.socket.end();return;}
        if(opcode===9){this.frame(10,payload);continue;}if(opcode===10)continue;
        if(![0,2].includes(opcode))throw new Error('Expected binary server data');
        this.parts.push(payload);if(header&0x80){const bytes=Buffer.concat(this.parts);this.parts=[];this.onmessage?.({data:bytes.buffer.slice(bytes.byteOffset,bytes.byteOffset+bytes.byteLength)});}
      }
    }
  };
}
