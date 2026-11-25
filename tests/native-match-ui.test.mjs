// Kiểm hợp đồng hai màn native đang dùng: csharp_ui.js (chọn tank) và csharp_native_match.js (tải trận).
// Chỉ kiểm DOM/lifecycle không cần trình duyệt; không thay thế nghiệm thu hình ảnh trực tiếp.
import fs from 'node:fs/promises';
import path from 'node:path';
import vm from 'node:vm';
import assert from 'node:assert/strict';
import { pathToFileURL } from 'node:url';

const root = path.resolve(process.argv[2] || '.');

// Bộ đếm đối tượng art/animation để phát hiện rò rỉ khi đổi danh sách, lọc hoặc rời màn.
let selectionArtCreated = 0;
let selectionArtDisposed = 0;
let loadingArtCreated = 0;
let loadingArtDisposed = 0;

class FakeNode {
    constructor(tag) {
        this.tagName = tag.toUpperCase();
        this.children = [];
        this.dataset = {};
        this.style = {};
        this.attrs = {};
        this.events = {};
        this.className = '';
        this.textContent = '';
        this.value = '';
        this.scrollTop = 0;
        this.hidden = false;
        this.disabled = false;
        this.inert = false;
        this.clientWidth = 1000;
        this.clientHeight = 618;
    }

    get childNodes() {
        return this.children;
    }

    get firstChild() {
        return this.children[0] ?? null;
    }

    get isConnected() {
        return this === document.body || this === document.head || !!this.parentNode?.isConnected;
    }

    append(...nodes) {
        for (const node of nodes) {
            if (!node) continue;
            node.remove?.();
            this.children.push(node);
            node.parentNode = this;
        }
    }

    insertBefore(node, reference) {
        if (!node) return node;
        node.remove?.();
        const index = this.children.indexOf(reference);
        if (index < 0) this.children.push(node);
        else this.children.splice(index, 0, node);
        node.parentNode = this;
        return node;
    }

    replaceChildren(...nodes) {
        for (const child of this.children) child.parentNode = null;
        this.children = [];
        this.append(...nodes);
    }

    remove() {
        if (!this.parentNode) return;
        this.parentNode.children = this.parentNode.children.filter(child => child !== this);
        this.parentNode = null;
    }

    contains(target) {
        let current = target;
        while (current) {
            if (current === this) return true;
            current = current.parentNode;
        }
        return false;
    }

    closest(selector) {
        let current = this;
        while (current) {
            if (selector.startsWith('.')) {
                if (current.classList.contains(selector.slice(1))) return current;
            } else if (current.tagName === selector.toUpperCase()) {
                return current;
            }
            current = current.parentNode;
        }
        return null;
    }

    setAttribute(key, value) {
        this.attrs[key] = String(value);
    }

    getAttribute(key) {
        return this.attrs[key] ?? (key === 'src' ? this.src : null) ?? null;
    }

    removeAttribute(key) {
        delete this.attrs[key];
    }

    addEventListener(type, fn) {
        (this.events[type] ??= []).push(fn);
    }

    removeEventListener(type, fn) {
        if (!this.events[type]) return;
        this.events[type] = this.events[type].filter(handler => handler !== fn);
    }

    fire(type, event = {}) {
        const list = [...(this.events[type] || [])];
        return Promise.all(list.map(fn => fn({
            target: this,
            preventDefault() { },
            stopPropagation() { },
            ...event
        })));
    }

    focus() {
        document.activeElement = this;
    }

    get classList() {
        return {
            add: name => {
                const set = new Set(this.className.split(' ').filter(Boolean));
                set.add(name);
                this.className = [...set].join(' ');
            },
            remove: name => {
                const set = new Set(this.className.split(' ').filter(Boolean));
                set.delete(name);
                this.className = [...set].join(' ');
            },
            toggle: (name, on) => {
                const set = new Set(this.className.split(' ').filter(Boolean));
                const next = on === undefined ? !set.has(name) : !!on;
                if (next) set.add(name);
                else set.delete(name);
                this.className = [...set].join(' ');
                return next;
            },
            contains: name => this.className.split(' ').filter(Boolean).includes(name)
        };
    }

    querySelector(selector) {
        const all = this.querySelectorAll(selector);
        return all[0] ?? null;
    }

