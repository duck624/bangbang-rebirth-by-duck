import {installSourcePortraitLoader} from './csharp_portraits.js';
import {M8UIAssets} from './m8_assets.js';
installSourcePortraitLoader(M8UIAssets);
import {M8UI as OriginalUI} from './m8_ui.js';
import {element,actionButton} from './m8_ui_helpers.js';
import {installPreMatchStyles,CreateRoomView,TankSelectionView,MatchLoadingView} from './csharp_pre_match.js';

/** Keep original artwork/layout; expose only acknowledged C# capabilities. */
export class M8UI extends OriginalUI {
  constructor(options) {
    super(options);
    installPreMatchStyles();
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
    if(this.screen!==screen)this.createRoomView?.dispose();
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
    this.createRoomView?.update(state);
    const customFlow=['selecting','loading'].includes(this.screen)||!!this.createRoomView;
    if(customFlow){this.status.hidden=true;this.error.hidden=true;}
    if (this.status && state?.phase === 'ready'&&!customFlow) {
      this.status.textContent = state.play.error||state.play.render?.phase==='error'&&state.play.render.message
        ||(state.play.busy ? 'Đang chờ server C#…' : '22 bản đồ PvP · Chơi cùng bạn bè');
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
    if(this.createShade||this.state?.play.busy||this.state?.phase!=='ready'||this.state?.play.phase!=='lobby'||this.state?.multiplayer?.queue.active)return;
    this.createRoomView=new CreateRoomView(this);
  }
  buildSelection(){this.controller=new TankSelectionView(this);}
  // Original renderCurrent updates the active controller once per acknowledged state.
  updateSelection(){}
  updateCountdown(){super.updateCountdown();if(this.screen==='selecting')this.controller?.tick?.();}
  buildLoading(){this.loadingView=new MatchLoadingView(this);}
  dispose(){this.createRoomView?.dispose();super.dispose();}
}
