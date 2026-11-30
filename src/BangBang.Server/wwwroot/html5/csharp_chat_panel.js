// BA-003: Lobby & Waiting Room Chat + Quick Room Invite panel.
// Strictly renders all user-supplied and server text via textContent (plain text nodes only).

export const CHAT_MAX_LENGTH = 200;
export const CHAT_COOLDOWN_MS = 2000;
export const INVITE_COOLDOWN_MS = 10000;
export const CHAT_HISTORY_LIMIT = 50;

export function normalizeChatInput(raw) {
  const cleaned = String(raw ?? '').replace(/[\u0000-\u001F\u007F]/g, ch => (ch === '\r' || ch === '\n' || ch === '\t' ? ' ' : '')).trim();
  if (!cleaned) return { ok: false, code: 'CH-01', message: '' };
  if (cleaned.length > CHAT_MAX_LENGTH) return { ok: false, code: 'CH-02', message: 'Tin nhắn tối đa 200 ký tự.' };
  return { ok: true, text: cleaned };
}

export function isChatVisibleForState(state) {
  if (!state || state.phase !== 'ready') return false;
  const playPhase = state.play?.phase;
  return playPhase === 'lobby' || playPhase === 'room';
}

export function isHostOfWaitingRoom(state) {
  if (!state || state.phase !== 'ready' || state.play?.phase !== 'room') return false;
  const room = state.multiplayer?.room || state.play?.room;
  if (!room) return false;
  const ownerId = room.owner_id ?? room.ownerId ?? room.characters?.[0]?.accountId;
  return ownerId != null && Number(ownerId) === Number(state.accountId);
}

function formatTime(ms) {
  const d = new Date(Number(ms) || Date.now());
  const hh = String(d.getHours()).padStart(2, '0');
  const mm = String(d.getMinutes()).padStart(2, '0');
  return `${hh}:${mm}`;
}

function el(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text != null) node.textContent = String(text);
  return node;
}

export class ChatPanelController {
  constructor({ host, client, getState, now = () => Date.now() }) {
    this.host = host;
    this.client = client;
    this.getState = getState;
    this.now = now;

    this.collapsed = false;
    this.activeChannel = 'lobby';
    this.lastPhase = '';
    this.lastRoomId = 0;
    this.lobbyMessages = [];
    this.roomMessages = [];
    this.unreadWhileCollapsed = 0;
    this.lastChatSentAt = 0;
    this.lastInviteSentAt = 0;
    this.busyInvite = false;
    this.busyJoinRoomId = 0;
    this.errorText = '';
    this.errorTimer = null;

    this.root = el('aside', 'bb-chat-dock');
    this.root.setAttribute('role', 'region');
    this.root.setAttribute('aria-label', 'Chat Sảnh và Phòng chờ');
    this.root.hidden = true;

    this.header = el('div', 'bb-chat-header');
    this.tabs = el('div', 'bb-chat-tabs');
    this.lobbyTab = el('button', 'bb-chat-tab active', 'Sảnh');
    this.lobbyTab.type = 'button';
    this.lobbyTab.onclick = () => this.switchChannel('lobby');

    this.roomTab = el('button', 'bb-chat-tab', 'Phòng chờ');
    this.roomTab.type = 'button';
    this.roomTab.hidden = true;
    this.roomTab.onclick = () => this.switchChannel('room');
    this.tabs.append(this.lobbyTab, this.roomTab);

    this.headerActions = el('div', 'bb-chat-header-actions');
    this.inviteBtn = el('button', 'bb-chat-invite-btn', 'Mời vào phòng');
    this.inviteBtn.type = 'button';
    this.inviteBtn.hidden = true;
    this.inviteBtn.onclick = () => this.sendInvite();

    this.toggleBtn = el('button', 'bb-chat-toggle-btn', 'Thu gọn');
    this.toggleBtn.type = 'button';
    this.toggleBtn.onclick = () => this.setCollapsed(!this.collapsed);

    this.headerActions.append(this.inviteBtn, this.toggleBtn);
    this.header.append(this.tabs, this.headerActions);

    this.body = el('div', 'bb-chat-body');
    this.list = el('div', 'bb-chat-list');
    this.list.setAttribute('role', 'log');
    this.list.setAttribute('aria-live', 'polite');

    this.errorBox = el('div', 'bb-chat-error');
    this.errorBox.setAttribute('role', 'alert');
    this.errorBox.hidden = true;

    this.form = el('form', 'bb-chat-form');
    this.input = el('input', 'bb-chat-input');
    this.input.type = 'text';
    this.input.maxLength = CHAT_MAX_LENGTH;
    this.input.placeholder = 'Nhập tin nhắn (tối đa 200 ký tự)...';
    this.input.setAttribute('aria-label', 'Nội dung tin nhắn');
    this.input.autocomplete = 'off';

    this.sendBtn = el('button', 'bb-chat-send-btn', 'Gửi');
    this.sendBtn.type = 'submit';
    this.form.append(this.input, this.sendBtn);
    this.form.onsubmit = event => {
      event.preventDefault();
      this.sendCurrentMessage();
    };

    this.body.append(this.list, this.errorBox, this.form);
    this.root.append(this.header, this.body);
    this.host?.append(this.root);
  }

