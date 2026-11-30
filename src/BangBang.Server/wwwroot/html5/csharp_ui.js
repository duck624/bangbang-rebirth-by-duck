import { installSourcePortraitLoader } from './csharp_portraits.js';
import { M8UIAssets } from './m8_assets.js';
installSourcePortraitLoader(M8UIAssets);
import { M8UI as OriginalUI } from './m8_ui.js';
import { element, actionButton } from './m8_ui_helpers.js';
import { installPreMatchStyles, CreateRoomView } from './csharp_pre_match.js';
import { matchTanks, readyCount } from './csharp_pre_match_model.js';
import { NativeMatchLoadingView, releaseMatchArt } from './csharp_native_match.js';
import { ChangePasswordModal, passwordChangeBlockReason } from './csharp_change_password.js';
import { SUPPORTED_SETTINGS_ACTIONS } from './csharp_battle_controls.js';

/** Keep original artwork/layout; expose only acknowledged C# capabilities. */
export class M8UI extends OriginalUI {
  constructor(options) {
    super(options);
    installPreMatchStyles();
    const title = this.content.querySelector('.m8-boot-title');
    if (title) title.textContent = 'BANG BANG REBIRTH';
  }
  async navigate(screen) {
    if (!['login', 'lobby', 'hall', 'room', 'selecting', 'loading', 'garage', 'crystals', 'inventory', 'shop', 'military', 'profile', 'companions', 'mailbox', 'boot'].includes(screen)) {
      if (this.state) {
        this.state.play.error = 'Mục này chưa chuyển sang C#. Trận gốc, PvE và Guild đang được chuyển tiếp.';
        this.renderCurrent();
        // Use the existing status surface, not an overlapping dialog or fake success.
        this.client.state.play.error = this.state.play.error; this.client.update();
      }
      return;
    }
    if (this.screen !== screen) {
      this.createRoomView?.dispose();
      this.changePasswordModal?.dispose(false);
    }
    await super.navigate(screen);
  }
  update(state) {
    super.update(state);
    // Never hide the outside/error surface when the renderer rejected the scene.
    // Native scene acknowledgement alone does not establish drawable assets.
    if (state?.play.phase === 'scene' && !state.play.render?.supported) {
      this.host.hidden = false;
      if (this.loaded && this.screen !== 'loading') this.navigate('loading');
    }
    this.createRoomView?.update(state);
    const customFlow = ['selecting', 'loading'].includes(this.screen) || !!this.createRoomView;
    if (customFlow) { this.status.hidden = true; this.error.hidden = true; }
    if (this.status && state?.phase === 'ready' && !customFlow) {
      this.status.textContent = state.play.error || state.play.render?.phase === 'error' && state.play.render.message
        || (state.play.busy ? 'Đang chờ server C#…' : '22 bản đồ PvP · Chơi cùng bạn bè');
      this.status.hidden = false;
    }
  }

