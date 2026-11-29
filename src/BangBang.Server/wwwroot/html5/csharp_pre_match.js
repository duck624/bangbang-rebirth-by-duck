import { element, actionButton, assetImage, textInput, setText } from './m8_ui_helpers.js';
import { battleMapName } from './m810_modes.js';
import { selectionSecondsLeft } from './m8_flow_state.js';
import { selectionTankInfo } from './m81_selection_info.js';
import { loadingProgress, preloadLoadingRoster } from './m86_loading.js';
import { FLOW_GROUPS, TANK_GROUPS, BOT_DIFFICULTIES, PVP_FORMATIONS, roomMaps, matchTanks, readyCount, selectedMap, roomSetup, mapObjective, legacyBotMap, LEGACY_BOT_TANKS } from './csharp_pre_match_model.js';


export function installPreMatchStyles() {
  if (document.getElementById('bb-pre-match-style')) return;
  const link = element('link'); link.id = 'bb-pre-match-style'; link.rel = 'stylesheet';
  link.href = new URL('./csharp_pre_match.css?v=3', import.meta.url).href; document.head.append(link);
}
function button(text, click, kind = '', testId = '') { return actionButton(text, click, { className: `bb-button ${kind}`, testId }); }
function image(ui, id, className = '') { return assetImage(ui.assets.m3?.maps?.[String(id)]?.preview, '', className); }
function heading(title, subtitle, step) {
  const root = element('header', null, 'bb-heading'), text = element('div');
  text.append(element('span', 'BANG BANG REBIRTH', 'bb-eyebrow'), element('h1', title), element('p', subtitle, 'bb-muted'));
  const steps = element('ol', null, 'bb-steps'); steps.setAttribute('aria-label', 'Các bước vào trận');
  ['Tạo phòng', 'Chọn tank', 'Vào trận'].forEach((label, i) => {
    const li = element('li', null, i + 1 === step ? 'active' : i + 1 < step ? 'done' : '');
    li.append(element('span', String(i + 1)), element('span', label)); if (i + 1 === step) li.setAttribute('aria-current', 'step'); steps.append(li);
  });
  root.append(text, steps); return root;
}
function message() { const n = element('p', null, 'bb-message'); n.setAttribute('role', 'status'); return n; }
function disposePortraits(list) { for (const p of list) p.dispose?.(); list.length = 0; }
function portrait(ui, tank, size, list) {
  const p = ui.assets.portraitForTank(tank, { size, animate: false, preferNative: false, clearEffect: true }); list.push(p); return p;
}
function trapFocus(root, event) {
  if (event.key !== 'Tab') return;
  const controls = [...root.querySelectorAll('button:not(:disabled),input:not(:disabled),select:not(:disabled),summary,[tabindex="0"]')].filter(n => !n.hidden);
  if (!controls.length) return;
  if (event.shiftKey && document.activeElement === controls[0]) { event.preventDefault(); controls.at(-1).focus(); }
  else if (!event.shiftKey && document.activeElement === controls.at(-1)) { event.preventDefault(); controls[0].focus(); }
}

