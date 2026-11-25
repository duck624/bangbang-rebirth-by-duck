// DOM contract tests for the actual UI classes; no browser pixel claim.
import fs from 'node:fs/promises';
import path from 'node:path';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import { pathToFileURL } from 'node:url';
const root = path.resolve(process.argv[2] || '.'); let made = 0, released = 0;
class Node {
  constructor(tag) { this.tagName = tag.toUpperCase(); this.children = []; this.dataset = {}; this.style = {}; this.attrs = {}; this.events = {}; this.className = ''; this.value = ''; this.scrollTop = 0; this.hidden = false; this.disabled = false; this.inert = false; }
  get isConnected() { return this === document.body || this === document.head || !!this.parentNode?.isConnected; }
  append(...nodes) { for (const n of nodes) { n.remove?.(); this.children.push(n); n.parentNode = this; } }
  replaceChildren(...nodes) { for (const n of this.children) n.parentNode = null; this.children = []; this.append(...nodes); }
  remove() { if (this.parentNode) { this.parentNode.children = this.parentNode.children.filter(n => n !== this); this.parentNode = null; } }
  setAttribute(k, v) { this.attrs[k] = String(v); }
  getAttribute(k) { return this.attrs[k] ?? (k === 'src' ? this.src : null) ?? null; }
  removeAttribute(k) { delete this.attrs[k]; }
  addEventListener(type, fn) { (this.events[type] ??= []).push(fn); }
  fire(type, event = {}) { return Promise.all((this.events[type] || []).map(fn => fn({ target: this, preventDefault() { }, stopPropagation() { }, ...event }))); }
  focus() { document.activeElement = this; }
  get classList() { return { toggle: (name, on) => { const set = new Set(this.className.split(' ').filter(Boolean)); if (on) set.add(name); else set.delete(name); this.className = [...set].join(' '); }, add: (name) => { this.className += ' ' + name; } }; }
  querySelectorAll() { const all = []; const visit = n => { if (['BUTTON', 'INPUT', 'SELECT', 'SUMMARY'].includes(n.tagName) && !n.disabled) all.push(n); for (const c of n.children) visit(c); }; visit(this); return all; }
}
const document = { createElement: tag => new Node(tag), getElementById: () => null, activeElement: null }; document.body = new Node('body'); document.head = new Node('head');
const cache = new Map(), context = vm.createContext({ document, console, URL, structuredClone, setTimeout, clearTimeout, Date, performance, TextEncoder, TextDecoder, Uint8Array, ArrayBuffer, DataView });
async function load(name) {
  if (cache.has(name)) return cache.get(name); let source;
  for (const folder of ['src/BangBang.Server/wwwroot/html5', 'client/www/html5']) try { source = await fs.readFile(path.join(root, folder, name), 'utf8'); break; } catch (e) { if (e.code !== 'ENOENT') throw e; }
  assert.notEqual(source, undefined, name); const m = new vm.SourceTextModule(source, { context, identifier: name, initializeImportMeta(meta) { meta.url = pathToFileURL(path.join(root, 'src/BangBang.Server/wwwroot/html5', name)).href; } }); cache.set(name, m); return m;
}
const entry = new vm.SourceTextModule("export * from './csharp_pre_match.js'; export * from './csharp_pre_match_model.js';", { context, identifier: 'entry.js' });
await entry.link((s, m) => load(path.posix.normalize(path.posix.join(path.posix.dirname(m.identifier), s)))); await entry.evaluate();
const api = entry.namespace;
const ids = [1, 4, 7, 9, 10, 12, 14, 17, 18, 19, 20, 21, 30, 34, 35, 36, 37, 40, 50, 70, 169, 170, 101];
assert.equal(api.roomMaps(ids).length, 22); assert.equal(api.roomMaps(ids, 'Chiếm cứ điểm').length, 5); assert.equal(api.roomMaps(ids, 'Tất cả', 'dien chop')[0].mapId, 21); assert.equal(api.roomMaps([]).length, 0);
assert.equal(api.selectedMap(ids, 'test').mapId, 19); assert.equal(api.selectedMap(ids, 'death_mine').mapId, 30);
assert.deepEqual(Array.from(api.roomSetup({}, { mapId: 19, mode: 'pk_robo' }, 10000064).enemy_tank_ids), [10000064]); assert.deepEqual(Array.from(api.roomSetup({}, { mapId: 70, mode: 'escort_bomb' }, 10000064).enemy_tank_ids), [10000064]); assert.deepEqual(Array.from(api.roomSetup({}, { mapId: 101, mode: 'test_desert' }, 10000064).enemy_tank_ids), []); assert.deepEqual(Array.from(api.roomSetup({}, { mapId: 19, mode: 'pk_robo' }, 10000064).enemies), [6]);
assert.deepEqual(Array.from(api.roomSetup({}, { mapId: 19, mode: 'pk_robo' }, -5).allies), [6, 6, 6, 6]); assert.deepEqual(Array.from(api.roomSetup({}, { mapId: 19, mode: 'pk_robo' }, -5).enemies), [6, 6, 6, 6, 6]);
assert.deepEqual(Array.from(api.roomSetup({}, { mapId: 19, mode: 'pk_robo' }, -2, 'easy').allies), [6]); assert.deepEqual(Array.from(api.roomSetup({}, { mapId: 19, mode: 'pk_robo' }, -2, 'easy').enemies), [6, 6]); assert.equal(api.roomSetup({}, { mapId: 19, mode: 'pk_robo' }, -2, 'easy').bot_difficulty, 'easy');
assert.deepEqual(Array.from(api.roomSetup({}, { mapId: 19, mode: 'pk_robo' }, -3, 'hard').allies), [6, 6]); assert.deepEqual(Array.from(api.roomSetup({}, { mapId: 19, mode: 'pk_robo' }, -3, 'hard').enemies), [6, 6, 6]); assert.equal(api.roomSetup({}, { mapId: 19, mode: 'pk_robo' }, -3, 'hard').bot_difficulty, 'hard');
assert.deepEqual({ ...api.readyCount({ roster: [{ accountId: 1 }, { accountId: -1, bot: true }], lockedAccountIds: [1] }) }, { total: 1, ready: 1 });
console.log('PASS map model:22supported maps, no practice alias/unsupported fallback, accent-insensitive search and groups');
const garage = JSON.parse(await fs.readFile(path.join(root, 'client/www/html5/m8_garage_catalog.json'), 'utf8'));
const registry = await fs.readFile(path.join(root, 'src/BangBang.Domain/SourceKitRegistry.cs'), 'utf8'); const kits = [...registry.matchAll(/new\((\d+),\s*"/g)].map(m => Number(m[1])); assert.equal(kits.length, 91);
function makeUI() {
  const host = new Node('main'); document.body.append(host); const focus = new Node('button'); host.append(focus); focus.focus();
  const selected = 10000077, tanks = kits.map(id => ({ tankId: id, level: 6, containerType: 0, externalId: garage.levels?.[`${id}:6`]?.externalId || 0 }));
  const state = {
    phase: 'ready', accountId: 1, meta: { tanks }, play: { phase: 'lobby', busy: false, error: '', setup: { mode: 'pk_robo', allies: [5], enemies: [6], quanvu_execute_hint: true }, selection: { selectedTankId: selected } },
    flow: { mapId: 19, lockedAccountIds: [], nativeLoads: {}, selection: { deadlineAt: Date.now() + 60000, remainingSeconds: 60 }, roster: [{ accountId: 1, name: 'Host', camp: 1, tankId: selected, tankLevel: 6 }, { accountId: 2, name: 'Friend', camp: 2, tankId: 10000064, tankLevel: 6 }] }, multiplayer: { queue: { active: false } }
  };
  const calls = []; const ui = {
    state, content: host, screenToken: 1, run: fn => fn(), client: { generation: 1, nativeBattleMapIds: ids, nativeBattleTankIds: kits, saveBotSetup: async value => { calls.push(['save', value]); return value; }, createRoom: async () => calls.push(['create']), selectTank: async id => calls.push(['select', id]), confirmTank: async () => calls.push(['confirm']), leaveRoom: async () => calls.push(['leave']) },
    assets: {
      garage, m3: { maps: { 19: { preview: { url: '/map.jpg' } } } }, account: { guildSkills: [] }, loadingPresentation: {}, flowPresentation: {}, preloadImages: async () => { }, tankName: id => garage.tanks[id]?.name || String(id), tankExternal: t => t.externalId, get: key => garage.assets?.[key],
      portraitForTank: () => { made++; const n = new Node('span'); n.className = 'm8-portrait'; let done = false; n.dispose = () => { if (!done) { done = true; released++; } }; return n; }
    }
  };
  return { ui, calls, focus };
}
{
  const { ui, calls, focus } = makeUI(), view = new api.CreateRoomView(ui); ui.createRoomView = view;
  assert.equal(view.mapButtons.length, 22); assert.equal(focus.inert, true); let resolve;
  ui.client.saveBotSetup = value => { calls.push(['save', value]); return new Promise(done => resolve = done); };
  const pending = view.submit(); view.submit(); assert.equal(calls.length, 1); assert.equal(view.confirm.disabled, true); view.close(); assert.equal(view.disposed, undefined);
  assert.equal(calls[0][1].allies.length, 0); assert.equal(calls[0][1].enemies.length, 0); assert.equal(calls[0][1].enemy_tank_ids.length, 0); assert.equal(calls[0][1].quanvu_execute_hint, true);
  resolve({}); await pending; assert.equal(calls.filter(c => c[0] === 'create').length, 1); view.dispose(true); assert.equal(focus.inert, false); assert.equal(document.activeElement, focus);
  console.log('PASS room form: canonical setup, zero bots, preserved preference, double-submit guard, busy Escape and focus restore');
}
{
  const { ui, calls } = makeUI(), view = new api.CreateRoomView(ui); view.botSelect.value = '10000077'; await view.botSelect.fire('change'); await view.submit();
  assert.deepEqual(Array.from(calls[0][1].enemies), [6]); assert.deepEqual(Array.from(calls[0][1].enemy_tank_ids), [10000077]); assert.deepEqual(Array.from(calls[0][1].ally_tank_ids), []); assert.equal(calls.filter(c => c[0] === 'create').length, 1); view.dispose();
  console.log('PASS explicit Robo bot opt-in: fixed Zoro level6 without changing human-only default');
}
{
  const { ui, calls } = makeUI(), view = new api.CreateRoomView(ui); let resolve; ui.client.saveBotSetup = () => new Promise(done => resolve = done);
  const pending = view.submit(); ui.client.generation++; resolve({}); await pending; assert.equal(calls.length, 0); view.dispose();
  console.log('PASS stale room acknowledgement cannot create a room after connection generation changes');
}
{
  const { ui, calls } = makeUI(); ui.state.play.phase = 'selecting'; const view = new api.TankSelectionView(ui); view.update(ui.state); assert.equal(view.tankButtons.length, 91); assert.equal(view.countdown.textContent, '60s');
  const b = view.tankButtons.find(b => b.dataset.tankId === '10000064'); await b.fire('click'); assert.deepEqual(calls, [['select', 10000064]]); assert.equal(ui.state.play.selection.selectedTankId, 10000077, 'choice remains authoritative');
  ui.state.flow.lockedAccountIds = [1]; view.update(ui.state); assert.equal(view.confirm.disabled, true); assert.ok(view.tankButtons.every(b => b.disabled));
  view.search.value = 'no-such-tank'; view.renderGrid(); assert.equal(view.tankButtons.length, 0); view.dispose();
  console.log('PASS selection:91real tanks, authoritative selection, locked controls, empty search and portrait disposal');
}
{
  const { ui } = makeUI(); ui.state.play.phase = 'loading'; ui.state.flow.roster.push({ accountId: -1, name: 'Bot', camp: 2, tankId: 10000077, tankLevel: 6, bot: true }); const view = new api.MatchLoadingView(ui); view.update(ui.state); assert.equal(view.rows.size, 2);
  assert.equal(view.rows.get(1).track.getAttribute('aria-valuenow'), null); assert.equal(view.rows.get(2).track.getAttribute('aria-valuenow'), null);
  ui.state.flow.localLoad = { stage: 'ready' }; ui.state.flow.nativeLoads = { 1: { loaded: 100, delay: 8 }, 2: { loaded: 37, delay: 12 } }; view.update(ui.state);
  assert.equal(view.rows.get(2).track.getAttribute('aria-valuenow'), '37'); assert.equal(view.summary.textContent, '1/2 sẵn sàng');
  ui.state.play.error = 'Connection error'; view.update(ui.state); assert.equal(view.feedback.textContent, 'Connection error'); view.dispose();
  console.log('PASS loading: unknown progress stays unknown, source37percent retained, local ready does not mark friend ready, error and exit remain visible');
}
assert.equal(made, released, 'all portraits disposed'); console.log('PASS all pre-match UI lifecycle contracts; no browser pixel QA');
