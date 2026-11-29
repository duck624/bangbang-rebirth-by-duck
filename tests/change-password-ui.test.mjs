// DOM & unit contract tests for BA-001 Change Password UI (csharp_change_password.js).
import fs from 'node:fs/promises';
import path from 'node:path';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import { pathToFileURL } from 'node:url';

const root = path.resolve(process.argv[2] || '.');

class Node {
  constructor(tag) {
    this.tagName = tag.toUpperCase();
    this.children = [];
    this.dataset = {};
    this.style = {};
    this.attrs = {};
    this.events = {};
    this.className = '';
    this.value = '';
    this.textContent = '';
    this.type = '';
    this.hidden = false;
    this.disabled = false;
    this.inert = false;
  }
  get isConnected() { return this === document.body || this === document.head || !!this.parentNode?.isConnected; }
  append(...nodes) { for (const n of nodes) { if (!n) continue; n.remove?.(); this.children.push(n); n.parentNode = this; } }
  replaceChildren(...nodes) { for (const n of this.children) n.parentNode = null; this.children = []; this.append(...nodes); }
  remove() { if (this.parentNode) { this.parentNode.children = this.parentNode.children.filter(n => n !== this); this.parentNode = null; } }
  setAttribute(k, v) { this.attrs[k] = String(v); }
  getAttribute(k) { return this.attrs[k] ?? null; }
  removeAttribute(k) { delete this.attrs[k]; }
  addEventListener(type, fn) { (this.events[type] ??= []).push(fn); }
  removeEventListener(type, fn) { if (this.events[type]) this.events[type] = this.events[type].filter(f => f !== fn); }
  fire(type, event = {}) { return Promise.all((this.events[type] || []).map(fn => fn({ target: this, preventDefault() { }, stopPropagation() { }, ...event }))); }
  focus() { document.activeElement = this; }
  get classList() {
    return {
      toggle: (name, on) => { const s = new Set(this.className.split(' ').filter(Boolean)); if (on) s.add(name); else s.delete(name); this.className = [...s].join(' '); },
      add: (name) => { const s = new Set(this.className.split(' ').filter(Boolean)); s.add(name); this.className = [...s].join(' '); }
    };
  }
  findByTestId(id) {
    if (this.attrs['data-testid'] === id) return this;
    for (const c of this.children) { const r = c.findByTestId?.(id); if (r) return r; }
    return null;
  }
}

const windowEvents = {};
const windowObj = {
  addEventListener(type, fn) { (windowEvents[type] ??= []).push(fn); },
  removeEventListener(type, fn) { if (windowEvents[type]) windowEvents[type] = windowEvents[type].filter(f => f !== fn); },
  fire(type, event = {}) { return Promise.all((windowEvents[type] || []).map(fn => fn({ preventDefault() { }, ...event }))); }
};
const document = { createElement: tag => new Node(tag), getElementById: () => null, activeElement: null };
document.body = new Node('body');
document.head = new Node('head');

const cache = new Map();
const context = vm.createContext({ document, window: windowObj, console, URL, setTimeout, clearTimeout, Date });
async function load(name) {
  if (cache.has(name)) return cache.get(name);
  let source;
  for (const folder of ['src/BangBang.Server/wwwroot/html5', 'client/www/html5']) {
    try { source = await fs.readFile(path.join(root, folder, name), 'utf8'); break; }
    catch (e) { if (e.code !== 'ENOENT') throw e; }
  }
  assert.notEqual(source, undefined, name);
  const m = new vm.SourceTextModule(source, {
    context,
    identifier: name,
    initializeImportMeta(meta) { meta.url = pathToFileURL(path.join(root, 'src/BangBang.Server/wwwroot/html5', name)).href; }
  });
  cache.set(name, m);
  return m;
}

const entry = new vm.SourceTextModule("export * from './csharp_change_password.js';", { context, identifier: 'entry.js' });
await entry.link((s, m) => load(path.posix.normalize(path.posix.join(path.posix.dirname(m.identifier), s))));
await entry.evaluate();
const { validateChangePasswordInputs, passwordChangeBlockReason, ChangePasswordModal } = entry.namespace;