export class CreateRoomView {
  constructor(ui) {
    this.ui = ui; this.group = 'Tất cả'; this.selected = selectedMap(ui.client.nativeBattleMapIds, ui.state.play.setup?.mode); this.botTankId = 0; this.botDifficulty = 'normal'; this.pvpTeamSize = 0; this.submitting = false;
    this.focus = document.activeElement; this.previousInert = [...ui.content.children].map(n => [n, n.inert]);
    for (const [n] of this.previousInert) n.inert = true;
    this.root = element('div', null, 'bb-create-shade'); this.root.dataset.testid = 'bb-create-dialog'; ui.createShade = this.root;
    this.panel = element('section', null, 'bb-flow bb-create'); this.panel.setAttribute('role', 'dialog'); this.panel.setAttribute('aria-modal', 'true'); this.panel.setAttribute('aria-label', 'Tạo phòng và chọn bản đồ');
    this.closeButton = button('Đóng', () => this.close(), 'quiet', 'bb-close-create'); this.closeButton.setAttribute('aria-label', 'Đóng cửa sổ tạo phòng');
    this.panel.append(heading('Tạo phòng', 'Chọn bản đồ rồi mời bạn bè vào cùng chơi.', 1), this.closeButton);
    this.main = element('div', null, 'bb-create-main'); const browse = element('section', null, 'bb-map-browser');
    this.search = textInput('', { placeholder: 'Tìm tên bản đồ…', maxLength: 60 }); this.search.setAttribute('aria-label', 'Tìm bản đồ'); this.search.dataset.testid = 'bb-map-search';
    this.search.addEventListener('input', () => this.renderMaps());
    this.tabs = element('div', null, 'bb-tabs'); this.tabs.setAttribute('aria-label', 'Lọc chế độ'); this.groupButtons = [];
    for (const group of FLOW_GROUPS) { const b = button(group, () => { this.group = group; this.renderMaps(); }, 'tab'); this.groupButtons.push([group, b]); this.tabs.append(b); }
    this.count = element('span', null, 'bb-counter'); const tools = element('div', null, 'bb-search-row'); tools.append(this.search, this.count);
    this.grid = element('div', null, 'bb-maps'); this.grid.setAttribute('aria-label', 'Danh sách bản đồ');
    browse.append(tools, this.tabs, this.grid); this.detail = element('aside', null, 'bb-map-detail'); this.main.append(browse, this.detail); this.panel.append(this.main);
    const foot = element('footer', null, 'bb-create-footer'); this.feedback = message(); this.confirm = button('Tạo phòng', () => this.submit(), 'primary', 'm8-create-room'); ui.createConfirm = this.confirm;
    foot.append(this.feedback, this.confirm); this.panel.append(foot); this.root.append(this.panel); ui.content.append(this.root);
    this.root.addEventListener('keydown', e => { if (e.key === 'Escape') { e.stopPropagation(); this.close(); } else trapFocus(this.panel, e); });
    this.renderMaps(); this.renderDetail(); this.update(ui.state); this.search.focus();
  }
  renderMaps() {
    const maps = roomMaps(
      this.ui.client.nativeBattleMapIds,
      this.group,
      this.search.value
    );

    this.mapButtons = [];
    setText(this.count, `${maps.length} bản đồ`);

    for (const [g, b] of this.groupButtons)
      b.setAttribute('aria-pressed', String(g === this.group));

    this.grid.replaceChildren(...maps.map(map => {
      const b = button('', () => {
        if (this.submitting) return;

        this.selected = map;
        if (!legacyBotMap(map.mapId)) this.botTankId = 0;

        for (const [m, node] of this.mapButtons)
          node.setAttribute(
            'aria-pressed',
            String(m.mode === map.mode)
          );

        this.renderDetail();
        this.update(this.ui.state);
      }, 'map', 'bb-map-' + map.mapId);

      b.setAttribute('aria-label', `${map.name} · ${map.group}`);
      b.setAttribute(
        'aria-pressed',
        String(map.mode === this.selected?.mode)
      );
      b.title = map.name;

      const thumb = image(this.ui, map.mapId, 'bb-map-thumb');
      thumb.loading = 'lazy';

      b.append(
        thumb,
        element('strong', map.name),
        element('span', map.group, 'bb-muted')
      );

      this.mapButtons.push([map, b]);
      return b;
    }));

    if (!maps.length) {
      this.grid.append(element(
        'p',
        'Không tìm thấy bản đồ. Thử tên khác hoặc chọn “Tất cả”.',
        'bb-empty'
      ));
    }
  }

