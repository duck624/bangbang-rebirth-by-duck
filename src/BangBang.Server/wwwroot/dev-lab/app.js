const $=id=>document.getElementById(id);
let catalog=[],selected=10000077,user=null,room=null,socket=null,state=null,sequence=Date.now(),fire=false,aim={x:470,y:340};
const keys=new Set(),images=new Map();
function status(text){$('status').textContent=text;}
async function request(path,method='GET',body){
 const options={method,credentials:'same-origin',cache:'no-store',headers:{}};
 if(body!==undefined){options.headers['Content-Type']='application/json';options.body=JSON.stringify(body);}
 const r=await fetch(path,options);
 if(r.status===204)return null;
 const data=await r.json().catch(()=>({}));
 if(!r.ok)throw Error(data.error||({401:'Bạn cần đăng nhập.',403:'Bạn không có quyền thao tác.',409:'Tài khoản hoặc kết nối đã tồn tại.',429:'Thao tác quá nhanh, thử lại sau.'}[r.status])||`HTTP ${r.status}`);
 return data;
}
function action(id,fn){$(id).addEventListener('click',()=>Promise.resolve().then(fn).catch(e=>status(e.message)));}
async function profile(){const p=await request('/api/profile');user=p.username;selected=p.selectedTankId;$('identity').textContent=user;$('authPanel').hidden=true;renderTanks();}
$('loginForm').addEventListener('submit',async e=>{e.preventDefault();try{await request('/api/auth/login','POST',{username:$('username').value,password:$('password').value});$('password').value='';await profile();status('Đã đăng nhập.');}catch(e){status(e.message);}});
action('register',async()=>{await request('/api/auth/register','POST',{username:$('username').value,password:$('password').value});status('Tạo tài khoản thành công. Bấm Đăng nhập.');});
action('logout',async()=>{if(room)await request(`/api/rooms/${room.id}/leave`,'POST');disconnect();room=null;await request('/api/auth/logout','POST');user=null;$('authPanel').hidden=false;$('identity').textContent='Chưa đăng nhập';showRoom();});
function renderTanks(){
 $('tanks').replaceChildren();const query=$('search').value.toLocaleLowerCase('vi');
 for(const t of catalog.filter(t=>t.name.toLocaleLowerCase('vi').includes(query))){
  const card=document.createElement('button');card.className='tank'+(t.id===selected?' selected':'');
  if(t.icon){const img=document.createElement('img');img.src=t.icon;img.alt='';card.append(img);if(!images.has(t.id)){const asset=new Image();asset.src=t.icon;images.set(t.id,asset);}}
  const name=document.createElement('strong');name.textContent=t.name;const tag=document.createElement('span');tag.className=t.trainingEnabled?'tag':'tag pending';tag.textContent=t.trainingEnabled?'Lab · bắn cơ bản':'Dữ liệu · chờ port';card.append(name,tag);
  card.onclick=async()=>{try{if(user)await request('/api/profile/selection','PUT',{tankId:t.id});selected=t.id;renderTanks();showSkills(t);}catch(e){status(e.message);}};$('tanks').append(card);
 }
 const t=catalog.find(t=>t.id===selected);$('selected').textContent=t?`${t.name} · HP ${t.stats.hp} · ATK ${t.stats.attack}`:'';
 if(t)showSkills(t);
}
function readableDescription(text){return text.replaceAll('#ENTER#','\n').replace(/#COLOR_[^_]*_([\s\S]*?)_END#/g,'$1').replace(/#(?:PH|EG)_([^#]+)_IC#/g,'$1');}
function showSkills(t){$('skillTitle').textContent=`${t.name} · danh mục kỹ năng`;$('skills').replaceChildren();for(const skill of t.skills){const item=document.createElement('article');const strong=document.createElement('b');strong.textContent=`${skill.name} · #${skill.id}`;const desc=document.createElement('p');desc.textContent=readableDescription(skill.description);const badge=document.createElement('span');badge.className='tag';badge.textContent='Chưa chuyển logic C#';item.append(strong,desc,badge);$('skills').append(item);}}
$('search').oninput=renderTanks;
function showRoom(){ $('roomInfo').textContent=room?`Mã: ${room.id}\nChủ: ${room.host}\n${room.members.map(m=>m.username).join(' · ')}\n${room.phase}`:'Chưa ở trong phòng.';if(room)$('roomCode').value=room.id; }
action('create',async()=>{room=await request('/api/rooms','POST',{tankId:selected});showRoom();status('Đã tạo phòng. Có thể bắt đầu một mình hoặc mời thêm một người.');});
action('join',async()=>{room=await request(`/api/rooms/${$('roomCode').value.trim().toUpperCase()}/join`,'POST',{tankId:selected});showRoom();});
action('refreshRoom',async()=>{const code=room?.id||$('roomCode').value.trim().toUpperCase();room=await request(`/api/rooms/${code}`);showRoom();if(room.phase==='running')connect();});
action('start',async()=>{if(!room)throw Error('Tạo hoặc vào phòng trước.');room=await request(`/api/rooms/${room.id}/start`,'POST');showRoom();connect();});
action('rematch',async()=>{if(!room)return;disconnect();room=await request(`/api/rooms/${room.id}/rematch`,'POST');showRoom();status('Đã về phòng. Bấm Bắt đầu để thử lại.');});
action('leave',async()=>{if(room)await request(`/api/rooms/${room.id}/leave`,'POST');disconnect();room=null;showRoom();$('battlePanel').hidden=true;});
function disconnect(){socket?.close();socket=null;keys.clear();fire=false;}
function connect(){
 if(socket?.readyState===WebSocket.OPEN)return;disconnect();state=null;
 const url=new URL(`/ws/rooms/${room.id}`,location.href);url.protocol=location.protocol==='https:'?'wss:':'ws:';socket=new WebSocket(url);
 $('battlePanel').hidden=false;
 socket.onmessage=e=>{state=JSON.parse(e.data);$('tick').textContent=`Tick ${state.tick} · ${state.phase}`;$('battleInfo').textContent=state.actors.map(a=>`${a.name}: ${Math.ceil(a.hp)}/${a.maxHp} HP · ${a.attack} ATK`).join(' | ');if(state.phase==='finished')status('Đã hạ bia tập. Chủ phòng có thể bấm Đấu lại.');};
 socket.onerror=()=>status('Không mở được kết nối trận. Thử Xem phòng.');
 socket.onclose=()=>{keys.clear();fire=false;};
 $('arena').focus();
}
const canvas=$('arena'),ctx=canvas.getContext('2d');
canvas.addEventListener('keydown',e=>{if('wasd'.includes(e.key.toLowerCase())){e.preventDefault();keys.add(e.key.toLowerCase());}});
canvas.addEventListener('keyup',e=>keys.delete(e.key.toLowerCase()));
canvas.addEventListener('blur',()=>{keys.clear();fire=false;});window.addEventListener('blur',()=>{keys.clear();fire=false;});
canvas.addEventListener('pointermove',e=>{const b=canvas.getBoundingClientRect();aim={x:(e.clientX-b.left)*1280/b.width,y:(e.clientY-b.top)*720/b.height};});
canvas.addEventListener('pointerdown',e=>{if(e.button===0){canvas.focus();fire=true;canvas.setPointerCapture(e.pointerId);}});
canvas.addEventListener('pointerup',()=>fire=false);canvas.addEventListener('pointercancel',()=>fire=false);
setInterval(()=>{if(socket?.readyState!==WebSocket.OPEN||state?.phase==='finished')return;socket.send(JSON.stringify({sequence:++sequence,moveX:Number(keys.has('d'))-Number(keys.has('a')),moveY:Number(keys.has('s'))-Number(keys.has('w')),fire,aimX:aim.x,aimY:aim.y}));},40);
function draw(){
 ctx.clearRect(0,0,1280,720);ctx.strokeStyle='#25404d';ctx.lineWidth=1;for(let x=0;x<1280;x+=40){ctx.beginPath();ctx.moveTo(x,0);ctx.lineTo(x,720);ctx.stroke();}for(let y=0;y<720;y+=40){ctx.beginPath();ctx.moveTo(0,y);ctx.lineTo(1280,y);ctx.stroke();}
 ctx.fillStyle='#94aebb';ctx.font='18px system-ui';ctx.fillText('SÂN KIỂM TRA · CHƯA ÁP DỤNG MAP / SKILL NGUYÊN TÁC',25,35);
 if(state){for(const shot of state.shots){ctx.strokeStyle=shot.damage>0?'#f5d983':'#78949e';ctx.lineWidth=3;ctx.beginPath();ctx.moveTo(shot.x,shot.y);ctx.lineTo(shot.targetX,shot.targetY);ctx.stroke();}for(const actor of state.actors){
  ctx.globalAlpha=actor.hp>0?1:.3;ctx.fillStyle=actor.bot?'#a05557':'#308d9d';ctx.beginPath();ctx.arc(actor.x,actor.y,24,0,Math.PI*2);ctx.fill();const img=images.get(actor.tankId);if(img?.complete&&img.naturalWidth)ctx.drawImage(img,actor.x-22,actor.y-22,44,44);
  ctx.fillStyle='#17232a';ctx.fillRect(actor.x-38,actor.y-50,76,7);ctx.fillStyle='#a0d393';ctx.fillRect(actor.x-38,actor.y-50,76*Math.max(0,actor.hp/actor.maxHp),7);ctx.fillStyle='#f0f4f5';ctx.font='14px system-ui';ctx.textAlign='center';ctx.fillText(actor.name,actor.x,actor.y-59);ctx.textAlign='left';ctx.globalAlpha=1;
 }}requestAnimationFrame(draw);
}draw();
try{[catalog]=await Promise.all([request('/api/catalog')]);const migration=await request('/api/migration');$('migration').textContent=`${migration.catalogTanks} tank có dữ liệu · ${migration.activeSkillsPorted} skill đã chuyển logic.`;for(const name of migration.pending){const li=document.createElement('li');li.textContent=name;$('pending').append(li);}renderTanks();try{await profile();}catch{/* Anonymous first visit. */}status('Danh mục đã tải. Tạo tài khoản riêng để thử backend C#.');}catch(e){status(e.message);}