  buildLogin() {
    super.buildLogin();
    const form = this.loginUser.closest('form');
    const bg = document.createElement('img');
    bg.src = './login-bg.webp';
    bg.alt = '';
    bg.className = 'bb-login-bg';
    this.content.replaceChildren(bg, form);
    form.classList.add('bb-login-card');
    form.querySelector('h1').textContent = 'BANG BANG REBIRTH';
    const button = actionButton('Đăng ký tài khoản', () => {
      const username = this.loginUser.value.trim(), password = this.loginPassword.value;
      this.loginPassword.value = ''; this.run(() => this.client.register(username, password));
    }, { testId: 'csharp-register' });
    // Fail-closed by default: stay hidden/disabled while loading or on error; only reveal when server explicitly returns allowRegistration === true.
    button.hidden = true;
    button.disabled = true;
    const note = element('p', 'Beta kín · Tài khoản do quản trị viên cấp.', 'm8-subtitle');
    const loginNotice = element('p', '', 'bb-login-notice');
    const pendingMsg = this.state?.message || '';
    if (pendingMsg && /Đổi mật khẩu thành công|Phiên đăng nhập đã hết hiệu lực|hết hạn/.test(pendingMsg)) {
      loginNotice.textContent = pendingMsg;
      loginNotice.setAttribute('role', 'status');
      loginNotice.hidden = false;
    } else {
      loginNotice.hidden = true;
    }
    form.append(loginNotice, button, note);
    if (typeof fetch === 'function') {
      fetch('/api/auth/config', { credentials: 'same-origin', cache: 'no-store' })
        .then(r => (r.ok ? r.json() : null))
        .then(cfg => {
          if (cfg && cfg.allowRegistration === true) {
            button.hidden = false;
            button.disabled = false;
            note.textContent = 'Mật khẩu tối thiểu 8 ký tự.';
          }
        })
        .catch(() => { });
    }
  }
  buildLobby() {
    super.buildLobby();
  }
  showSettings() {
    super.showSettings();
    const ctrl = this.settingsController;
    if (!ctrl) return;
    ctrl.supportedActions = [...SUPPORTED_SETTINGS_ACTIONS];
    const baseRender = ctrl.render.bind(ctrl);
    ctrl.render = () => {
      baseRender();
      if (!ctrl.content) return;
      // BA-002: Clear tooltips for the 2 intentionally locked keys (Q Guild, F Spray).
      const qBtn = ctrl.content.querySelector('[data-testid="m81-key-81"]');
      if (qBtn) qBtn.title = 'Skill Guild: Mở khi có hệ thống Guild.';
      const fBtn = ctrl.content.querySelector('[data-testid="m81-key-70"]');
      if (fBtn) fBtn.title = 'Phun sơn xe: Chưa mở trong bản beta.';
      // BA-002 Section 3.2: Place Change Password cleanly inside Tab "Khác" (other).
      if (ctrl.tab === 'other') {
        const body = ctrl.content.querySelector('.m81-settings-body');
        if (body && !body.querySelector('[data-testid="bb-settings-change-password"]')) {
          const blocked = passwordChangeBlockReason(this.state?.play?.phase);
          const row = element('div', null, 'bb-settings-pw-row');
          const btn = actionButton('Đổi mật khẩu', () => {
            const currentBlock = passwordChangeBlockReason(this.state?.play?.phase);
            if (currentBlock) return;
            this.closeSettings?.(false);
            this.openChangePassword();
          }, { className: 'm8-button', testId: 'bb-settings-change-password' });
          if (blocked) {
            btn.disabled = true;
            btn.title = 'Hãy rời phòng / hoàn tất trận để đổi mật khẩu';
          }
          row.append(btn);
          if (blocked) row.append(element('p', 'Hãy rời phòng / hoàn tất trận để đổi mật khẩu.', 'bb-settings-pw-note'));
          body.append(row);
        }
      }
    };
    ctrl.lastRenderKey = '';
    ctrl.render();
  }
  openChangePassword() {
    if (this.changePasswordModal || this.state?.phase !== 'ready') return;
    const blocked = passwordChangeBlockReason(this.state?.play?.phase);
    if (blocked) {
      this.state.play.error = blocked.message;
      this.client.state.play.error = blocked.message;
      this.client.update();
      return;
    }
    this.changePasswordModal = new ChangePasswordModal(this);
  }
  showCreateRoom() {
    if (this.createShade || this.state?.play.busy || this.state?.phase !== 'ready' || this.state?.play.phase !== 'lobby' || this.state?.multiplayer?.queue.active) return;
    this.createRoomView = new CreateRoomView(this);
  }
  buildSelection() {
    super.buildSelection();

    // Chưa mở giao dịch Guild/ngọc tại bước chọn tank của bản C#.
    this.selectionExtras?.dispose();
    this.selectionExtras = null;

    this.selectionFeedback = element('p', null, 'm8-note');
    Object.assign(this.selectionFeedback.style, {
      position: 'absolute',
      left: '238px',
      top: '505px',
      width: '390px',
      height: '22px'
    });
    this.selectionFeedback.setAttribute('role', 'status');
    this.content.append(this.selectionFeedback);

    this.csharpRosterKey = '';
    this.csharpTileFilter = '';

    // Source gọi controller.dispose trước khi tháo màn hiện tại.
    this.controller = {
      update() { },
      dispose: () => this.releaseSelectionArt()
    };
  }

  selectionReadyIds() {
    return this.client.nativeBattleTankIds || [];
  }

  updateSelection() {
    if (!this.state?.play.selection) return;

    const rosterKey = JSON.stringify([
      this.state.flow.roster,
      this.state.flow.lockedAccountIds
    ]);

    if (this.csharpRosterKey !== rosterKey) {
      releaseMatchArt(this.selectionLeft);
      releaseMatchArt(this.selectionRight);
      this.csharpRosterKey = rosterKey;
    }

    super.updateSelection();
    this.renderSelectionTiles();

    const state = this.state;
    const locked = state.flow.lockedAccountIds.includes(state.accountId);

    const available = matchTanks(
      state,
      this.assets.garage,
      this.selectionReadyIds(),
      4,
      ''
    ).some(tank =>
      tank.tankId === state.play.selection.selectedTankId
    );

    this.confirm.disabled = !!state.play.busy || locked || !available;

    const count = readyCount(state.flow);

    this.selectionFeedback.textContent = state.play.error || (!available
      ? 'Tank đang chọn chưa được hỗ trợ ở chế độ này. Hãy chọn tank khác.'
      : locked
        ? 'Đã chốt tank · Chờ server bắt đầu trận.'
        : `${count.ready}/${count.total} người đã chốt tank.`);

    this.selectionFeedback.classList.toggle(
      'error',
      !!state.play.error
    );
  }

  renderSelectionTiles() {
    if (this.screen !== 'selecting' || !this.selectionWindow) return;

    this.selectionItems = matchTanks(
      this.state,
      this.assets.garage,
      this.selectionReadyIds(),
      this.selectionCategory,
      this.selectionSearch.value
    );

    this.selectionWindow.style.height =
      `${Math.ceil(this.selectionItems.length / 5) * 102}px`;

    const filter = JSON.stringify(
      this.selectionItems.map(tank => tank.tankId)
    );

    if (this.csharpTileFilter !== filter) {
      this.csharpTileFilter = filter;
      this.selectionTileKey = '';
    }

    const previous = this.selectionTileKey;

    super.renderSelectionTiles();

    if (previous !== this.selectionTileKey) {
      const children = [...this.selectionWindow.children];

      this.selectionTileCleanups.push(() => {
        for (const child of children)
          releaseMatchArt(child);
      });
    }
  }

  releaseSelectionArt() {
    for (const cleanup of this.selectionTileCleanups || [])
      cleanup();

    this.selectionTileCleanups = [];

    releaseMatchArt(this.selectionLeft);
    releaseMatchArt(this.selectionRight);
    this.selectionInfo?.hide();
  }

  buildLoading() {
    this.loadingView = new NativeMatchLoadingView(this);
  }

  dispose() { this.createRoomView?.dispose(); super.dispose(); }
}