  renderDetail() {
    const map = this.selected;
    this.detail.replaceChildren();

    if (!map) {
      this.detail.append(element(
        'p', 'Chưa có bản đồ để tạo phòng.', 'bb-empty'
      ));
      return;
    }

    this.detail.append(
      image(this.ui, map.mapId, 'bb-map-hero'),
      element('span', map.group, 'bb-tag'),
      element('h2', map.name),
      element('p', mapObjective(map), 'bb-objective')
    );

    const facts = element('dl', null, 'bb-map-facts');

    for (const [label, value] of [
      ['Người chơi', '2–10 người'],
      ['Đội hình', 'Tối đa 5 người mỗi phe'],
      ['Tham gia', 'Mời bạn bằng mã phòng']
    ]) {
      facts.append(element('dt', label), element('dd', value));
    }

    this.botSelect = element('select');
    this.botSelect.setAttribute('aria-label', 'Chọn đối thủ bot');
    this.botSelect.dataset.testid = 'bb-bot-tank';

    const botOptions = [
      [0, 'PvP toàn người (1v1–5v5, không bot)'],
      [-1, 'Đấu bot 1v1 (1 người · 1 bot ngẫu nhiên)'],
      [-2, 'Đấu bot 2v2 (2 người · 2 bot)'],
      [-3, 'Đấu bot 3v3 (3 người · 3 bot)'],
      [-4, 'Đấu bot 4v4 (3–4 người · bù bot)'],
      [-5, 'Đấu bot 5v5 (3–5 người · bù bot)'],
      ...LEGACY_BOT_TANKS.map(id => [id, `Đấu bot 1v1 · ${this.ui.assets.tankName(id)} (Cấp 6)`])
    ];

    for (const [id, label] of botOptions) {
      const option = element('option', label);
      option.value = String(id);
      this.botSelect.append(option);
    }

    this.botSelect.value = String(this.botTankId);
    this.botSelect.disabled = !legacyBotMap(map.mapId);

    this.difficultySelect = element('select');
    this.difficultySelect.setAttribute('aria-label', 'Chọn độ khó bot');
    this.difficultySelect.dataset.testid = 'bb-bot-difficulty';
    for (const item of BOT_DIFFICULTIES) {
      const option = element('option', item.label);
      option.value = item.id;
      this.difficultySelect.append(option);
    }
    this.difficultySelect.value = this.botDifficulty;
    this.difficultySelect.disabled = !legacyBotMap(map.mapId) || this.botTankId === 0;

    this.pvpSelect = element('select');
    this.pvpSelect.setAttribute('aria-label', 'Đội hình PvP toàn người');
    this.pvpSelect.dataset.testid = 'bb-pvp-size';
    for (const [val, label] of [[0, 'Tự do (1v1–5v5, chia đều hai phe)'], ...PVP_FORMATIONS.map(f => [f.size, f.label])]) {
      const option = element('option', label);
      option.value = String(val);
      this.pvpSelect.append(option);
    }
    this.pvpSelect.value = String(this.pvpTeamSize);
    this.pvpSelect.disabled = this.botTankId !== 0;
    this.pvpSelect.addEventListener('change', () => {
      this.pvpTeamSize = Number(this.pvpSelect.value);
    });

    this.botSelect.addEventListener('change', () => {
      this.botTankId = Number(this.botSelect.value);
      if (this.difficultySelect)
        this.difficultySelect.disabled = !legacyBotMap(this.selected?.mapId) || this.botTankId === 0;
      if (this.pvpSelect)
        this.pvpSelect.disabled = this.botTankId !== 0;
    });

    this.difficultySelect.addEventListener('change', () => {
      this.botDifficulty = this.difficultySelect.value;
    });

    const botLabel = element('label', null, 'bb-bot-label');
    botLabel.append(element('span', 'Chế độ & Bot'), this.botSelect);

    const pvpLabel = element('label', null, 'bb-bot-label');
    pvpLabel.append(element('span', 'Đội hình PvP'), this.pvpSelect);

    const diffLabel = element('label', null, 'bb-bot-label');
    diffLabel.append(element('span', 'Độ khó bot'), this.difficultySelect);

    this.detail.append(
      botLabel,
      pvpLabel,
      diffLabel,
      element(
        'p',
        legacyBotMap(map.mapId)
          ? 'PvP toàn người: 1v1–5v5 (2–10 người, chia đều 2 phe, không bot). Đấu bot: 1 người 1v1 (1 bot), 2 người 2v2 (2 bot), 3–5 người chọn 3v3–5v5 (tự bù bot).'
          : 'Bot chỉ khả dụng trên các bản đồ đã mở hỗ trợ AI.',
        'bb-help'
      ),
      facts,
      element(
        'p',
        'Sau khi tạo, bạn có thể chia sẻ mã phòng và chờ mọi người sẵn sàng.',
        'bb-help'
      )
    );
  }

