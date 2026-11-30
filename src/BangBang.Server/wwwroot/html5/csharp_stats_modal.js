// BA-004: Match History & PvP Leaderboard Modal (2 tabs).
// Strictly renders all text via textContent (plain text nodes only).

export const STATS_REFRESH_DEBOUNCE_MS = 1200;

export const MAP_NAMES_VI = Object.freeze({
  1: 'Đền Maya', 4: 'Pháo đài cổ', 7: 'Sân tập sa mạc', 9: 'Trạm vũ trụ',
  10: 'Hẻm núi', 12: 'Thành phố tuyết', 14: 'Thung lũng xanh', 17: 'Cảng biển',
  18: 'Nhà máy', 19: 'Robo', 20: 'Dắt bò', 21: 'Đấu trường cổ',
  30: 'Khu rừng', 34: 'Thành cổ', 35: 'Vùng băng giá', 36: 'Mê cung',
  37: 'Sa mạc lửa', 40: 'Cổng không gian', 50: 'Vườn treo', 70: 'Tháp cổ',
  169: 'Đảo rồng', 170: 'Thánh địa'
});

export function isStatsModalAllowed(state) {
  if (!state || state.phase !== 'ready') return false;
  const playPhase = state.play?.phase;
  return playPhase === 'lobby' || playPhase === 'room';
}

export function formatDuration(seconds) {
  const s = Math.max(0, Math.floor(Number(seconds) || 0));
  const mm = String(Math.floor(s / 60)).padStart(2, '0');
  const ss = String(s % 60).padStart(2, '0');
  return `${mm}:${ss}`;
}

export function formatFinishedAt(unixSeconds) {
  const ms = Number(unixSeconds) > 1e12 ? Number(unixSeconds) : Number(unixSeconds) * 1000;
  if (!Number.isFinite(ms) || ms <= 0) return '—';
  const d = new Date(ms);
  const dd = String(d.getDate()).padStart(2, '0');
  const mo = String(d.getMonth() + 1).padStart(2, '0');
  const hh = String(d.getHours()).padStart(2, '0');
  const mm = String(d.getMinutes()).padStart(2, '0');
  return `${dd}/${mo} ${hh}:${mm}`;
}

export function resultLabelVi(result) {
  if (result === 'win') return 'Thắng';
  if (result === 'loss') return 'Thua';
  return 'Hòa';
}

function el(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text != null) node.textContent = String(text);
  return node;
}