    querySelectorAll(selector) {
        const found = [];
        const match = node => {
            if (selector.startsWith('.')) {
                return node.classList.contains(selector.slice(1));
            }
            const roleMatch = /^\[role="([^"]+)"\]$/.exec(selector);
            if (roleMatch) return node.getAttribute('role') === roleMatch[1];
            const testIdMatch = /^\[data-testid="([^"]+)"\]$/.exec(selector);
            if (testIdMatch) return node.dataset.testid === testIdMatch[1];
            return node.tagName === selector.toUpperCase();
        };
        const visit = node => {
            for (const child of node.children) {
                if (match(child)) found.push(child);
                visit(child);
            }
        };
        visit(this);
        return found;
    }
}

const document = {
    hidden: false,
    activeElement: null,
    createElement: tag => new FakeNode(tag),
    createElementNS: (_ns, tag) => new FakeNode(tag),
    getElementById: () => null,
    addEventListener() { },
    removeEventListener() { }
};
document.body = new FakeNode('body');
document.head = new FakeNode('head');

class FakeResizeObserver {
    observe() { }
    disconnect() { }
}

const context = vm.createContext({
    document,
    console,
    URL,
    AbortController,
    ResizeObserver: FakeResizeObserver,
    innerWidth: 1280,
    innerHeight: 720,
    structuredClone,
    setTimeout,
    clearTimeout,
    setInterval,
    clearInterval,
    Date,
    performance,
    TextEncoder,
    TextDecoder,
    Uint8Array,
    ArrayBuffer,
    DataView,
    fetch: async () => ({ ok: false, status: 404, json: async () => ({}) })
});
context.globalThis = context;
context.window = context;

// Lưu Promise ngay khi bắt đầu nạp để tránh tạo hai bản module khác nhau khi link song song.
const moduleCache = new Map();
function loadModule(name) {
    if (moduleCache.has(name)) return moduleCache.get(name);
    const pending = (async () => {
        let source;
        for (const folder of ['src/BangBang.Server/wwwroot/html5', 'client/www/html5']) {
            try {
                source = await fs.readFile(path.join(root, folder, name), 'utf8');
                break;
            } catch (error) {
                if (error.code !== 'ENOENT') throw error;
            }
        }
        assert.notEqual(source, undefined, `Missing module: ${name}`);
        return new vm.SourceTextModule(source, {
            context,
            identifier: name,
            initializeImportMeta(meta) {
                meta.url = pathToFileURL(path.join(root, 'src/BangBang.Server/wwwroot/html5', name)).href;
            }
        });
    })();
    moduleCache.set(name, pending);
    return pending;
}

const entry = new vm.SourceTextModule(
    "export { M8UI } from './csharp_ui.js'; export { NativeMatchLoadingView, releaseMatchArt } from './csharp_native_match.js'; export { M8UIAssets } from './m8_assets.js';",
    { context, identifier: 'native-match-ui-entry.js' }
);
await entry.link((specifier, referencing) =>
    loadModule(path.posix.normalize(path.posix.join(path.posix.dirname(referencing.identifier), specifier)))
);
await entry.evaluate();

const { M8UI, NativeMatchLoadingView, releaseMatchArt, M8UIAssets } = entry.namespace;