  update(state) {
    if (this.disposed) return;

    const busy = this.submitting || !!state.play.busy;
    const unavailable = state.phase !== 'ready'
      || state.play.phase !== 'lobby'
      || !!state.multiplayer?.queue.active;

    this.confirm.disabled = busy || unavailable || !this.selected;
    this.closeButton.disabled = busy;
    this.search.disabled = busy;

    if (this.botSelect) {
      this.botSelect.disabled =
        busy || !legacyBotMap(this.selected?.mapId);
    }
    if (this.pvpSelect) {
      this.pvpSelect.disabled = busy || this.botTankId !== 0;
    }
    if (this.difficultySelect) {
      this.difficultySelect.disabled =
        busy || !legacyBotMap(this.selected?.mapId) || this.botTankId === 0;
    }

    for (const [, b] of [...this.mapButtons, ...this.groupButtons])
      b.disabled = busy;

    setText(this.confirm, busy ? 'Đang tạo phòng…' : 'Tạo phòng');

    setText(
      this.feedback,
      state.play.error || (busy
        ? 'Đang chuẩn bị phòng…'
        : this.selected
          ? 'Đã chọn ' + this.selected.name
          : 'Hãy chọn một bản đồ.')
    );

    this.feedback.classList.toggle('error', !!state.play.error);
  }

  submit() {
    if (this.confirm.disabled || this.submitting || this.disposed) return;
    const ui = this.ui, map = this.selected, generation = ui.client.generation, account = ui.state.accountId, token = ui.screenToken; this.submitting = true; this.update(ui.state);
    return ui.run(async () => {
      try {
        const saved = await ui.client.saveBotSetup(roomSetup(ui.state.play.setup, map, this.botTankId, this.botDifficulty, this.pvpTeamSize));
        if (saved === null || this.disposed || generation !== ui.client.generation || account !== ui.state.accountId || token !== ui.screenToken || ui.createShade !== this.root || ui.state.phase !== 'ready' || ui.state.play.phase !== 'lobby') return;
        await ui.client.createRoom();
      } finally { this.submitting = false; if (!this.disposed) this.update(ui.state); }
    });
  }
  close() { if (!this.submitting && !this.ui.state.play.busy) this.dispose(true); }
  dispose(focus = false) {
    if (this.disposed) return; this.disposed = true; this.root.remove();
    for (const [n, inert] of this.previousInert) if (n.isConnected) n.inert = inert;
    if (this.ui.createShade === this.root) { this.ui.createShade = null; this.ui.createConfirm = null; }
    if (this.ui.createRoomView === this) this.ui.createRoomView = null;
    if (focus && this.focus?.isConnected) this.focus.focus();
  }
}

function teamStrip(ui, state, camp, portraits) {
  const section = element('section', null, 'bb-team-strip'); section.dataset.camp = String(camp);
  const mine = state.flow.roster.find(p => p.accountId === state.accountId)?.camp || 1;
  section.append(element('h2', camp === mine ? 'Đội bạn' : 'Đối thủ'));
  const list = element('div', null, 'bb-team-chips'), locked = new Set(state.flow.lockedAccountIds);
  for (const p of state.flow.roster.filter(p => p.camp === camp)) {
    const chip = element('div', null, 'bb-player-chip'), ready = locked.has(p.accountId) || !!p.bot; chip.title = p.name; chip.dataset.self = String(p.accountId === state.accountId);
    chip.append(portrait(ui, { ...p, level: p.tankLevel || 1 }, 32, portraits), element('span', p.accountId === state.accountId ? `${p.name} · Bạn` : p.name), element('span', ready ? '✓' : '…', 'bb-player-check'));
    chip.setAttribute('aria-label', `${p.name}: ${ready ? 'đã chốt tank' : 'đang chọn tank'}`); list.append(chip);
  }
  section.append(list); return section;
}