  setCollapsed(next) {
    this.collapsed = !!next;
    if (!this.collapsed) this.unreadWhileCollapsed = 0;
    this.body.hidden = this.collapsed;
    this.root.classList.toggle('collapsed', this.collapsed);
    this.updateToggleLabel();
    if (!this.collapsed) this.scrollToBottom(true);
  }

  updateToggleLabel() {
    if (!this.collapsed) {
      this.toggleBtn.textContent = 'Thu gọn';
      return;
    }
    this.toggleBtn.textContent = this.unreadWhileCollapsed > 0
      ? `Mở chat (${this.unreadWhileCollapsed})`
      : 'Mở chat';
  }

  switchChannel(channel) {
    if (channel === 'room' && this.getState?.()?.play?.phase !== 'room') return;
    this.activeChannel = channel;
    this.clearError();
    this.renderMessages(true);
    this.updateChrome();
  }

  showError(message) {
    this.errorText = String(message || '');
    this.errorBox.textContent = this.errorText;
    this.errorBox.hidden = !this.errorText;
    clearTimeout(this.errorTimer);
    if (this.errorText) {
      this.errorTimer = setTimeout(() => this.clearError(), 4500);
    }
  }

  clearError() {
    clearTimeout(this.errorTimer);
    this.errorText = '';
    this.errorBox.textContent = '';
    this.errorBox.hidden = true;
  }

  sync(state) {
    const visible = isChatVisibleForState(state);
    const phase = state?.play?.phase || '';
    const roomId = Number(state?.multiplayer?.room?.room_id || state?.play?.room?.roomId || 0);

    if (!visible) {
      if (this.roomMessages.length) this.roomMessages = [];
      if (state?.phase !== 'ready') this.lobbyMessages = [];
      this.activeChannel = 'lobby';
      this.lastPhase = phase;
      this.lastRoomId = 0;
      this.root.hidden = true;
      return;
    }

    // Entered or left a waiting room -> reset room buffer and auto-select tab cleanly.
    if (phase === 'room' && (this.lastPhase !== 'room' || (roomId && roomId !== this.lastRoomId))) {
      if (roomId !== this.lastRoomId) this.roomMessages = [];
      this.activeChannel = 'room';
    } else if (phase === 'lobby' && this.lastPhase === 'room') {
      this.roomMessages = [];
      this.activeChannel = 'lobby';
    }

    this.lastPhase = phase;
    this.lastRoomId = phase === 'room' ? roomId : 0;
    this.root.hidden = false;
    this.updateChrome();
    this.renderMessages(false);
  }

  updateChrome() {
    const state = this.getState?.();
    const inRoom = state?.play?.phase === 'room';
    const isHost = isHostOfWaitingRoom(state);

    this.roomTab.hidden = !inRoom;
    if (!inRoom && this.activeChannel === 'room') this.activeChannel = 'lobby';
    this.lobbyTab.classList.toggle('active', this.activeChannel === 'lobby');
    this.roomTab.classList.toggle('active', this.activeChannel === 'room');

    this.inviteBtn.hidden = !(inRoom && isHost);
    this.inviteBtn.disabled = this.busyInvite;
    this.input.placeholder = this.activeChannel === 'room'
      ? 'Chat phòng chờ (tối đa 200 ký tự)...'
      : 'Chat sảnh (tối đa 200 ký tự)...';
    this.updateToggleLabel();
  }

  handleChatEvent(event) {
    if (!event || typeof event !== 'object') return;
    if (event.type === 'history') {
      const items = Array.isArray(event.messages) ? event.messages.slice(-CHAT_HISTORY_LIMIT) : [];
      if (event.channel === 'lobby') this.lobbyMessages = items;
      else if (event.channel === 'room') this.roomMessages = items;
      if (event.channel === this.activeChannel) this.renderMessages(true);
      return;
    }
    if (event.type === 'message' && event.message) {
      const target = event.channel === 'room' ? this.roomMessages : this.lobbyMessages;
      const shouldStick = this.isNearBottom();
      target.push(event.message);
      if (target.length > CHAT_HISTORY_LIMIT) target.splice(0, target.length - CHAT_HISTORY_LIMIT);
      if (this.collapsed && !this.root.hidden) {
        this.unreadWhileCollapsed += 1;
        this.updateToggleLabel();
      }
      if (event.channel === this.activeChannel) this.renderMessages(shouldStick);
    }
  }

  isNearBottom() {
    const gap = this.list.scrollHeight - this.list.scrollTop - this.list.clientHeight;
    return Number.isNaN(gap) || gap <= 36;
  }

  scrollToBottom(force) {
    if (force) this.list.scrollTop = this.list.scrollHeight;
  }

