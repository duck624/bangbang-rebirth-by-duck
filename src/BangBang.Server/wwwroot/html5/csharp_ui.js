import {installSourcePortraitLoader} from './csharp_portraits.js';
import {M8UIAssets} from './m8_assets.js';
installSourcePortraitLoader(M8UIAssets);
import {M8UI as OriginalUI} from './m8_ui.js';
import {element,actionButton} from './m8_ui_helpers.js';

/** Keep original artwork/layout; expose only acknowledged C# capabilities. */
export class M8UI extends OriginalUI {
  constructor(options) {
    super(options);
    const title=this.content.querySelector('.m8-boot-title');
    if(title)title.textContent='BANG BANG REBIRTH';
  }
  async navigate(screen) {
    if (!['login','lobby','hall','room','selecting','loading','garage','crystals','inventory','shop','military','profile','companions','boot'].includes(screen)) {
      if (this.state) {
        this.state.play.error = 'Mục này chưa chuyển sang C#. Trận gốc, PvE và Guild đang được chuyển tiếp.';
        this.renderCurrent();
        // Use the existing status surface, not an overlapping dialog or fake success.
        this.client.state.play.error = this.state.play.error; this.client.update();
      }
      return;
    }
    await super.navigate(screen);
  }
  update(state) {
    super.update(state);
    // Never hide the outside/error surface when the renderer rejected the scene.
    // Native scene acknowledgement alone does not establish drawable assets.
    if(state?.play.phase==='scene'&&!state.play.render?.supported){
      this.host.hidden=false;
      if(this.loaded&&this.screen!=='loading')this.navigate('loading');
    }
    if (this.status && state?.phase === 'ready') {
      this.status.textContent = state.play.error||state.play.render?.phase==='error'&&state.play.render.message
        ||(state.play.busy ? 'Đang chờ server C#…' : 'BẢN C# · Đang kiểm map 4, 7, 34 cho người với người. AI, các map và chế độ còn lại đang chuyển tiếp.');
      this.status.hidden = false;
    }
  }

  buildLogin() {
    super.buildLogin();
    this.loginUser.closest('form').querySelector('h1').textContent='BANG BANG REBIRTH';
    const form = this.loginUser.closest('form');
    const button = actionButton('Tạo tài khoản C#', () => {
      const username = this.loginUser.value.trim(), password = this.loginPassword.value;
      this.loginPassword.value = ''; this.run(() => this.client.register(username,password));
    },{testId:'csharp-register'});
    form.append(button,element('p','Tài khoản riêng cho bản C# · mật khẩu từ 8 ký tự.','m8-subtitle'));
  }
  showCreateRoom(){
    super.showCreateRoom();
    if(this.pkMapSelect&&!this.pkMapSelect.querySelector('option[value="test"]')){
      const option=document.createElement('option');option.value='test';option.textContent='Kiểm tra kết nối C# · Map101 · Chưa có hình trận';this.pkMapSelect.append(option);
      this.pkMapSelect.addEventListener('change',()=>{
        const test=this.pkMapSelect.value==='test';if(test){this.allies.value='0';this.enemies.value='0';}
        if(test||this.pkMapSelect.value!=='test_desert')for(const select of [this.allies,this.enemies])select.disabled=test;
      });
    }
    if(this.pkMapSelect&&this.state?.play.setup?.mode==='test'){
      this.pkMapSelect.value='test';this.allies.value='0';this.enemies.value='0';
      this.allies.disabled=true;this.enemies.disabled=true;
    }
  }
  renderSelectionTiles(){
    if((this.client.nativeBattleMapIds||[]).includes(this.state?.play.selection?.mapId)&&this.selectionItems){
      this.selectionItems=this.selectionItems.filter(t=>(this.client.nativeBattleTankIds||[]).includes(t.tankId));
      this.selectionWindow.style.height=`${Math.ceil(this.selectionItems.length/5)*102}px`;
    }
    return super.renderSelectionTiles();
  }
}