const garage = JSON.parse(await fs.readFile(path.join(root, 'client/www/html5/m8_garage_catalog.json'), 'utf8'));
const registrySource = await fs.readFile(path.join(root, 'src/BangBang.Domain/SourceKitRegistry.cs'), 'utf8');
const all91KitIds = [...registrySource.matchAll(/new\((\d+),\s*"/g)].map(match => Number(match[1]));
assert.equal(all91KitIds.length, 91, 'SourceKitRegistry must expose 91 tanks');

function createTrackedArt(tag, className, onCreate, onDispose) {
    onCreate();
    const node = new FakeNode(tag);
    node.className = className;
    let disposed = false;
    node.dispose = () => {
        if (disposed) return;
        disposed = true;
        onDispose();
    };
    return node;
}

// Proxy asset để mọi key giao diện gốc trả ảnh hợp lệ, không cần đọc file ảnh thật.
const stubAsset = key => ({ url: `/stub/${encodeURIComponent(String(key))}.png`, width: 96, height: 48 });
const uiAssetsProxy = new Proxy({}, { get: (_target, key) => stubAsset(key) });

// Gắn bộ asset stub có đếm dispose lên M8UIAssets để chạy đúng M8UI trong csharp_ui.js.
M8UIAssets.prototype.load = async function stubLoad() {
    this.garage = garage;
    this.ui = { assets: uiAssetsProxy };
    this.m3 = { maps: { 19: { preview: { url: '/map19.jpg' } }, 7: { preview: { url: '/map7.jpg' } } } };
    this.account = { guildSkills: [] };
    this.chrome = {
        levels: {},
        vip: {},
        military: {},
        avatars: {},
        stateFrames: {
            exp: { assetKey: 'chrome.exp', nativeWidth: 100, nativeHeight: 12, frames: [{ x: 0, y: 0, width: 100, height: 12 }] },
            thew: { assetKey: 'chrome.thew', nativeWidth: 100, nativeHeight: 12, frames: [{ x: 0, y: 0, width: 100, height: 12 }] }
        }
    };
    this.loadingPresentation = { maps: { 19: { name: 'Robo', miniKey: 'loading.map19Mini' } } };
    this.flowPresentation = {};
    this.animations = new Set();
    this.menuAnimations = {
        setEnabled() { },
        release: node => node.dispose?.()
    };
    this.get = key => key ? stubAsset(key) : null;
    this.menuArt = (_asset, _alt = '', className = 'm8-art') => createTrackedArt(
        'div',
        className,
        () => { loadingArtCreated++; },
        () => { loadingArtDisposed++; }
    );
    this.preloadImages = async () => { };
    this.tankName = id => garage.tanks[id]?.name || String(id);
    this.tankExternal = tank => tank?.externalId || 0;
    this.portraitForTank = () => createTrackedArt(
        'span',
        'm8-portrait',
        () => { selectionArtCreated++; },
        () => { selectionArtDisposed++; }
    );
    this.selectionHeadForTank = () => createTrackedArt(
        'span',
        'm81-selection-head',
        () => { selectionArtCreated++; },
        () => { selectionArtDisposed++; }
    );
    this.dispose = () => { };
    return this;
};

function makeState({ withBot = false, selectedTankId = 10000077, phase = 'selecting' } = {}) {
    const tanks = all91KitIds.map(id => ({
        tankId: id,
        level: 6,
        containerType: 0,
        externalId: garage.levels?.[`${id}:6`]?.externalId || 0
    }));
    const opponent = withBot
        ? { accountId: -1, name: 'Zoro Bot', camp: 2, tankId: 10000077, tankLevel: 6, bot: true }
        : { accountId: 2, name: 'Friend', camp: 2, tankId: 10000064, tankLevel: 6, bot: false };
    return {
        phase: 'ready',
        accountId: 1,
        meta: {
            character: { name: 'Host', level: 6, exp: 0, cash: 0, silver: 0, golden: 0 },
            tanks
        },
        play: {
            phase,
            busy: false,
            error: '',
            render: { phase: 'idle', supported: true, message: '' },
            selection: { selectedTankId, sceneId: 100 },
            setup: { mode: 'pk_robo', allies: [], enemies: withBot ? [6] : [] }
        },
        flow: {
            mapId: 19,
            roomType: 2,
            lockedAccountIds: [],
            nativeLoads: {},
            localLoad: { stage: 'assets', completed: 3, total: 10, error: '' },
            selection: { deadlineAt: Date.now() + 60000, remainingSeconds: 60 },
            roster: [
                { accountId: 1, name: 'Host', camp: 1, tankId: selectedTankId, tankLevel: 6, bot: false },
                opponent
            ]
        },
        multiplayer: { queue: { active: false }, invitations: [] }
    };
}

function createHarness() {
    const host = new FakeNode('div');
    document.body.append(host);
    const calls = [];
    const client = {
        generation: 1,
        state: null,
        nativeBattleMapIds: [1, 4, 7, 9, 10, 12, 14, 17, 18, 19, 20, 21, 30, 34, 35, 36, 37, 40, 50, 70, 169, 170],
        nativeBattleTankIds: all91KitIds,
        update() { },
        selectTank: async id => calls.push(['select', id]),
        confirmTank: async () => calls.push(['confirm']),
        leaveRoom: async () => calls.push(['leave']),
        logout: async () => calls.push(['logout'])
    };
    const ui = new M8UI({ host, client, run: fn => fn() });
    return { ui, host, client, calls };
}

const wait = ms => new Promise(resolve => setTimeout(resolve, ms));

// 1. Kiểm màn chọn tank native (csharp_ui.js): đủ 91 tank, khóa theo server, tooltip, lỗi, nút rời và dọn animation.
{
    selectionArtCreated = 0;
    selectionArtDisposed = 0;
    const { ui, client, calls } = createHarness();
    await ui.ready;

    const state = makeState({ withBot: false, selectedTankId: 10000077, phase: 'selecting' });
    client.state = state;
    ui.state = state;
    await ui.navigate('selecting');
    assert.equal(ui.screen, 'selecting', `Expected selecting screen, got ${ui.screen} (status=${ui.status.textContent})`);
    ui.update(state);

    // Đủ 91 tank backend hỗ trợ và không giữ extras Guild/ngọc ở bước chọn tank C#.
    assert.equal(ui.selectionItems.length, 91, 'PvP selection must keep all 91 backend-supported tanks');
    assert.equal(ui.selectionExtras, null, 'Selection extras must be disposed in C#');
    assert.equal(ui.confirm.disabled, false);
    assert.equal(ui.selectionFeedback.textContent, '0/2 người đã chốt tank.');

    // Chọn tank gửi lệnh lên server, không tự sửa lựa chọn cục bộ.
    const targetButton = ui.selectionWindow.children.find(btn => btn.dataset.tankId !== '10000077');
    assert.ok(targetButton, 'A selectable tank tile should be rendered in the initial window');
    const targetTankId = Number(targetButton.dataset.tankId);
    await targetButton.fire('click');
    assert.deepEqual(calls, [['select', targetTankId]]);
    assert.equal(state.play.selection.selectedTankId, 10000077, 'Selection remains server-authoritative');

    // Tooltip hiển thị tên/skill khi hover và ẩn khi rời chuột.
    const tooltip = ui.content.querySelector('[role="tooltip"]');
    assert.ok(tooltip, 'Selection tank tooltip frame must exist');
    assert.equal(tooltip.hidden, true);
    await targetButton.fire('pointerenter');
    await wait(15);
    assert.equal(tooltip.hidden, false, 'Tooltip must show on pointerenter');
    assert.equal(tooltip.getAttribute('aria-label'), ui.assets.tankName(targetTankId));
    await targetButton.fire('pointerleave');
    assert.equal(tooltip.hidden, true, 'Tooltip must hide on pointerleave');

    // Khóa theo server: nút xác nhận và các ô tank bị khóa.
    state.flow.lockedAccountIds = [1];
    ui.update(state);
    assert.equal(ui.confirm.disabled, true, 'Confirm button must disable when locked by server');
    assert.ok(ui.selectionWindow.children.every(btn => btn.disabled), 'Tank tiles must disable when locked');
    assert.equal(ui.selectionFeedback.textContent, 'Đã chốt tank · Chờ server bắt đầu trận.');

    // Lỗi từ server hiển thị trên vùng phản hồi với class error.
    state.play.error = 'Không thể chốt tank lúc này.';
    ui.update(state);
    assert.equal(ui.selectionFeedback.textContent, 'Không thể chốt tank lúc này.');
    assert.equal(ui.selectionFeedback.classList.contains('error'), true);

    // Nút rời màn chọn gọi đúng leaveRoom.
    await ui.cancel.fire('click');
    assert.deepEqual(calls.at(-1), ['leave']);

    // Chuyển sang trận có bot: người chơi vẫn được chọn đủ 91 tank (kể cả Gundam 10000019) và chỉ đếm 0/1 người thật.
    state.play.error = '';
    state.flow.lockedAccountIds = [];
    state.flow.roster = [
        { accountId: 1, name: 'Host', camp: 1, tankId: 10000019, tankLevel: 6, bot: false },
        { accountId: -1, name: 'Zoro Bot', camp: 2, tankId: 10000077, tankLevel: 6, bot: true }
    ];
    state.play.selection.selectedTankId = 10000019;
    ui.update(state);
    assert.equal(ui.selectionItems.length, 91, 'Bot match keeps all 91 tanks selectable for human player');
    assert.equal(ui.confirm.disabled, false, 'Human can confirm any of the 91 tanks in a bot match');
    assert.equal(ui.selectionFeedback.textContent, '0/1 người đã chốt tank.');

    // Rời màn chọn sang sảnh phải dọn toàn bộ portrait và head animation đã tạo ở màn chọn tank.
    const createdInSelection = selectionArtCreated;
    assert.ok(createdInSelection > selectionArtDisposed, 'Selection screen must hold active portraits/heads before leaving');
    state.play.phase = 'lobby';
    await ui.navigate('lobby');
    assert.equal(selectionArtDisposed, createdInSelection, 'Leaving selection must dispose every portrait and roster head animation');

    ui.dispose();
    console.log('PASS native selection (csharp_ui.js): 91 tanks, bot filter, server lock, tooltip, error, leave and art cleanup');
}

// 2. Kiểm màn tải trận native (NativeMatchLoadingView trong csharp_native_match.js):
// hiển thị bot không có phần trăm giả, giữ phần trăm thật của người chơi, hiện lỗi, nút rời và dọn art.
{
    const { ui, client, calls } = createHarness();
    await ui.ready;

    // Đặt lại bộ đếm sau khi chrome đã dựng để đo chính xác rò rỉ riêng của màn tải trận.
    selectionArtCreated = 0;
    selectionArtDisposed = 0;
    loadingArtCreated = 0;
    loadingArtDisposed = 0;

    const state = makeState({ withBot: true, selectedTankId: 10000077, phase: 'loading' });
    client.state = state;
    ui.state = state;
    await ui.navigate('loading');
    ui.update(state);

    assert.ok(
        ui.loadingView instanceof NativeMatchLoadingView,
        `buildLoading must create NativeMatchLoadingView (screen=${ui.screen}, loaded=${ui.loaded}, view=${ui.loadingView?.constructor?.name}, status=${ui.status.textContent})`
    );
    assert.equal(ui.loadingView.root.dataset.testid, 'bb-native-match-loading');
    assert.equal(ui.loadingView.bars.size, 2, 'Both human and bot must appear in loading roster');

    // Bot hiển thị nhãn máy chủ điều khiển và tuyệt đối không có thanh/phần trăm tải mạng giả.
    const botRow = ui.loadingView.bars.get(-1);
    assert.equal(botRow.progress.hidden, true);
    assert.equal(botRow.progress.style.width, '0px');
    assert.equal(botRow.progress.getAttribute('aria-valuenow'), null);
    assert.equal(botRow.label.textContent, 'Bot · Máy chủ điều khiển');

    // Kể cả nếu có giá trị nativeLoads lạc cho bot, giao diện vẫn không vẽ phần trăm giả cho bot.
    state.flow.nativeLoads = {
        1: { loaded: 37, delay: 12 },
        [-1]: { loaded: 88, delay: 5 }
    };
    state.flow.localLoad = { stage: 'ready', completed: 10, total: 10, error: '' };
    ui.update(state);

    const humanRow = ui.loadingView.bars.get(1);
    assert.equal(humanRow.progress.getAttribute('aria-valuenow'), '37', 'Human progress comes from server S1709, not local ready');
    assert.equal(humanRow.label.textContent, '37%');
    assert.equal(humanRow.ping.textContent, '12ms');
    assert.equal(botRow.progress.hidden, true);
    assert.equal(botRow.progress.getAttribute('aria-valuenow'), null);
    assert.equal(botRow.label.textContent, 'Bot · Máy chủ điều khiển');

    // Hiện lỗi từ play.error và render error; khi scene không được renderer hỗ trợ thì không ẩn lớp ngoài.
    state.play.error = 'Mất kết nối máy chủ trận.';
    ui.update(state);
    assert.equal(ui.loadingView.status.textContent, 'Mất kết nối máy chủ trận.');
    assert.equal(ui.loadingView.status.classList.contains('m86-loading-error'), true);

    state.play.error = '';
    state.play.phase = 'scene';
    state.play.render = { phase: 'error', supported: false, message: 'Map chưa có đủ tài nguyên hiển thị.' };
    ui.update(state);
    assert.equal(ui.host.hidden, false, 'Unsupported scene must keep outside/loading surface visible');
    assert.equal(ui.loadingView.status.textContent, 'Map chưa có đủ tài nguyên hiển thị.');
    assert.equal(ui.loadingView.status.classList.contains('m86-loading-error'), true);

    // Nút Về sảnh gọi leaveRoom.
    await ui.loadingView.exit.fire('click');
    assert.deepEqual(calls.at(-1), ['leave']);

    // Dọn toàn bộ art/animation khi dispose (và dispose lần 2 an toàn, không đếm lặp).
    const loadingView = ui.loadingView;
    assert.ok(loadingArtCreated > 0 && selectionArtCreated > 0, 'Loading view must create tracked art and portraits');
    loadingView.dispose();
    loadingView.dispose();
    assert.equal(loadingArtDisposed, loadingArtCreated, 'All loading view menuArt animations must be disposed');
    assert.equal(selectionArtDisposed, selectionArtCreated, 'All loading view tank portraits must be disposed');

    // releaseMatchArt dừng tại node có dispose, không đi sâu vào con của nó.
    let parentDisposed = 0;
    let childDisposed = 0;
    const parent = new FakeNode('div');
    const child = new FakeNode('span');
    parent.dispose = () => parentDisposed++;
    child.dispose = () => childDisposed++;
    parent.append(child);
    releaseMatchArt(parent);
    assert.equal(parentDisposed, 1);
    assert.equal(childDisposed, 0);

    ui.dispose();
    console.log('PASS native loading (csharp_native_match.js): bot label without fake percent, server progress, errors, leave and art cleanup');
}

console.log('PASS all native match UI contracts (csharp_ui.js & csharp_native_match.js); no browser pixel QA');