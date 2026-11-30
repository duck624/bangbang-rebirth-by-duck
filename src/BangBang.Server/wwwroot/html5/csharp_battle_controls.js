// BA-002: 5 newly unlocked battle settings keys (1001 Auto-fire, 71 Battle Info G, 90 Z Attack, 88 X Retreat, 67 C Rally).
import { element } from './m8_ui_helpers.js';
import { nativeInputOptions, nativeEventKey } from './m81_input_options.js';

export const SUPPORTED_SETTINGS_ACTIONS = Object.freeze([82, 69, 32, 1000, 1001, 71, 90, 88, 67]);
export const SIGNAL_COOLDOWN_MS = 2500;

export const TACTICAL_SIGNALS = Object.freeze({
  90: { kind: 'attack', label: 'TẤN CÔNG!', color: '#ff8a75' },
  88: { kind: 'retreat', label: 'RÚT LUI!', color: '#ffd36b' },
  67: { kind: 'rally', label: 'TẬP HỢP!', color: '#7be3ff' }
});

export function signalMetaByKind(kind) {
  return Object.values(TACTICAL_SIGNALS).find(s => s.kind === kind) || null;
}

export class BattleControlsOverlay {
  constructor({ host, client, getState, tankName = id => `Tank ${id}` }) {
    this.host = host;
    this.client = client;
    this.getState = getState;
    this.tankName = tankName;
    this.scoreboardOpen = false;
    this.lastSignalAt = 0;
    this.toastTimer = null;

    this.board = element('section', null, 'bb-battle-scoreboard');
    this.board.setAttribute('role', 'region');
    this.board.setAttribute('aria-label', 'Thông tin chiến trường');
    this.board.hidden = true;

    this.toast = element('div', null, 'bb-battle-signal-toast');
    this.toast.setAttribute('role', 'status');
    this.toast.hidden = true;

    host?.append(this.board, this.toast);

    this.onKeyDown = event => this.handleKeyDown(event);
    this.onKeyUp = event => this.handleKeyUp(event);
    if (typeof window !== 'undefined' && window.addEventListener) {
      window.addEventListener('keydown', this.onKeyDown);
      window.addEventListener('keyup', this.onKeyUp);
    }
  }

  activeActionFor(event) {
    const state = this.getState?.();
    if (!state || state.phase !== 'ready' || state.play?.phase !== 'scene') return null;
    const tag = event.target?.tagName?.toUpperCase?.();
    if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') return null;
    const keyCode = nativeEventKey(event);
    if (keyCode == null) return null;
    const opts = nativeInputOptions(state.meta?.settings);
    return opts.byKey.get(keyCode) ?? null;
  }

  handleKeyDown(event) {
    if (event.repeat || event.ctrlKey || event.altKey || event.metaKey) return;
    const action = this.activeActionFor(event);
    if (action === 71) {
      if (!this.scoreboardOpen) {
        this.scoreboardOpen = true;
        this.renderScoreboard();
      }
      return;
    }
    const signal = TACTICAL_SIGNALS[action];
    if (signal) {
      const now = Date.now();
      if (now - this.lastSignalAt < SIGNAL_COOLDOWN_MS) {
        this.showToast('Đang hồi tín hiệu, vui lòng chờ vài giây…', '#ffd36b');
        return;
      }
      this.lastSignalAt = now;
      this.client?.sendBattleSignal?.(signal.kind).catch(err => {
        if (err?.message) this.showToast(err.message, '#ffd36b');
      });
    }
  }

  handleKeyUp(event) {
    if (!this.scoreboardOpen) return;
    const action = this.activeActionFor(event);
    if (action === 71 || event.key === 'Escape') {
      this.scoreboardOpen = false;
      this.board.hidden = true;
    }
  }

  onIncomingSignal(signal) {
    const meta = signalMetaByKind(signal?.kind);
    if (!meta) return;
    const sender = signal.sender_name || 'Đồng đội';
    this.showToast(`[Đồng đội] ${sender}: ${meta.label}`, meta.color);
  }

  showToast(text, color = '#7be3ff') {
    if (!this.toast) return;
    this.toast.textContent = text;
    this.toast.style.borderColor = color;
    this.toast.style.color = color;
    this.toast.hidden = false;
    clearTimeout(this.toastTimer);
    this.toastTimer = setTimeout(() => { if (this.toast) this.toast.hidden = true; }, 2800);
  }

  update(state) {
    if (!state || state.play?.phase !== 'scene') {
      if (this.scoreboardOpen) { this.scoreboardOpen = false; this.board.hidden = true; }
      return;
    }
    if (this.scoreboardOpen) this.renderScoreboard();
  }

  renderScoreboard() {
    const state = this.getState?.();
    const roster = state?.flow?.roster || [];
    const actors = state?.play?.scene?.actors || [];
    const byAccount = new Map(actors.map(a => [a.accountId, a]));

    this.board.replaceChildren();
    this.board.append(element('h3', 'THÔNG TIN CHIẾN TRƯỜNG (Nhả phím G để đóng)'));
    const cols = element('div', null, 'bb-scoreboard-cols');
    for (const [camp, title] of [[1, 'Phe 1'], [2, 'Phe 2']]) {
      const col = element('div', null, 'bb-scoreboard-col');
      col.append(element('h4', title));
      const list = element('ul');
      for (const p of roster.filter(r => r.camp === camp)) {
        const actor = byAccount.get(p.accountId);
        const status = actor ? (actor.alive === false ? 'Đã hạ' : `HP ${Math.max(0, Math.round(actor.hp || 0))}`) : 'Sẵn sàng';
        const li = element('li', `${p.name}${p.bot ? ' (Bot)' : ''} · ${this.tankName(p.tankId)} · ${status}`);
        list.append(li);
      }
      col.append(list);
      cols.append(col);
    }
    this.board.append(cols);
    this.board.hidden = false;
  }

  dispose() {
    clearTimeout(this.toastTimer);
    if (typeof window !== 'undefined' && window.removeEventListener) {
      window.removeEventListener('keydown', this.onKeyDown);
      window.removeEventListener('keyup', this.onKeyUp);
    }
    this.board?.remove();
    this.toast?.remove();
  }
}
