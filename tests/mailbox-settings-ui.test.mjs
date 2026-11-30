// DOM & unit contract tests for BA-002 (5 unlocked battle settings keys + Change Password in Settings Tab "Khác").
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
    this.textContent = '';
    this.hidden = false;
  }
  append(...nodes) { for (const n of nodes) { if (!n) continue; n.remove?.(); this.children.push(n); n.parentNode = this; } }
  replaceChildren(...nodes) { for (const n of this.children) n.parentNode = null; this.children = []; this.append(...nodes); }
  remove() { if (this.parentNode) { this.parentNode.children = this.parentNode.children.filter(n => n !== this); this.parentNode = null; } }
  setAttribute(k, v) { this.attrs[k] = String(v); }
  getAttribute(k) { return this.attrs[k] ?? null; }
}

const windowEvents = {};
const windowObj = {
  addEventListener(type, fn) { (windowEvents[type] ??= []).push(fn); },
  removeEventListener(type, fn) { if (windowEvents[type]) windowEvents[type] = windowEvents[type].filter(f => f !== fn); },
  fire(type, event = {}) { for (const fn of windowEvents[type] || []) fn(event); }
};
const document = { createElement: tag => new Node(tag), getElementById: () => null };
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

const entry = new vm.SourceTextModule("export * from './csharp_battle_controls.js';", { context, identifier: 'entry.js' });
await entry.link((s, m) => load(path.posix.normalize(path.posix.join(path.posix.dirname(m.identifier), s))));
await entry.evaluate();
const { SUPPORTED_SETTINGS_ACTIONS, BattleControlsOverlay } = entry.namespace;

// 1. Verify exact 9 unlocked keys (4 original + 5 new: 1001, 71, 90, 88, 67) and Q(81)/F(70) remain locked!
assert.deepEqual([...SUPPORTED_SETTINGS_ACTIONS], [82, 69, 32, 1000, 1001, 71, 90, 88, 67]);
assert.equal(SUPPORTED_SETTINGS_ACTIONS.includes(81), false, 'Skill Guild Q(81) stays locked');
assert.equal(SUPPORTED_SETTINGS_ACTIONS.includes(70), false, 'Spray F(70) stays locked');
console.log('PASS settings keys: 9 supported (R/E/Space/LMB + RMB/G/Z/X/C), Q(81) & F(70) stay locked');

// 2. BattleControlsOverlay: G opens/closes scoreboard; Z/X/C sends signal with cooldown; incoming toast displays teammate name
const host = new Node('div');
const sent = [];
const state = {
  phase: 'ready',
  play: { phase: 'scene', scene: { actors: [{ accountId: 1, hp: 1200, alive: true }] } },
  flow: { roster: [{ accountId: 1, name: 'Host', camp: 1, tankId: 10000077, bot: false }] },
  meta: { settings: { options: { keyBoardSet: [] } } }
};
const overlay = new BattleControlsOverlay({
  host,
  client: { sendBattleSignal: async kind => { sent.push(kind); } },
  getState: () => state
});

windowObj.fire('keydown', { key: 'g', code: 'KeyG', keyCode: 71, repeat: false });
assert.equal(overlay.board.hidden, false, 'G key opens tactical scoreboard');
windowObj.fire('keyup', { key: 'g', code: 'KeyG', keyCode: 71 });
assert.equal(overlay.board.hidden, true, 'Releasing G closes scoreboard cleanly');

windowObj.fire('keydown', { key: 'z', code: 'KeyZ', keyCode: 90, repeat: false });
windowObj.fire('keydown', { key: 'x', code: 'KeyX', keyCode: 88, repeat: false }); // blocked by 2.5s cooldown!
assert.deepEqual(sent, ['attack']);
overlay.onIncomingSignal({ kind: 'rally', sender_name: 'Ally1' });
assert.equal(overlay.toast.hidden, false);
assert.match(overlay.toast.textContent, /Ally1.*TẬP HỢP/);
overlay.dispose();
console.log('PASS battle overlay: G scoreboard hold/release, Z/X/C cooldown, incoming teammate toast');

// 3. Verify csharp_ui.js allows mailbox, removes lobby standalone password button, and mounts password button in Tab "Khác"
const uiJs = await fs.readFile(path.join(root, 'src/BangBang.Server/wwwroot/html5/csharp_ui.js'), 'utf8');
assert.ok(uiJs.includes("'mailbox'"), 'csharp_ui.js enables mailbox screen');
assert.equal(uiJs.includes('bb-lobby-pw-btn'), false, 'standalone lobby change-password button removed per BA-002');
assert.ok(uiJs.includes("ctrl.tab === 'other'"), 'change-password button placed in Settings Tab Khác');
console.log('PASS csharp_ui.js: mailbox enabled, lobby art clean, change-password inside Settings Tab Khác');
console.log('ALL MAILBOX & SETTINGS UI CHECKS PASSED');