  renderMessages(scrollBottom) {
    const state = this.getState?.();
    const inRoom = state?.play?.phase === 'room';
    const items = this.activeChannel === 'room' ? this.roomMessages : this.lobbyMessages;
    const frag = document.createDocumentFragment();

    if (!items.length) {
      frag.append(el('div', 'bb-chat-empty', this.activeChannel === 'room'
        ? 'Chưa có tin nhắn trong phòng chờ.'
        : 'Chưa có tin nhắn ở sảnh.'));
    } else {
      for (const msg of items) {
        if (msg.kind === 'invite' && msg.invite) {
          frag.append(this.buildInviteNode(msg, state, inRoom));
        } else {
          const row = el('div', 'bb-chat-row');
          row.append(
            el('span', 'bb-chat-time', `[${formatTime(msg.created_at)}]`),
            el('strong', 'bb-chat-sender', `${msg.sender_name || 'Người chơi'}: `),
            el('span', 'bb-chat-text', msg.text || '')
          );
          frag.append(row);
        }
      }
    }

    this.list.replaceChildren(frag);
    if (scrollBottom) this.scrollToBottom(true);
  }

  buildInviteNode(msg, state, inRoom) {
    const inv = msg.invite;
    const card = el('div', 'bb-chat-invite-card');
    const title = el('div', 'bb-chat-invite-title');
    title.append(
      el('span', 'bb-chat-time', `[${formatTime(msg.created_at)}]`),
      el('strong', 'bb-chat-sender', `${msg.sender_name || 'Chủ phòng'} mời vào phòng #${inv.room_id}`)
    );
    const meta = el('div', 'bb-chat-invite-meta',
      `${inv.map_name || `Map #${inv.map_id}`} · ${inv.mode_label || ''} · ${inv.humans}/${inv.capacity} người`);
    card.append(title, meta);

    const isOwn = Number(msg.sender_account_id) === Number(state?.accountId);
    if (!inRoom && !isOwn) {
      const btn = el('button', 'bb-chat-join-btn', this.busyJoinRoomId === inv.room_id ? 'Đang vào...' : 'Vào phòng');
      btn.type = 'button';
      btn.disabled = this.busyJoinRoomId !== 0;
      btn.onclick = () => this.joinInvite(inv.room_id);
      card.append(btn);
    }
    return card;
  }

  async sendCurrentMessage() {
    const state = this.getState?.();
    if (!state || state.phase !== 'ready' || !state.stages?.gate) {
      this.showError('Kết nối chưa sẵn sàng. Vui lòng đăng nhập lại.');
      return;
    }

    const check = normalizeChatInput(this.input.value);
    if (!check.ok) {
      if (check.code === 'CH-01') {
        this.input.focus?.();
        return;
      }
      this.showError(check.message);
      return;
    }

    const nowMs = this.now();
    if (nowMs - this.lastChatSentAt < CHAT_COOLDOWN_MS) {
      this.showError('Bạn gửi tin quá nhanh. Vui lòng chờ vài giây.');
      return;
    }

    this.clearError();
    this.lastChatSentAt = nowMs;
    const text = check.text;
    const channel = this.activeChannel;
    this.input.value = '';
    try {
      await this.client.sendChatMessage(channel, text);
    } catch (error) {
      this.showError(error?.message || 'Không gửi được tin nhắn.');
    }
  }

  async sendInvite() {
    const state = this.getState?.();
    if (!state || state.phase !== 'ready' || !state.stages?.gate) {
      this.showError('Kết nối chưa sẵn sàng. Vui lòng đăng nhập lại.');
      return;
    }
    if (!isHostOfWaitingRoom(state)) {
      this.showError('Chỉ chủ phòng mới có thể gửi lời mời ra sảnh.');
      return;
    }
    const nowMs = this.now();
    if (nowMs - this.lastInviteSentAt < INVITE_COOLDOWN_MS) {
      this.showError('Vui lòng chờ 10 giây trước khi gửi lời mời tiếp theo.');
      return;
    }

    this.clearError();
    this.busyInvite = true;
    this.updateChrome();
    try {
      await this.client.sendRoomInvite();
      this.lastInviteSentAt = this.now();
    } catch (error) {
      this.showError(error?.message || 'Không gửi được lời mời phòng.');
    } finally {
      this.busyInvite = false;
      this.updateChrome();
    }
  }

  async joinInvite(roomId) {
    const state = this.getState?.();
    if (!state || state.phase !== 'ready' || !state.stages?.gate) {
      this.showError('Kết nối chưa sẵn sàng. Vui lòng đăng nhập lại.');
      return;
    }
    if (state.play?.phase !== 'lobby') return;

    this.clearError();
    this.busyJoinRoomId = Number(roomId);
    this.renderMessages(false);
    try {
      await this.client.joinRoomByInvite(Number(roomId));
    } catch (error) {
      this.showError(error?.message || 'Không thể tham gia phòng.');
    } finally {
      this.busyJoinRoomId = 0;
      this.renderMessages(false);
    }
  }

  destroy() {
    clearTimeout(this.errorTimer);
    this.root.remove();
  }
}
