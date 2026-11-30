import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import path from 'node:path';
import vm from 'node:vm';

const root = process.cwd();
const chatPanelPath = path.join(root, 'src', 'BangBang.Server', 'wwwroot', 'html5', 'csharp_chat_panel.js');
const chatSource = await fs.readFile(chatPanelPath, 'utf8');

// 1. Static XSS audit: ZERO innerHTML / outerHTML / insertAdjacentHTML in csharp_chat_panel.js
assert.equal(/\b(innerHTML|outerHTML|insertAdjacentHTML)\b/.test(chatSource), false, 'csharp_chat_panel.js must never use innerHTML/outerHTML/insertAdjacentHTML');

// Minimal DOM stub
class FakeNode {
  constructor(tag) {
    this.tagName = tag.toUpperCase();
    this.className = '';
    this.children = [];
    this.attrs = {};
    this.hidden = false;
    this.disabled = false;
    this.value = '';
    this.scrollTop = 0;
    this.scrollHeight = 100;
    this.clientHeight = 100;
    this._text = '';
    this.classList = {
      _set: new Set(),
      toggle(name, force) {
        if (force === undefined) { if (this._set.has(name)) this._set.delete(name); else this._set.add(name); }
        else if (force) this._set.add(name); else this._set.delete(name);
      },
      contains(name) { return this._set.has(name); }
    };
  }
  get textContent() { return this._text; }
  set textContent(v) { this._text = String(v ?? ''); }
  setAttribute(k, v) { this.attrs[k] = String(v); }
  append(...nodes) { for (const n of nodes) this.children.push(n); }
  replaceChildren(...nodes) { this.children = []; this.append(...nodes); }
  focus() { this.focused = true; }
  remove() { this.removed = true; }
}

const documentStub = {
  createElement: tag => new FakeNode(tag),
  createDocumentFragment: () => new FakeNode('fragment')
};

const context = vm.createContext({
  document: documentStub,
  Date,
  setTimeout,
  clearTimeout,
  Number,
  String,
  Array,
  Object
});

const mod = new vm.SourceTextModule(chatSource, { context, identifier: 'csharp_chat_panel.js' });
await mod.link(() => { throw new Error('Unexpected import'); });
await mod.evaluate();

const {
  CHAT_MAX_LENGTH,
  normalizeChatInput,
  isChatVisibleForState,
  isHostOfWaitingRoom,
  ChatPanelController
} = mod.namespace;

// 2. Normalization & validation rules (CH-01, CH-02, control chars)
assert.equal(CHAT_MAX_LENGTH, 200);
assert.equal(normalizeChatInput('   \r\n\t  ').code, 'CH-01');
assert.equal(normalizeChatInput('x'.repeat(201)).code, 'CH-02');
assert.equal(normalizeChatInput('x'.repeat(200)).ok, true);
assert.equal(normalizeChatInput('hello\r\nworld\u0000').text, 'hello  world');
console.log('PASS chat validation: CH-01 empty, CH-02 >200 chars, control chars stripped');

// 3. Visibility matrix (lobby/room visible; idle/selecting/loading/scene hidden)
assert.equal(isChatVisibleForState({ phase: 'idle', play: { phase: 'lobby' } }), false);
assert.equal(isChatVisibleForState({ phase: 'ready', play: { phase: 'lobby' } }), true);
assert.equal(isChatVisibleForState({ phase: 'ready', play: { phase: 'room' } }), true);
assert.equal(isChatVisibleForState({ phase: 'ready', play: { phase: 'selecting' } }), false);
assert.equal(isChatVisibleForState({ phase: 'ready', play: { phase: 'loading' } }), false);
assert.equal(isChatVisibleForState({ phase: 'ready', play: { phase: 'scene' } }), false);
assert.equal(isHostOfWaitingRoom({ phase: 'ready', accountId: 10, play: { phase: 'room' }, multiplayer: { room: { owner_id: 10 } } }), true);
assert.equal(isHostOfWaitingRoom({ phase: 'ready', accountId: 11, play: { phase: 'room' }, multiplayer: { room: { owner_id: 10 } } }), false);
console.log('PASS visibility & host matrix: hidden in login/selecting/loading/scene; invite button host-only');

// 4. Controller DOM behavior, XSS plain-text rendering, cooldowns, invite join
let fakeNow = 50_000;
const sent = [];
let joinedRoomId = 0;
let currentState = {
  phase: 'ready',
  accountId: 10,
  stages: { gate: true },
  play: { phase: 'lobby' },
  multiplayer: { room: null }
};
const host = new FakeNode('body');
const ctrl = new ChatPanelController({
  host,
  getState: () => currentState,
  now: () => fakeNow,
  client: {
    sendChatMessage: async (channel, text) => { sent.push({ channel, text }); },
    sendRoomInvite: async () => { sent.push({ invite: true }); },
    joinRoomByInvite: async roomId => { joinedRoomId = roomId; }
  }
});

ctrl.sync(currentState);
assert.equal(ctrl.root.hidden, false);
assert.equal(ctrl.inviteBtn.hidden, true);