// 1. Pure validation rules (ERR-01..ERR-08, BR-03)
assert.equal(validateChangePasswordInputs('', 'NewPass123!', 'NewPass123!').code, 'missing_fields');
assert.equal(validateChangePasswordInputs('', 'NewPass123!', 'NewPass123!').field, 'current');
assert.equal(validateChangePasswordInputs('OldPass123!', '', '').code, 'missing_fields');
assert.equal(validateChangePasswordInputs('OldPass123!', '', '').field, 'new');
assert.equal(validateChangePasswordInputs('OldPass123!', 'NewPass123!', '').code, 'missing_fields');
assert.equal(validateChangePasswordInputs('OldPass123!', 'NewPass123!', '').field, 'confirm');
assert.equal(validateChangePasswordInputs('OldPass123!', 'NewPass123!', 'Different1!').code, 'password_mismatch');
assert.equal(validateChangePasswordInputs('OldPass123!', '1234567', '1234567').code, 'invalid_password_length');
assert.equal(validateChangePasswordInputs('OldPass123!', 'a'.repeat(129), 'a'.repeat(129)).code, 'invalid_password_length');
assert.equal(validateChangePasswordInputs('OldPass123!', '        ', '        ').code, 'invalid_password_characters');
assert.equal(validateChangePasswordInputs('OldPass123!', 'Abcd\n1234', 'Abcd\n1234').code, 'invalid_password_characters');
assert.equal(validateChangePasswordInputs('OldPass123!', 'Abcd\t1234', 'Abcd\t1234').code, 'invalid_password_characters');
assert.equal(validateChangePasswordInputs('OldPass123!', 'OldPass123!', 'OldPass123!').code, 'password_unchanged');
assert.equal(validateChangePasswordInputs('OldPass123!', '  123456  ', '  123456  '), null);
assert.equal(validateChangePasswordInputs('OldPass123!', 'a'.repeat(8), 'a'.repeat(8)), null);
assert.equal(validateChangePasswordInputs('OldPass123!', 'a'.repeat(128), 'a'.repeat(128)), null);
console.log('PASS validation: ERR-01..ERR-08, 8..128 bounds, control chars, whitespace-only, no trim');

// 2. Phase block matrix (room, selecting, loading, scene vs lobby)
assert.equal(passwordChangeBlockReason('lobby'), null);
assert.equal(passwordChangeBlockReason('room').code, 'in_room');
assert.equal(passwordChangeBlockReason('selecting').code, 'in_match');
assert.equal(passwordChangeBlockReason('loading').code, 'in_match');
assert.equal(passwordChangeBlockReason('scene').code, 'in_match');
console.log('PASS phase block matrix: lobby allowed; room/selecting/loading/scene blocked');

// 3. Modal UX: eye toggles, double-submit guard, 400 wrong current password keeps session & clears current input, 401 revokes session, 429/network error no retry
function createModal(submitImpl) {
  const stage = new Node('div');
  const content = new Node('div');
  stage.append(content);
  document.body.append(stage);
  const trigger = new Node('button');
  content.append(trigger);
  trigger.focus();
  const revocations = [];
  const calls = [];
  const ui = {
    stage,
    content,
    state: { play: { phase: 'lobby' } },
    client: {
      changePassword: async (c, n, cf) => { calls.push([c, n, cf]); return await submitImpl(c, n, cf); },
      revokeLocalSession: (msg) => revocations.push(msg)
    }
  };
  const modal = new ChangePasswordModal(ui, trigger);
  return { modal, calls, revocations, trigger, content };
}

// 3a. Independent eye toggles
{
  const { modal } = createModal(async () => ({ ok: true }));
  const curInput = modal.fields.current.input;
  const newInput = modal.fields.new.input;
  const curToggle = modal.fields.current.eye;
  assert.equal(curInput.type, 'password');
  assert.equal(newInput.type, 'password');
  await curToggle.fire('click');
  assert.equal(curInput.type, 'text');
  assert.equal(newInput.type, 'password');
  await curToggle.fire('click');
  assert.equal(curInput.type, 'password');
  modal.dispose(false);
  console.log('PASS modal eye toggles: independent show/hide per field');
}

