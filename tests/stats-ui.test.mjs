import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import path from 'node:path';
import vm from 'node:vm';

const root = process.cwd();
const statsPath = path.join(root, 'src', 'BangBang.Server', 'wwwroot', 'html5', 'csharp_stats_modal.js');
const uiPath = path.join(root, 'src', 'BangBang.Server', 'wwwroot', 'html5', 'csharp_ui.js');
const statsSource = await fs.readFile(statsPath, 'utf8');
const uiSource = await fs.readFile(uiPath, 'utf8');

// 1. Static XSS audit & leaderboard + tankName hook audit
assert.equal(/\b(innerHTML|outerHTML|insertAdjacentHTML)\b/.test(statsSource), false, 'csharp_stats_modal.js must never use innerHTML/outerHTML/insertAdjacentHTML');
assert.match(uiSource, /screen === 'leaderboard'/, 'csharp_ui.js must wire leaderboard screen to StatsModal');
assert.match(uiSource, /openStatsModal/, 'csharp_ui.js must expose openStatsModal');
assert.match(uiSource, /this\.assets\?\.tankName\?\.\(id\)/, 'csharp_ui.js must resolve tank names via M8UIAssets.tankName()');
const garageCatalog = JSON.parse(await fs.readFile(path.join(root, 'client', 'www', 'html5', 'm8_garage_catalog.json'), 'utf8'));
assert.equal(garageCatalog.tanks['10000077']?.name, 'Zoro', 'Tank 10000077 must resolve to Zoro in m8_garage_catalog.json');

// Minimal DOM stub
class FakeNode {
  constructor(tag) {
    this.tagName = tag.toUpperCase();
    this.className = '';
    this.children = [];
    this.attrs = {};
    this.hidden = false;
    this.disabled = false;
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
  remove() { this.removed = true; }
}

const context = vm.createContext({
  document: { createElement: tag => new FakeNode(tag) },
  Date, Number, String, Array, Object, Math
});

const realModes = await import('../client/www/html5/m810_modes.js');
const modesMod = new vm.SyntheticModule(['BATTLE_MAPS'], function () {
  this.setExport('BATTLE_MAPS', realModes.BATTLE_MAPS);
}, { context, identifier: 'm810_modes.js' });
await modesMod.evaluate();

const mod = new vm.SourceTextModule(statsSource, { context, identifier: 'csharp_stats_modal.js' });
await mod.link(specifier => {
  if (specifier === './m810_modes.js') return modesMod;
  throw new Error('Unexpected import: ' + specifier);
});
await mod.evaluate();

const { isStatsModalAllowed, formatDuration, resultLabelVi, mapDisplayName, StatsModalController } = mod.namespace;

assert.equal(mapDisplayName(17), 'Quán Ăn Vui Vẻ', 'Map 17 must match canonical Create Room catalog (Quán Ăn Vui Vẻ)');

assert.equal(formatDuration(125), '02:05');
assert.equal(resultLabelVi('win'), 'Thắng');
assert.equal(resultLabelVi('loss'), 'Thua');
assert.equal(resultLabelVi('draw'), 'Hòa');
assert.equal(isStatsModalAllowed({ phase: 'ready', play: { phase: 'lobby' } }), true);
assert.equal(isStatsModalAllowed({ phase: 'ready', play: { phase: 'selecting' } }), false);
assert.equal(isStatsModalAllowed({ phase: 'ready', play: { phase: 'scene' } }), false);

let currentState = { phase: 'ready', accountId: 101, play: { phase: 'lobby' } };
let requestedFilter = '';
const host = new FakeNode('body');
const modal = new StatsModalController({
  host,
  getState: () => currentState,
  resolveTankName: id => `Tank-${id}`,
  client: {
    getLeaderboard: async () => ({
      entries: [
        { rank: 1, account_id: 101, display_name: '<script>alert(1)</script>', wins: 3, matches: 4, win_rate: 75, kda: 4.5 }
      ],
      self: { rank: 1, account_id: 101, display_name: '<script>alert(1)</script>', wins: 3, matches: 4, win_rate: 75, kda: 4.5 }
    }),
    getMatchHistory: async (_lim, filter) => {
      requestedFilter = filter;
      return {
        matches: [
          { match_id: 'm1', room_mode: filter === 'bot' ? 'bot' : 'pvp', team_size: 1, map_id: 19, tank_id: 10000077, kills: 5, deaths: 1, assists: 2, result: 'win', duration_sec: 125, finished_at: 1700000000 }
        ]
      };
    }
  }
});

// Open on leaderboard tab -> renders XSS display_name strictly as textContent + pinned Self bar
assert.equal(modal.open('leaderboard'), true);
await new Promise(r => setTimeout(r, 0));
const table = modal.content.children[0];
const firstRow = table.children[1].children[0];
assert.equal(firstRow.children[1].textContent, '<script>alert(1)</script>');
assert.equal(firstRow.children[1].children.length, 0);
assert.match(modal.selfBar.textContent, /Hạng của bạn: #1/);

// Switch to History tab & apply Đấu Bot filter
modal.switchTab('history');
await new Promise(r => setTimeout(r, 0));
assert.equal(requestedFilter, 'all');
modal.setHistoryFilter('bot');
await new Promise(r => setTimeout(r, 0));
assert.equal(requestedFilter, 'bot');
const histRow = modal.content.children[0].children[0];
assert.equal(histRow.children[0].textContent, 'Thắng');
assert.equal(histRow.children[1].textContent, 'Đấu Bot 1v1');

// Auto-closes when entering selecting / battle
currentState = { phase: 'ready', accountId: 101, play: { phase: 'selecting' } };
modal.sync(currentState);
assert.equal(modal.isOpen, false);
assert.equal(modal.backdrop.hidden, true);

console.log('PASS BA-004 stats modal: XSS-safe textContent, 2 tabs, self rank bar, filters, auto-close in match');
console.log('ALL BA-004 STATS UI CHECKS PASSED');