export class StatsModalController {
  constructor({ host, client, getState, resolveTankName = id => `Tank #${id}`, resolveMapName = id => MAP_NAMES_VI[id] || `Bản đồ #${id}`, now = () => Date.now() }) {
    this.host = host;
    this.client = client;
    this.getState = getState;
    this.resolveTankName = resolveTankName;
    this.resolveMapName = resolveMapName;
    this.now = now;

    this.isOpen = false;
    this.activeTab = 'leaderboard';
    this.historyFilter = 'all';
    this.busy = false;
    this.lastRefreshAt = 0;
    this.leaderboard = null;
    this.history = null;
    this.error = '';

    this.backdrop = el('div', 'bb-stats-backdrop');
    this.backdrop.hidden = true;
    this.backdrop.onclick = event => { if (event.target === this.backdrop) this.close(); };

    this.dialog = el('section', 'bb-stats-modal');
    this.dialog.setAttribute('role', 'dialog');
    this.dialog.setAttribute('aria-modal', 'true');
    this.dialog.setAttribute('aria-label', 'Bảng xếp hạng PvP và Lịch sử đấu');

    const header = el('div', 'bb-stats-header');
    const title = el('h2', 'bb-stats-title', 'Bảng xếp hạng & Lịch sử đấu');
    const headerRight = el('div', 'bb-stats-header-actions');

    this.refreshBtn = el('button', 'bb-stats-btn', 'Làm mới');
    this.refreshBtn.type = 'button';
    this.refreshBtn.onclick = () => this.refresh(false);

    this.closeBtn = el('button', 'bb-stats-close', 'Đóng');
    this.closeBtn.type = 'button';
    this.closeBtn.onclick = () => this.close();

    headerRight.append(this.refreshBtn, this.closeBtn);
    header.append(title, headerRight);

    const tabs = el('div', 'bb-stats-tabs');
    this.lbTab = el('button', 'bb-stats-tab active', 'Bảng xếp hạng PvP');
    this.lbTab.type = 'button';
    this.lbTab.onclick = () => this.switchTab('leaderboard');

    this.histTab = el('button', 'bb-stats-tab', 'Lịch sử đấu');
    this.histTab.type = 'button';
    this.histTab.onclick = () => this.switchTab('history');
    tabs.append(this.lbTab, this.histTab);

    this.filterBar = el('div', 'bb-stats-filters');
    this.filterBar.hidden = true;
    this.filterButtons = {};
    for (const [key, label] of [['all', 'Tất cả'], ['pvp', 'PvP'], ['bot', 'Đấu Bot']]) {
      const btn = el('button', `bb-stats-filter${key === 'all' ? ' active' : ''}`, label);
      btn.type = 'button';
      btn.onclick = () => this.setHistoryFilter(key);
      this.filterButtons[key] = btn;
      this.filterBar.append(btn);
    }

    this.errorBox = el('div', 'bb-stats-error');
    this.errorBox.setAttribute('role', 'alert');
    this.errorBox.hidden = true;

    this.content = el('div', 'bb-stats-content');
    this.selfBar = el('div', 'bb-stats-self-bar');
    this.selfBar.hidden = true;

    this.dialog.append(header, tabs, this.filterBar, this.errorBox, this.content, this.selfBar);
    this.backdrop.append(this.dialog);
    this.host?.append(this.backdrop);

    this.onKeyDown = event => { if (this.isOpen && event.key === 'Escape') this.close(); };
    if (typeof window !== 'undefined' && window.addEventListener) {
      window.addEventListener('keydown', this.onKeyDown);
    }
  }

  open(tab = 'leaderboard') {
    const state = this.getState?.();
    if (!isStatsModalAllowed(state)) return false;
    this.isOpen = true;
    this.activeTab = tab === 'history' ? 'history' : 'leaderboard';
    this.backdrop.hidden = false;
    this.updateChrome();
    this.refresh(true);
    return true;
  }

  close() {
    if (!this.isOpen) return;
    this.isOpen = false;
    this.backdrop.hidden = true;
  }

  sync(state) {
    if (this.isOpen && !isStatsModalAllowed(state)) {
      this.close();
    }
  }

  switchTab(tab) {
    if (this.activeTab === tab) return;
    this.activeTab = tab;
    this.error = '';
    this.updateChrome();
    this.refresh(true);
  }

  setHistoryFilter(filter) {
    if (this.historyFilter === filter) return;
    this.historyFilter = filter;
    this.updateChrome();
    this.refresh(true);
  }

  updateChrome() {
    this.lbTab.classList.toggle('active', this.activeTab === 'leaderboard');
    this.histTab.classList.toggle('active', this.activeTab === 'history');
    this.filterBar.hidden = this.activeTab !== 'history';
    this.selfBar.hidden = this.activeTab !== 'leaderboard';
    for (const [key, btn] of Object.entries(this.filterButtons)) {
      btn.classList.toggle('active', key === this.historyFilter);
    }
    this.refreshBtn.disabled = this.busy;
    this.errorBox.textContent = this.error;
    this.errorBox.hidden = !this.error;
  }