// 3b. Wrong current password (400) keeps modal open, clears only current field, does NOT revoke session
{
  const { modal, revocations } = createModal(async () => ({
    ok: false, status: 400, code: 'invalid_current_password', error: 'Mật khẩu hiện tại không đúng. Vui lòng kiểm tra lại.'
  }));
  modal.fields.current.input.value = 'WrongOld1!';
  modal.fields.new.input.value = 'ValidNewPass1!';
  modal.fields.confirm.input.value = 'ValidNewPass1!';
  await modal.submit();
  assert.equal(modal.shade.isConnected, true);
  assert.equal(modal.fields.current.input.value, '');
  assert.equal(modal.fields.new.input.value, 'ValidNewPass1!');
  assert.match(modal.fields.current.err.textContent, /Mật khẩu hiện tại không đúng/);
  assert.equal(revocations.length, 0);
  modal.dispose(false);
  console.log('PASS modal 400 invalid_current_password: keeps session, clears current field, shows inline error');
}

// 3c. Double-submit lock (BR-06): second submit while in-flight is ignored
{
  let release;
  const gate = new Promise(r => { release = r; });
  const { modal, calls } = createModal(async () => { await gate; return { ok: true, status: 200 }; });
  modal.fields.current.input.value = 'OldPass123!';
  modal.fields.new.input.value = 'NewPass456!';
  modal.fields.confirm.input.value = 'NewPass456!';
  const p1 = modal.submit();
  const p2 = modal.submit();
  assert.equal(modal.submitBtn.disabled, true);
  release();
  await Promise.all([p1, p2]);
  assert.equal(calls.length, 1);
  assert.equal(modal.shade.isConnected, false);
  console.log('PASS modal double-submit lock: single API call while busy, closes cleanly on 200');
}

// 3d. 401 session expired closes modal and triggers revokeLocalSession
{
  const { modal, revocations } = createModal(async () => ({
    ok: false, status: 401, error: 'Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.'
  }));
  modal.fields.current.input.value = 'OldPass123!';
  modal.fields.new.input.value = 'NewPass456!';
  modal.fields.confirm.input.value = 'NewPass456!';
  await modal.submit();
  assert.equal(modal.shade.isConnected, false);
  assert.equal(revocations.length, 1);
  assert.match(revocations[0], /hết hạn/);
  console.log('PASS modal 401: closes modal and revokes local session');
}

// 3e. Network failure (ERR-14): no automatic retry, friendly message
{
  const { modal, calls, revocations } = createModal(async () => ({
    ok: false, status: 0, networkError: true
  }));
  modal.fields.current.input.value = 'OldPass123!';
  modal.fields.new.input.value = 'NewPass456!';
  modal.fields.confirm.input.value = 'NewPass456!';
  await modal.submit();
  assert.equal(calls.length, 1);
  assert.equal(revocations.length, 0);
  assert.match(modal.alert.textContent, /Mất kết nối/);
  modal.dispose(false);
  console.log('PASS modal ERR-14 network error: zero auto-retry, shows reconnect guidance');
}

// 3f. 429 rate limit shows Retry-After seconds
{
  const { modal } = createModal(async () => ({
    ok: false, status: 429, retryAfter: 42, error: 'Thao tác quá nhanh.'
  }));
  modal.fields.current.input.value = 'OldPass123!';
  modal.fields.new.input.value = 'NewPass456!';
  modal.fields.confirm.input.value = 'NewPass456!';
  await modal.submit();
  assert.match(modal.alert.textContent, /42 giây/);
  modal.dispose(false);
  console.log('PASS modal 429 rate limit: displays Retry-After countdown guidance');
}

console.log('ALL CHANGE-PASSWORD UI CHECKS PASSED');
