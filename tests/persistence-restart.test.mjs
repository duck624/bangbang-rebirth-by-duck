// Uses only a runner-provisioned bb_test_ DB and synthetic account. The runner restarts the actual server between write/read.
import fs from 'node:fs/promises';
import path from 'node:path';
import assert from 'node:assert/strict';
import {makeNativeClient} from './native-test-client.mjs';
const [root,base,phase,file]=process.argv.slice(2);
if(!['prepare','write','read'].includes(phase)||!path.resolve(file).startsWith(path.resolve(root,'.run')+path.sep))throw new Error('Use an isolated .run fixture.');
let c;
try{
 if(phase==='prepare'){
  c=await makeNativeClient(root,base);
  await fs.writeFile(file,JSON.stringify({username:c.state.username,session:c.testSnapshot()}));
  console.log('PASS prepared synthetic persistence account');
 }else{
  const saved=JSON.parse(await fs.readFile(file,'utf8'));c=await makeNativeClient(root,base,saved.session);
  if(phase==='write'){
   const ichigo=c.state.meta.tanks.find(t=>t.tankId===10000064);
   await c.setPrimaryTank(ichigo.uuid);await c.saveSettingFlags(777);
   const helper=c.state.meta.containers[5].items.find(i=>i.templateId===4440004);
   const chip=c.state.meta.containers[3].items.find(i=>i.templateId===3700002);
   await c.equipCompanion(helper.uuid);await c.feedCompanion(helper.uuid,chip.uuid);
   const quote=await c.prepareShop({kind:'buy',goods_id:998005119,payment:'primary',quantity:2});
   const api=c.api.bind(c);let applyRequest;
   c.api=async(...args)=>{const result=await api(...args);if(args[0]==='/api/game/commands'&&args[2]?.messageId===60008){applyRequest=args[2];c.api=api;throw new TypeError('test: response lost after server commit');}return result;};
   await assert.rejects(c.applyShop(quote),/Chưa rõ kết quả/);
   assert.ok(applyRequest);const profile=await c.api('/api/game/profile');
   assert.equal(profile.state.currency[2],9800);
   assert.equal(profile.state.bags['3'].find(i=>i.templateId===3000148).count,2);
   Object.assign(saved,{session:c.testSnapshot(),profile,applyRequest,helper:helper.uuid});
   await fs.writeFile(file,JSON.stringify(saved));
   console.log('PASS saved selection/settings/helper/inventory and purchase with deliberately lost acknowledgement');
  }else{
   const current=await c.api('/api/game/profile');assert.deepEqual(current,saved.profile,'restart preserves exact account profile and revision');
   assert.equal(c.state.meta.settings.settingFlag,777);
   assert.equal(c.state.meta.tanks.find(t=>t.extFlag===2).tankId,10000064);
   assert.equal(c.state.companions.activeUuid,saved.helper);
   const result=await c.reconcileShop();assert.equal(result.status,'committed');
   assert.equal(c.state.normalShop.pending,null);
   const duplicate=await c.api('/api/game/commands','POST',saved.applyRequest);
   assert.deepEqual(duplicate.profile,saved.profile,'old apply after restart cannot debit or award a second time');
   const again=await c.api('/api/game/profile');assert.deepEqual(again,saved.profile);
   console.log('PASS actual server restart keeps cookie/account/profile; lost shop response reconciles; duplicate old apply never double-charges');
  }
 }
}finally{if(c){c.disconnect();if(c.closingGame)await c.closingGame;}}