// XSS message rendered as literal text node (no img/script elements created)
ctrl.handleChatEvent({
  type: 'message',
  channel: 'lobby',
  message: {
    id: 'm1',
    channel: 'lobby',
    kind: 'text',
    sender_account_id: 20,
    sender_name: '<script>x</script>',
    text: '<img src=x onerror=alert(1)>',
    created_at: fakeNow
  }
});
const renderedFrag = ctrl.list.children[0];
const row = renderedFrag.children[0];
assert.equal(row.children.some(c => c.tagName === 'IMG' || c.tagName === 'SCRIPT'), false);
assert.equal(row.children[2].textContent, '<img src=x onerror=alert(1)>');

// Invite card in lobby shows "Vào phòng" button for non-host viewer and triggers joinRoomByInvite
ctrl.handleChatEvent({
  type: 'message',
  channel: 'lobby',
  message: {
    id: 'inv1',
    channel: 'lobby',
    kind: 'invite',
    sender_account_id: 20,
    sender_name: 'Chu Phong',
    text: 'invite',
    created_at: fakeNow,
    invite: { room_id: 123456, map_id: 19, map_name: 'Robo', mode_label: '5v5 Bot · Khó', humans: 1, capacity: 5 }
  }
});
const inviteCard = ctrl.list.children[0].children[1];
const joinBtn = inviteCard.children.find(c => c.className === 'bb-chat-join-btn');
assert.ok(joinBtn, 'Lobby viewer must see Vào phòng button on invite card');
await joinBtn.onclick();
assert.equal(joinedRoomId, 123456);

// Cooldown CH-03 in UI
ctrl.input.value = 'Xin chào';
await ctrl.sendCurrentMessage();
assert.equal(sent.length, 1);
ctrl.input.value = 'Gửi liền';
await ctrl.sendCurrentMessage();
assert.equal(sent.length, 1, '2s client cooldown blocks immediate second send');
assert.match(ctrl.errorBox.textContent, /quá nhanh/i);

// Enter room as Host -> room tab active, invite button visible, 10s invite cooldown enforced
currentState = {
  phase: 'ready',
  accountId: 10,
  stages: { gate: true },
  play: { phase: 'room' },
  multiplayer: { room: { room_id: 654321, owner_id: 10 } }
};
ctrl.sync(currentState);
assert.equal(ctrl.activeChannel, 'room');
assert.equal(ctrl.inviteBtn.hidden, false);
await ctrl.sendInvite();
assert.equal(sent.some(x => x.invite), true);
await ctrl.sendInvite();
assert.match(ctrl.errorBox.textContent, /10 giây/i);

// Entering selecting hides panel and clears room messages
currentState = { ...currentState, play: { phase: 'selecting' } };
ctrl.sync(currentState);
assert.equal(ctrl.root.hidden, true);
assert.equal(ctrl.roomMessages.length, 0);

console.log('PASS chat panel DOM: XSS-safe textContent, invite card join, cooldowns, room cleanup');

// 5. Real binary wire-protocol test using actual client/www/html5/protocol_m8.js + sixcube.js
const { encodeFrame, SixcubeStream } = await import('../client/www/html5/sixcube.js');
const { Reader, Writer } = await import('../client/www/html5/protocol.js');
const { decodePacket } = await import('../client/www/html5/protocol_m8.js');

const reqBytes = encodeFrame(60006, new Writer().string(JSON.stringify({ v: 1, action: 'chat_send', request_id: 'w1', channel: 'lobby', text: 'Xin chào B!' })).finish());
assert.ok(reqBytes instanceof Uint8Array && reqBytes.byteLength > 8, '60006 chat frame must encode cleanly');

const pushPayload = { type: 'message', channel: 'lobby', message: { id: 'm1', channel: 'lobby', kind: 'text', sender_account_id: 1, sender_name: 'A', text: 'Xin chào B!', created_at: 12345 } };
const pushBytes = encodeFrame(60010, new Writer().string(JSON.stringify(pushPayload)).finish());
const replyPayload = { type: 'reply', v: 1, request_id: 'w1', action: 'chat_send', ok: true, error: null };
const replyBytes = encodeFrame(60010, new Writer().string(JSON.stringify(replyPayload)).finish());

const decodedFrames = [];
const stream = new SixcubeStream(frame => decodedFrames.push(decodePacket(frame)), () => {});
stream.push(new Uint8Array([0, 0]));
stream.push(pushBytes);
stream.push(replyBytes);

assert.equal(decodedFrames.length, 2, 'SixcubeStream + real decodePacket must decode both 60010 frames without throwing');
assert.equal(decodedFrames[0].msgId, 60010);
assert.ok(decodedFrames[0].raw instanceof Uint8Array, 'real decodePacket places 60010 payload in packet.raw');
const parsedPush = JSON.parse(new Reader(decodedFrames[0].raw, 60010).string());
assert.equal(parsedPush.type, 'message');
assert.equal(parsedPush.message.text, 'Xin chào B!');

const parsedReply = JSON.parse(new Reader(decodedFrames[1].raw, 60010).string());
assert.equal(parsedReply.type, 'reply');
assert.equal(parsedReply.request_id, 'w1');
assert.equal(parsedReply.ok, true);

console.log('PASS real wire decoder: 60006 encode + SixcubeStream/decodePacket 60010 raw Reader decode');
console.log('ALL BA-003 CHAT & INVITE UI CHECKS PASSED');