export class TankSelectionView {
  constructor(ui) {
    this.ui = ui; this.category = 4; this.gridPortraits = []; this.teamPortraits = []; this.detailPortraits = [];
    this.root = element('section', null, 'bb-flow bb-selection'); this.root.dataset.testid = 'bb-tank-selection';
    this.root.append(heading('Chọn tank', 'Chọn tank yêu thích, xem kỹ năng rồi xác nhận.', 2));
    this.teams = element('div', null, 'bb-teams'); this.root.append(this.teams);
    const main = element('div', null, 'bb-selection-main'), browse = element('section', null, 'bb-tank-browser');
    this.search = textInput('', { placeholder: 'Tìm tank theo tên…', maxLength: 60 }); this.search.setAttribute('aria-label', 'Tìm tank'); this.search.dataset.testid = 'm8-selection-search'; this.search.addEventListener('input', () => this.renderGrid());
    this.count = element('span', null, 'bb-counter'); const tools = element('div', null, 'bb-search-row'); tools.append(this.search, this.count);
    this.tabs = element('div', null, 'bb-tabs'); this.categoryButtons = [];
    for (const cat of TANK_GROUPS) { const b = button(cat.label, () => { this.category = cat.id; this.renderGrid(); }, 'tab', 'bb-tank-category-' + cat.id); this.categoryButtons.push([cat, b]); this.tabs.append(b); }
    this.grid = element('div', null, 'bb-tanks'); this.grid.setAttribute('aria-label', 'Tank có thể chọn');
    browse.append(tools, this.tabs, this.grid); this.detail = element('aside', null, 'bb-tank-detail'); main.append(browse, this.detail); this.root.append(main);
    const foot = element('footer', null, 'bb-selection-footer'); this.countdown = element('strong', '—', 'bb-countdown'); this.countdown.setAttribute('aria-label', 'Thời gian chọn còn lại');
    this.feedback = message(); this.confirm = button('Xác nhận tank', () => ui.run(() => ui.client.confirmTank()), 'primary', 'm8-confirm');
    this.leave = button('Rời phòng', () => ui.run(() => ui.client.leaveRoom()), 'quiet', 'm8-cancel-selection'); foot.append(this.countdown, this.feedback, this.leave, this.confirm); this.root.append(foot); ui.content.append(this.root); this.search.focus();
  }
  update(state) {
    if (!state.play.selection || this.disposed) return;
    const selection = state.play.selection, locked = state.flow.lockedAccountIds.includes(state.accountId), busy = !!state.play.busy;
    this.locked = locked; this.disabled = locked || busy;
    const gridKey = JSON.stringify([state.meta.tanks, selection.selectedTankId, this.disabled]); if (this.gridKey !== gridKey) { this.gridKey = gridKey; this.renderGrid(); }
    const rosterKey = JSON.stringify([state.flow.roster, state.flow.lockedAccountIds]); if (this.rosterKey !== rosterKey) {
      this.rosterKey = rosterKey; disposePortraits(this.teamPortraits); this.teams.replaceChildren(teamStrip(this.ui, state, 1, this.teamPortraits), teamStrip(this.ui, state, 2, this.teamPortraits));
      // Preload the same source portraits used by loading; do not manufacture readiness.
      preloadLoadingRoster(this.ui.assets, state);
    }
    const selected = (state.meta.tanks || []).find(t => t.tankId === selection.selectedTankId), detailKey = JSON.stringify([selected, locked]);
    if (this.detailKey !== detailKey) { this.detailKey = detailKey; this.renderDetail(selected, locked); }
    this.confirm.disabled = this.disabled || !selected; this.leave.disabled = busy;
    setText(this.confirm, locked ? '✓ Đã chốt tank' : busy ? 'Đang xác nhận…' : 'Xác nhận tank');
    const count = readyCount(state.flow); setText(this.feedback, state.play.error || (locked ? `Đã chốt · Chờ mọi người (${count.ready}/${count.total}).` : `${count.ready}/${count.total} người đã chốt · Có thể đổi tank trước khi xác nhận.`));
    this.feedback.classList.toggle('error', !!state.play.error); this.tick();
  }
  renderGrid() {
    const ui = this.ui, state = ui.state; if (!state.play.selection) return;
    const top = this.grid.scrollTop; disposePortraits(this.gridPortraits); this.tankButtons = [];
    const tanks = matchTanks(state, ui.assets.garage, ui.client.nativeBattleTankIds, this.category, this.search.value); setText(this.count, `${tanks.length} tank`);
    for (const [c, b] of this.categoryButtons) b.setAttribute('aria-pressed', String(c.id === this.category));
    this.grid.replaceChildren(...tanks.map(t => {
      const selected = t.tankId === state.play.selection.selectedTankId, name = ui.assets.tankName(t.tankId);
      const b = button('', () => ui.run(() => ui.client.selectTank(t.tankId)), 'tank', 'm8-select-' + t.tankId); b.disabled = this.disabled;
      b.dataset.tankId = String(t.tankId); b.setAttribute('aria-pressed', String(selected)); b.setAttribute('aria-label', `${name} · Cấp ${t.level || 1}${selected ? ' · Đang chọn' : ''}`); b.title = name;
      const art = portrait(ui, t, 76, this.gridPortraits); b.append(art, element('strong', name), element('span', `Cấp ${t.level || 1}`, 'bb-tank-level')); this.tankButtons.push(b); return b;
    }));
    this.grid.scrollTop = top;
    if (!tanks.length) this.grid.append(element('p', 'Không tìm thấy tank phù hợp. Thử tên khác hoặc chọn “Tất cả”.', 'bb-empty'));
  }
  renderDetail(tank, locked) {
    disposePortraits(this.detailPortraits); this.detail.replaceChildren();
    if (!tank) { this.detail.append(element('p', 'Chọn một tank để xem kỹ năng.', 'bb-empty')); return; }
    const ui = this.ui, info = selectionTankInfo(ui.assets.garage, { ...tank, externalId: ui.assets.tankExternal(tank) });
    this.detail.append(element('span', locked ? 'ĐÃ CHỐT' : 'ĐANG CHỌN', 'bb-eyebrow'), element('h2', ui.assets.tankName(tank.tankId)), portrait(ui, tank, 108, this.detailPortraits), element('p', `Cấp ${tank.level || 1} · ${(info?.intro || '').replace(/\n/g, ' · ')}`, 'bb-muted'));
    const skills = element('div', null, 'bb-skill-list');
    for (const skill of info?.skills || []) {
      if (!skill.id) continue; const row = element('details', null, 'bb-skill'), summary = element('summary');
      summary.append(assetImage(skill.icon ? ui.assets.get(skill.icon) : null, ''), element('strong', skill.name || 'Kỹ năng')); row.append(summary, element('p', skill.description || 'Chưa có mô tả cho kỹ năng này.')); skills.append(row);
    }
    this.detail.append(skills);
  }
  tick() { if (!this.disposed) setText(this.countdown, selectionSecondsLeft(this.ui.state.flow, Date.now()) == null ? '—' : `${selectionSecondsLeft(this.ui.state.flow, Date.now())}s`); }
  dispose() { if (this.disposed) return; this.disposed = true; for (const p of [this.gridPortraits, this.teamPortraits, this.detailPortraits]) disposePortraits(p); this.root.remove(); }
}