  async refresh(force = false) {
    if (!this.isOpen || this.busy) return;
    const nowMs = this.now();
    if (!force && nowMs - this.lastRefreshAt < STATS_REFRESH_DEBOUNCE_MS) return;

    this.busy = true;
    this.error = '';
    this.lastRefreshAt = nowMs;
    this.updateChrome();
    this.content.replaceChildren(el('div', 'bb-stats-loading', 'Đang tải dữ liệu...'));

    try {
      if (this.activeTab === 'leaderboard') {
        this.leaderboard = await this.client.getLeaderboard(20);
        this.renderLeaderboard();
      } else {
        this.history = await this.client.getMatchHistory(20, this.historyFilter);
        this.renderHistory();
      }
    } catch (err) {
      this.error = err?.message || 'Không thể tải dữ liệu thống kê.';
      this.content.replaceChildren(el('div', 'bb-stats-empty', this.error));
    } finally {
      this.busy = false;
      this.updateChrome();
    }
  }

  renderLeaderboard() {
    const entries = this.leaderboard?.entries || [];
    const self = this.leaderboard?.self || null;

    if (!entries.length) {
      this.content.replaceChildren(el('div', 'bb-stats-empty', 'Chưa có dữ liệu xếp hạng PvP.'));
    } else {
      const table = el('table', 'bb-stats-table');
      const thead = el('thead');
      const hr = el('tr');
      for (const h of ['Hạng', 'Người chơi', 'Thắng', 'Số trận', 'Tỉ lệ thắng', 'KDA']) {
        hr.append(el('th', null, h));
      }
      thead.append(hr);

      const tbody = el('tbody');
      const selfId = Number(this.getState?.()?.accountId || 0);
      for (const row of entries) {
        const tr = el('tr', Number(row.account_id) === selfId ? 'bb-stats-row-self' : '');
        tr.append(
          el('td', 'bb-stats-rank', `#${row.rank}`),
          el('td', 'bb-stats-name', row.display_name || 'Người chơi'),
          el('td', null, String(row.wins)),
          el('td', null, String(row.matches)),
          el('td', null, `${Number(row.win_rate).toFixed(1)}%`),
          el('td', null, Number(row.kda).toFixed(2))
        );
        tbody.append(tr);
      }
      table.append(thead, tbody);
      this.content.replaceChildren(table);
    }

    if (self) {
      this.selfBar.textContent =
        `Hạng của bạn: #${self.rank} · ${self.display_name} · ${self.wins} thắng / ${self.matches} trận (${Number(self.win_rate).toFixed(1)}%) · KDA ${Number(self.kda).toFixed(2)}`;
    } else {
      this.selfBar.textContent =
        'Bạn chưa có trận PvP hợp lệ nào. Hãy đấu PvP người vs người (≥ 60 giây) để lên bảng xếp hạng.';
    }
    this.selfBar.hidden = false;
  }

  renderHistory() {
    const matches = this.history?.matches || [];
    if (!matches.length) {
      this.content.replaceChildren(el('div', 'bb-stats-empty', 'Chưa có lịch sử đấu nào.'));
      return;
    }

    const list = el('div', 'bb-stats-history-list');
    for (const m of matches) {
      const item = el('div', `bb-stats-history-row bb-res-${m.result || 'draw'}`);
      const modeText = `${m.room_mode === 'pvp' ? 'PvP' : 'Đấu Bot'} ${m.team_size}v${m.team_size}`;
      item.append(
        el('span', `bb-stats-badge bb-res-${m.result || 'draw'}`, resultLabelVi(m.result)),
        el('span', 'bb-stats-mode', modeText),
        el('span', 'bb-stats-map', this.resolveMapName(m.map_id)),
        el('span', 'bb-stats-tank', this.resolveTankName(m.tank_id)),
        el('span', 'bb-stats-kda', `${m.kills} / ${m.deaths} / ${m.assists}`),
        el('span', 'bb-stats-dur', formatDuration(m.duration_sec)),
        el('span', 'bb-stats-when', formatFinishedAt(m.finished_at))
      );
      list.append(item);
    }
    this.content.replaceChildren(list);
  }

  destroy() {
    if (typeof window !== 'undefined' && window.removeEventListener) {
      window.removeEventListener('keydown', this.onKeyDown);
    }
    this.backdrop.remove();
  }
}
