import {M81337Connection as M81337ConnectionBase} from './m81337_connection.js';
import {NativeChannel} from './net.js';
import {createFlowPresentation} from './m8_flow_state.js';
import {encodeTick} from './protocol.js';

import {decodePvePacket} from './m81314_protocol.js';
import {applyCompanionPacket} from './m81314_state.js';
import {decodeShopPacket} from './m81345_shop_protocol.js';
import {decodePacket} from './protocol.js';
import {decodeMetaPacket,encodeRenameCharacter} from './m8_meta_protocol.js';
import {decodeCrystalPacket} from './m8_crystal_protocol.js';
import {applyMetaPacket} from './m8_meta_state.js';
import {applyCrystalPacket} from './m8_crystal_state.js';

const pending = 'Chức năng này chưa chuyển sang backend C#. Không có giao dịch hoặc trận đấu nào được thực hiện.';

/** Adapts typed C# account state to the original presentation model.
 * Preview records are catalog entries, NOT imported ownership or native packets.
 * No Python bridge, packet replay, synthetic acknowledgements or local combat.
 */
export class M81337Connection extends M81337ConnectionBase {
  constructor(onChange=()=>{},prepareScene=async()=>({supported:false})){
    super(onChange,async(...args)=>{
      const prepared=await prepareScene(...args);
      if(!prepared?.supported)throw new Error(prepared?.message||'Bản đồ chưa có đủ tài nguyên hiển thị. Chưa thể vào trận; hãy rời phòng về sảnh.');
      return prepared;
    });
  }
  async api(path, method = 'GET', body, signal) {
    const response = await fetch(path, {method, credentials:'same-origin', cache:'no-store', signal,
      headers:body === undefined ? {} : {'Content-Type':'application/json'},
      body:body === undefined ? undefined : JSON.stringify(body)});
    if (!response.ok) {
      let detail; try { detail = await response.json(); } catch {}
      if (response.status === 401 && this.state?.phase === 'ready' && !path.startsWith('/api/auth/')) {
        this.revokeLocalSession('Phiên đăng nhập đã hết hiệu lực. Nếu bạn vừa đổi mật khẩu trên thiết bị khác, vui lòng đăng nhập lại bằng mật khẩu mới.');
      }
      const message = detail?.error || (response.status === 401 ? 'Sai tài khoản, mật khẩu hoặc phiên đã hết hạn.' : `Không thực hiện được yêu cầu (${response.status}).`);
      const error = new Error(message); error.status = response.status; error.code = detail?.code || ''; throw error;
    }
    return response.status === 204 ? null : response.json();
  }
  revokeLocalSession(message) {
    this.generation++;
    clearInterval(this.heartbeat); this.heartbeat = null;
    const gate = this.gate; this.gate = null;
    if (gate) { try { gate.close(); } catch {} }
    this.state = this.emptyState();
    this.safeViews.clear();
    this.combat = null; this.sceneAssets = null; this.preparation = null; this.loadingScene = null;
    this.lastClock = null; this.hallAfter = null; this.roomRequests?.clear();
    this.update({ phase: 'idle', message: message || 'Phiên đăng nhập đã hết hiệu lực. Vui lòng đăng nhập lại.' });
  }
  async changePassword(currentPassword, newPassword, confirmPassword) {
    let response;
    try {
      response = await fetch('/api/auth/change-password', {
        method: 'POST',
        credentials: 'same-origin',
        cache: 'no-store',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ currentPassword, newPassword, confirmPassword })
      });
    } catch {
      return { ok: false, networkError: true, status: 0 };
    }
    let detail = null;
    try { detail = await response.json(); } catch {}
    if (response.ok) {
      const msg = detail?.message || 'Đổi mật khẩu thành công. Vui lòng đăng nhập lại bằng mật khẩu mới.';
      this.revokeLocalSession(msg);
      return { ok: true, status: response.status, message: msg };
    }
    const retryAfter = response.headers?.get?.('Retry-After') || '';
    return {
      ok: false,
      status: response.status,
      code: detail?.code || '',
      error: detail?.error || '',
      retryAfter
    };
  }
  async withSession(operation) {
    if (this.sessionBusy) throw new Error('Đang xử lý tài khoản, vui lòng chờ.');
    this.sessionBusy = true;
    const generation = ++this.generation;
    // A new session must not inherit busy/room/loader state from a superseded action.
    // Old callbacks are generation-guarded; durable pending operations stay in localStorage.
    this.state = this.emptyState(); this.safeViews.clear();
    this.combat = null; this.sceneAssets = null; this.preparation = null; this.loadingScene = null;
    this.lastClock = null; this.hallAfter = null; this.roomRequests?.clear();
    this.inputStats = {sentMove:0,sentSkill:0,sentAutoBullet:0,sentChannelAim:0};
    // Native reducers reject packets from a different connection generation.
    this.state.flow = createFlowPresentation(generation);
    const controller = new AbortController(); this.sessionController = controller;
    this.state.play.error = ''; this.update({phase:'web',message:'Đang kết nối backend C#…'});
    try {
      clearInterval(this.heartbeat);this.heartbeat=null;
      const old=this.gate;this.gate=null;if(old)await old.close();
      if(this.closingGame)await this.closingGame;
      await operation(controller.signal);
      const [profile, catalog, garage, capabilities] = await Promise.all([
        this.api('/api/game/profile','GET',undefined,controller.signal),
        this.api('/api/catalog','GET',undefined,controller.signal),
        this.api('./m8_garage_catalog.json','GET',undefined,controller.signal),
        this.api('/api/migration','GET',undefined,controller.signal)]);
      if (generation !== this.generation) return false;
      this.catalog = catalog; this.garage = garage;
      this.nativeBattleMapIds=Object.freeze((capabilities.battleScope?.mapIds||[]).filter(Number.isSafeInteger));
      this.nativeBattleTankIds=Object.freeze((capabilities.battleScope?.tankIds||[]).filter(Number.isSafeInteger));
      this.acceptProfile(profile); await this.recoverPendingCommand(); this.normalShopTransactions.restore();
      this.state.play.setup=profile.state.botSetup;
      if(typeof WebSocket!=='undefined'){
        await this.openGameChannel(generation);
        await this.roomCommand('status');
        if(this.state.play.phase==='lobby')await this.refreshHall();
      }
      this.listMailbox(0, 5, 'all').catch(() => {});
      return true;
    } catch (error) {
      if (generation !== this.generation) return false;
      clearInterval(this.heartbeat);this.heartbeat=null;
      const gate=this.gate;this.gate=null;if(gate)await gate.close();
      this.state = this.emptyState(); this.safeViews.clear();
      this.state.play.error = error.message;
      this.update({phase:'idle',message:error.status === 401 ? 'Vui lòng đăng nhập để vào game.' : error.message});
      if (error.status !== 401) throw error;
      return false;
    } finally {
      if (this.sessionController === controller) { this.sessionBusy = false; this.sessionController = null; }
    }
  }
  acceptProfile(profile) {
    const saved = profile.state; this.profileRevision = saved.revision;
    const currency = Object.fromEntries(['cash','golden','silver','honor','crystal','presentPoint'].map((k,i)=>[k,saved.currency[i]]));
    const character = {accountId:profile.accountId,charUuid:`csharp:${profile.accountId}`,name:saved.name,level:1,
      avatarId:saved.avatarId,decorateId:saved.decorateId,militaryStar:saved.tanks.reduce((sum,t)=>sum+(t.containerType===0?t.level-1:0),0),
      settingFlag:saved.settingFlag,currency};
    const tanks = saved.tanks.map(t => ({...t,extFlag:t.tankId === saved.selectedTankId ? 2 : 0,skinFrameType:0}));
    const containers = {}, itemInstances = {};
    for (const [key,items] of Object.entries(saved.bags)) {
      const rows=items.map(item=>({...item}));
      containers[key]={containerType:Number(key),notifyType:3,count:rows.length,
        items:rows,slots:Object.fromEntries(rows.map(item=>[item.slotNo,item.uuid]))};
      for(const item of rows)itemInstances[item.uuid]=item;
    }
    this.state.meta = {...this.state.meta,revision:this.state.meta.revision+1,character,tanks,containers,itemInstances,
      settings:{settingFlag:saved.settingFlag,options:structuredClone(saved.options)}};
    this.state.companions = {...this.state.companions,revision:this.state.companions.revision+1,activeUuid:saved.activeCompanionUuid};
    this.state.crystals = {...this.state.crystals,revision:this.state.crystals.revision+1,
      boards:Object.fromEntries(Object.entries(saved.boards).map(([id,board])=>[id,{boardId:Number(id),...structuredClone(board)}])),
      namesReady:true,detailsReady:true,limits:{284:saved.crystalRolls[0]%5,285:saved.crystalRolls[1]%5}};
    Object.assign(this.state,{username:profile.username,accountId:profile.accountId,charUuid:character.charUuid,
      character,tanks,containers,stages:{web:true,auth:true,gate:!!this.gate,lobby:true,chat:false}});
    if(!this.gate)this.state.play.phase = 'lobby'; this.state.play.error = '';
    this.update({phase:'ready',message:'Backend C# · Ví, kho, garage, tinh thể và thiết lập lưu trên server. Trận gốc đang chuyển tiếp.'});
  }
  async refreshProfile() { this.acceptProfile(await this.api('/api/game/profile')); }
  async openGameChannel(generation){
    const channel=new NativeChannel('GATE',(packet,role)=>{
      if(packet?.id===60009 && packet.payload && packet.payload.length>=2){
        try{
          const view=new DataView(packet.payload.buffer,packet.payload.byteOffset,packet.payload.byteLength);
          const len=view.getUint16(0,true);
          const text=new TextDecoder().decode(packet.payload.subarray(2,2+len));
          const signal=JSON.parse(text);
          if(generation===this.generation)this.onBattleSignal?.(signal);
        }catch{}
        return;
      }
      this.receive(packet,role,generation);
    },(error,intentional)=>{
      if(generation!==this.generation||intentional||this.gate!==channel)return;
      clearInterval(this.heartbeat);this.heartbeat=null;
      this.gate=null;this.state.stages.gate=false;this.state.play.error=error.message;
      this.update({phase:'disconnected',message:'Kết nối phòng đã đóng. Đăng nhập lại để đồng bộ.'});
    });
    this.gate=channel;
    try{await channel.open();if(generation!==this.generation){await channel.close();return;}this.state.stages.gate=true;
      this.heartbeat=setInterval(()=>{if(generation===this.generation&&this.gate===channel)try{channel.send(encodeTick());}catch{}},5000);
    }
    catch(error){if(this.gate===channel)this.gate=null;await channel.close();throw error;}
  }
  pendingKey() {return `bangbang.csharp.pending.v1.${this.state.accountId}`;}
  async recoverPendingCommand() {
    let pending;
    try {pending=JSON.parse(localStorage.getItem(this.pendingKey())||'null');}
    catch{throw new Error('Không đọc được thao tác đang chờ. Giữ nguyên dữ liệu trình duyệt để kiểm tra.');}
    if(!pending)return;
    if(pending.accountId!==this.state.accountId||typeof pending.operationId!=='string'||!/^[A-Za-z0-9_-]{1,64}$/.test(pending.operationId))throw new Error('Mã thao tác đang chờ không hợp lệ.');
    const generation=this.generation,accountId=this.state.accountId;
    const result=await this.api('/api/game/operations/'+encodeURIComponent(pending.operationId));
    if(generation!==this.generation||accountId!==this.state.accountId)throw new Error('Phiên tài khoản đã thay đổi.');
    this.acceptProfile(result.profile);
    const stored=JSON.parse(localStorage.getItem(this.pendingKey())||'null');
    if(stored?.operationId===pending.operationId)localStorage.removeItem(this.pendingKey());
    this.state.play.message=result.committed?'Đã khôi phục kết quả thao tác từ server.':'Thao tác trước chưa được ghi; dữ liệu đã đồng bộ.';
  }
  async submitFrame(frame,operationId=crypto.randomUUID()) {
    const bytes = frame instanceof Uint8Array ? frame : new Uint8Array(frame);
    const view = new DataView(bytes.buffer,bytes.byteOffset,bytes.byteLength);
    if(bytes.length<8||view.getUint16(0,true)!==bytes.length||view.getUint32(4,true)!==0)throw new Error('Gói yêu cầu không hợp lệ.');
    const mid=view.getUint16(2,true),payload=btoa(String.fromCharCode(...bytes.subarray(8)));
    const generation=this.generation,accountId=this.state.accountId;
    const track=mid!==60008;
    if(track){
      if(localStorage.getItem(this.pendingKey())){await this.recoverPendingCommand();throw new Error('Đã đồng bộ thao tác trước. Hãy kiểm tra dữ liệu rồi thực hiện thao tác mới.');}
      const marker=JSON.stringify({accountId,operationId});
      try{localStorage.setItem(this.pendingKey(),marker);if(localStorage.getItem(this.pendingKey())!==marker)throw new Error();}
      catch{throw new Error('Không lưu được mã đối soát; chưa gửi thao tác.');}
    }
    let reply;
    try {reply=await this.api('/api/game/commands','POST',{expectedRevision:this.profileRevision,operationId,messageId:mid,payload});}
    catch(error) {
      if(generation===this.generation){
        if(track&&[400,403,404,409,413,429].includes(error.status))localStorage.removeItem(this.pendingKey());
        if(error.status===409)await this.refreshProfile();
        else if(track&&!error.status)error.message='Chưa rõ kết quả thao tác. Tải lại trang để đối soát; không bấm lại ngay. '+error.message;
      }
      throw error;
    }
    if(generation!==this.generation)throw new Error('Phiên tài khoản đã thay đổi.');
    if(track){
      const stored=JSON.parse(localStorage.getItem(this.pendingKey())||'null');
      if(stored?.operationId===operationId)localStorage.removeItem(this.pendingKey());
    }
    this.acceptProfile(reply.profile);
    const packets=(reply.notifications||[]).map(row=>{
      const input={msgId:row.messageId,payload:Uint8Array.from(atob(row.payload),c=>c.charCodeAt(0))};
      return decodeMetaPacket(input)||decodeCrystalPacket(input)||decodeShopPacket(input)||decodePvePacket(input)||decodePacket(input);
    });
    // These bytes originate from an acknowledged C# transaction, never fake local native replies.
    for(const packet of packets){this.state.meta=applyMetaPacket(this.state.meta,packet);this.state.crystals=applyCrystalPacket(this.state.crystals,packet);this.state.companions=applyCompanionPacket(this.state.companions,packet);}
    this.update();return {reply,packets};
  }
  async metaAction(label,frame,accept) {
    if(this.state.phase!=='ready'||this.state.play.busy)throw new Error('Vui lòng chờ thao tác trước.');
    const generation=this.generation;this.state.play.busy=label;this.state.play.error='';this.update();
    try {
      const {reply,packets}=await this.submitFrame(frame);
      if(reply.replayed) return null; // Current snapshot is authoritative; no duplicate award animation.
      const packet=packets.find(accept);
      if(!packet)throw new Error('Phản hồi server chưa khớp thao tác. Hãy tải lại để kiểm tra trước khi thử tiếp.');
      return packet;
    } finally {if(generation===this.generation){this.state.play.busy='';this.update();}}
  }
  async renameCharacter(name) {
    const generation=this.generation;
    if(this.state.play.busy)throw new Error('Vui lòng chờ thao tác trước.');
    this.state.play.busy='rename';this.update();
    try {await this.submitFrame(encodeRenameCharacter(name));}
    finally {if(generation===this.generation){this.state.play.busy='';this.update();}}
  }
  login(username,password) { return this.withSession(signal => this.api('/api/auth/login','POST',{username,password},signal)); }
  register(username,password) { return this.withSession(async signal => {
    await this.api('/api/auth/register','POST',{username,password},signal);
    await this.api('/api/auth/login','POST',{username,password},signal);
  }); }
  restore() { return this.withSession(async () => {}); }
  connect() { return this.restore(); }
  async logout() {
    if (this.sessionBusy) throw new Error('Đang xử lý tài khoản, vui lòng chờ.');
    await this.api('/api/auth/logout','POST'); this.disconnect();
  }
  disconnect() {
    ++this.generation; this.sessionController?.abort(); this.sessionController = null; this.sessionBusy = false;
    clearInterval(this.heartbeat);this.heartbeat=null;
    const gate=this.gate;this.gate=null;this.closingGame=gate?.close();
    this.state = this.emptyState(); this.safeViews.clear(); this.combat = null;
    this.update({phase:'idle',message:'Đã ngắt phiên giao diện.'});
  }
  async action(label,phases,callback) {
    const shop=['shopPreview','shopApply','shopStatus'].includes(label);
    if(!shop&&!this.gate)throw new Error('Kết nối phòng C# chưa sẵn sàng. Hãy đăng nhập lại.');
    if(this.state.phase!=='ready'||this.state.play.busy||!phases.includes(this.state.play.phase))throw new Error('Vui lòng chờ thao tác trước.');
    const generation=this.generation;this.state.play.busy=label;this.state.play.error='';this.update();
    const gate=this.gate;
    try{const result=await callback(gate,generation);return generation===this.generation?result:null;}
    finally{if(generation===this.generation){this.state.play.busy='';this.update();}}
  }
  async request(gate,frame,accept,description='phản hồi máy chủ',timeout=15000) {
    const bytes=frame instanceof Uint8Array?frame:new Uint8Array(frame),mid=new DataView(bytes.buffer,bytes.byteOffset,bytes.byteLength).getUint16(2,true);
    if(mid!==60008&&[600,601,602,605,607,610,611,613,614,215,509,552,60006].includes(mid)){
      if(!gate)throw new Error('Kết nối phòng chưa sẵn sàng.');
      const after=gate.sequence;gate.send(frame);
      const packet=await gate.until(history=>history.find(p=>p.sequence>after&&(accept(p)||p.type==='systemError'&&p.requestId===mid)),description,timeout);
      if(packet.type==='systemError')throw new Error(packet.params?.join('\n')||'Máy chủ từ chối thao tác.');
      return packet;
    }
    try{
      const {packets}=await this.submitFrame(frame);
      const packet=packets.find(accept);
      if(!packet)throw new Error('Chưa có phản hồi giao dịch khớp yêu cầu.');return packet;
    }catch(error){
      if([400,403,404,409].includes(error.status)){error.serverRejected=true;error.notCommitted=true;}
      throw error;
    }
  }
  roomCommand(action,values={}) {return super.roomCommand(action,values);}
  async ensureRoomSupport(){
    const generation=this.generation;
    await super.ensureRoomSupport();
    if(generation!==this.generation)throw new Error('Phiên phòng đã thay đổi; thao tác cũ đã hủy.');
  }
  async createRoom(){
    const generation=this.generation;
    const packet=await super.createRoom();
    if(generation!==this.generation)return null;
    await this.roomCommand('status'); // Await metadata as well as native room transition.
    return packet;
  }
  async saveBotSetup(setup){
    return this.action('settings',['lobby'],async(_gate,generation)=>{
      const result=await this.api('/api/bots/save','POST',setup);
      if(generation!==this.generation)return null;
      this.state.play.setup=result.setup;this.state.play.hallReceived=false;this.state.play.rooms=[];this.update();
    });
  }
  async sendBattleSignal(kind){
    if(this.state.phase!=='ready'||this.state.play.phase!=='scene'||!this.gate)return null;
    return this.roomCommand('signal',{kind});
  }
  ensureMailboxState(){
    if(!this.state.mailbox){
      this.state.mailbox={rows:[],details:{},offset:0,limit:5,total:0,total_inbox:0,unread:0,pending:0,clockOffset:0,revision:0};
    }
    return this.state.mailbox;
  }
  async listMailbox(offset=0,limit=5,filter='all'){
    const generation=this.generation;
    const data=await this.api(`/api/mail?offset=${encodeURIComponent(offset)}&limit=${encodeURIComponent(limit)}&filter=${encodeURIComponent(filter)}`);
    if(generation!==this.generation||!data)return null;
    const mb=this.ensureMailboxState();
    mb.rows=data.rows||[];
    mb.offset=data.offset??offset;
    mb.limit=data.limit??limit;
    mb.total=data.total??mb.rows.length;
    mb.total_inbox=data.total_inbox??mb.total;
    mb.unread=data.unread??0;
    mb.pending=data.pending??0;
    mb.clockOffset=data.server_time?data.server_time*1000-Date.now():0;
    mb.revision=(mb.revision||0)+1;
    this.update();
    return data;
  }
  async readMailbox(mailId){
    const generation=this.generation;
    const data=await this.api(`/api/mail/${encodeURIComponent(mailId)}`);
    if(generation!==this.generation||!data?.mail)return null;
    const mb=this.ensureMailboxState();
    mb.details[mailId]=data.mail;
    mb.unread=data.unread??mb.unread;
    mb.rows=mb.rows.map(r=>r.id===mailId?{...r,read:true}:r);
    mb.revision=(mb.revision||0)+1;
    this.update();
    return data.mail;
  }
  async claimMailbox(mailId){
    const generation=this.generation;
    let data;
    try{ data=await this.api(`/api/mail/${encodeURIComponent(mailId)}/claim`,'POST'); }
    catch(error){
      if([400,403,404,409].includes(error.status))error.serverRejected=true;
      throw error;
    }
    if(generation!==this.generation||!data)return null;
    if(data.profile)this.acceptProfile(data.profile);
    const mb=this.ensureMailboxState();
    if(data.mail){
      mb.details[mailId]=data.mail;
      mb.rows=mb.rows.map(r=>r.id===mailId?{...r,read:true,claimed:data.mail.claimed,claimed_at:data.mail.claimed_at,expires_at:data.mail.expires_at}:r);
    }
    mb.revision=(mb.revision||0)+1;
    this.update();
    return data;
  }
  async deleteMailbox(mailId){
    const generation=this.generation;
    const data=await this.api(`/api/mail/${encodeURIComponent(mailId)}`,'DELETE');
    if(generation!==this.generation)return null;
    const mb=this.ensureMailboxState();
    delete mb.details[mailId];
    mb.rows=mb.rows.filter(r=>r.id!==mailId);
    mb.revision=(mb.revision||0)+1;
    this.update();
    return data;
  }
  async deleteReadMailbox(){
    const generation=this.generation;
    const data=await this.api('/api/mail/delete-read','POST');
    if(generation!==this.generation||!data)return null;
    const mb=this.ensureMailboxState();
    for(const id of data.deleted||[])delete mb.details[id];
    mb.revision=(mb.revision||0)+1;
    this.update();
    return data;
  }
  async publicQuery(route,params={}) {
    if(route==='capi/normalshopquery.php')return this.api('/api/game/shop/catalog');
    if(route==='observechar.php'){
      const c=this.state.meta.character,helper=this.state.meta.containers[5]?.items.find(i=>i.uuid===this.state.companions.activeUuid);
      if(params.charoid!=null&&![String(c.accountId),c.charUuid].includes(String(params.charoid)))throw new Error('Xem hồ sơ người khác chưa chuyển xong.');
      return {char_oid:c.accountId,account_oid:c.accountId,char_uuid:c.charUuid,char_name:c.name,char_level:c.level,
        char_avatar:c.avatarId,char_decorate:c.decorateId,guild_id:0,guild_name:'',team_id:0,team_name:'',state:1,
        booster:helper?{booster_tid:helper.templateId,booster_r:helper.rank,booster_rcost:helper.rankCost,booster_l:helper.level,booster_ul:helper.upgradeLevel,booster_ulcost:helper.upgradeCost}:null,
        military_star:c.militaryStar,char_tank:this.state.meta.tanks.slice().sort((a,b)=>Number(b.selected)-Number(a.selected)).map(t=>({tank_tplt_id:t.tankId,level:t.level,
          external_id:t.externalId,halo_id:t.haloId,skin_frame_type:t.skinFrameType,proficiency_val:0,winmatchs:0,totalkill:0,totalassist:0,fightScore:0})),
        char_tech:Object.fromEntries(['total','pvp','league','ladderpvp'].map(k=>[k,{totalmatchs:0,winmatchs:0,winpercent:0,escapeprecent:0,killerkingmatchs:0,assistkingmatchs:0,kda_count:0,destroyer_count:0}]))};
    }
    throw new Error(pending);
  }
  prepareShop(value) {return this.normalShopTransactions.prepare(value);}
  applyShop(value) {return this.normalShopTransactions.apply(value);}
  reconcileShop() {return this.normalShopTransactions.reconcile();}
}