export class MatchLoadingView {
  constructor(ui) {
    this.ui = ui; this.portraits = []; this.rows = new Map(); this.root = element('section', null, 'bb-flow bb-loading'); this.root.dataset.testid = 'bb-match-loading';
    this.root.append(heading('Chuẩn bị vào trận', 'Đội hình đã chốt. Trận bắt đầu khi mọi người tải xong.', 3));
    this.banner = element('div', null, 'bb-loading-map'); this.mapImage = image(ui, ui.state.flow?.mapId); this.mapTitle = element('h2'); this.mapInfo = element('p', null, 'bb-muted'); const text = element('div'); text.append(element('span', 'BẢN ĐỒ', 'bb-eyebrow'), this.mapTitle, this.mapInfo); this.banner.append(this.mapImage, text); this.root.append(this.banner);
    this.teams = element('div', null, 'bb-loading-teams'); this.root.append(this.teams);
    const foot = element('footer', null, 'bb-loading-footer'); this.feedback = message(); this.summary = element('strong', null, 'bb-ready-summary');
    this.exit = button('Rời phòng', () => ui.run(() => ui.client.leaveRoom()), 'quiet', 'm8-leave-loading'); foot.append(this.feedback, this.summary, this.exit); this.root.append(foot); ui.content.append(this.root);
  }
  renderRoster(state) {
    disposePortraits(this.portraits); this.rows.clear(); this.teams.replaceChildren();
    const own = state.flow.roster.find(p => p.accountId === state.accountId)?.camp || 1;
    for (const camp of [own, 3 - own]) {
      const players = state.flow.roster.filter(p => p.camp === camp && !p.bot); if (!players.length) continue;
      const team = element('section', null, 'bb-loading-team'); team.dataset.camp = String(camp); team.append(element('h3', camp === own ? 'Đội bạn' : 'Đối thủ'));
      for (const p of players) {
        const card = element('article', null, 'bb-loading-player'); card.dataset.self = String(p.accountId === state.accountId); card.dataset.accountId = String(p.accountId);
        const tank = { ...p, level: p.tankLevel || 1 }, body = element('div', null, 'bb-loading-player-info');
        body.append(element('strong', p.name + (p.accountId === state.accountId ? ' · Bạn' : '')), element('span', `${this.ui.assets.tankName(p.tankId)} · Cấp ${p.tankLevel || 1}`, 'bb-muted'));
        const track = element('div', null, 'bb-progress'), fill = element('span'); track.append(fill); track.setAttribute('role', 'progressbar'); track.setAttribute('aria-label', 'Tiến độ tải của ' + p.name); track.setAttribute('aria-valuemin', '0'); track.setAttribute('aria-valuemax', '100'); body.append(track);
        const progress = element('strong', 'Đang chờ', 'bb-loading-percent'); card.append(portrait(this.ui, tank, 46, this.portraits), body, progress); team.append(card); this.rows.set(p.accountId, { card, track, fill, progress });
      }
      this.teams.append(team);
    }
  }
  update(state) {
    if (this.disposed) return;
    const flow = state.flow, signature = JSON.stringify([flow.roster, state.accountId]); if (this.signature !== signature) { this.signature = signature; this.renderRoster(state); }
    setText(this.mapTitle, battleMapName(flow.mapId)); setText(this.mapInfo, mapObjective({ mapId: flow.mapId }));
    const src = this.ui.assets.m3?.maps?.[String(flow.mapId)]?.preview?.url; if (src && this.mapImage.getAttribute('src') !== src) this.mapImage.src = src;
    let ready = 0;
    for (const [id, row] of this.rows) {
      const { loaded } = loadingProgress(flow, id), done = loaded === 100; if (done) ready++;
      row.fill.style.width = `${loaded ?? 0}%`; row.card.classList.toggle('ready', done); setText(row.progress, done ? '✓ Sẵn sàng' : loaded == null ? 'Đang chờ' : `${loaded}%`);
      if (loaded == null) row.track.removeAttribute('aria-valuenow'); else row.track.setAttribute('aria-valuenow', String(loaded));
    }
    const stage = flow.localLoad?.stage, labels = { catalog: 'Đang đọc dữ liệu trận…', assets: 'Đang tải hình ảnh và âm thanh…', interface: 'Đang chuẩn bị giao diện…', graphics: 'Đang chuẩn bị hiệu ứng…', 'waiting-server': 'Đang chờ người chơi tải xong…', ready: 'Đã sẵn sàng, đang chờ vào trận…', error: 'Không tải được trận.' };
    setText(this.feedback, state.play.error || flow.localLoad?.error || labels[stage] || 'Đang chuẩn bị trận…'); this.feedback.classList.toggle('error', !!(state.play.error || flow.localLoad?.error));
    setText(this.summary, `${ready}/${this.rows.size} sẵn sàng`); this.exit.disabled = !!state.play.busy;
  }
  dispose() { if (this.disposed) return; this.disposed = true; disposePortraits(this.portraits); this.rows.clear(); this.root.remove(); }
}
