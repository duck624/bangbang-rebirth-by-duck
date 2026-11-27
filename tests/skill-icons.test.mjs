import assert from 'node:assert/strict';
import fs from 'node:fs/promises';
import path from 'node:path';
import vm from 'node:vm';
import {createHash, webcrypto} from 'node:crypto';
import {pathToFileURL} from 'node:url';

const root = path.resolve(process.argv[2] || '.');
const web = path.join(root, 'client/www/html5');
const overrides = path.join(root, 'src/BangBang.Server/wwwroot/html5');
const context = vm.createContext({console, crypto: webcrypto, TextDecoder, TextEncoder,
  URL, AbortController, structuredClone, performance, DOMException, setTimeout, clearTimeout,
  fetch: async input => {
    const url = String(input);
    let file = url.startsWith('/') ? path.join(root, 'client/www', url) : path.resolve(web, url);
    if (!url.startsWith('/')) {
      const override = path.resolve(overrides, url);
      try { await fs.access(override); file = override; } catch {}
    }
    const bytes = await fs.readFile(file);
    return {ok: true, arrayBuffer: async () => bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.byteLength),
      json: async () => JSON.parse(bytes)};
  }});
const modules = new Map();
async function moduleAt(file) {
  file = path.resolve(file);
  if (!modules.has(file)) modules.set(file, new vm.SourceTextModule(await fs.readFile(file, 'utf8'),
    {context, identifier: file, initializeImportMeta(meta) { meta.url = pathToFileURL(file).href; }}));
  return modules.get(file);
}
const linker = (specifier, parent) => moduleAt(path.resolve(path.dirname(parent.identifier), specifier));
async function evaluated(file) {
  const mod = await moduleAt(file);
  if (mod.status === 'unlinked') await mod.link(linker);
  if (mod.status !== 'evaluated') await mod.evaluate();
  return mod.namespace;
}
const {M7Assets} = await evaluated(path.join(web, 'm7_assets.js'));
const {roboHudAsset, roboHudSkills} = await evaluated(path.join(web, 'm7_robo_hud.js'));
const {applyCombatPacket, createCombatState} = await evaluated(path.join(web, 'combat_state.js'));
const {applySourceSkillIcons, installSourceSkillIconLoader} = await evaluated(path.join(overrides, 'csharp_skill_icons.js'));
const audit = JSON.parse(await fs.readFile(path.join(root, 'docs/skill-icon-audit.json'), 'utf8'));
const manifest = JSON.parse(await fs.readFile(path.join(overrides, 'csharp_skill_icons.json'), 'utf8'));

const store = new M7Assets();
const hud = await store.loadRoboCatalog(); // Actual source merge pipeline, not a simplified test catalog.
const before = structuredClone(hud.skills);
const unresolvedBefore = Object.values(before).filter(row => row.asset?.width > 2
  && roboHudAsset(hud, row.logical)?.url !== row.asset.url).length;
assert.equal(unresolvedBefore, 63, 'reproduces descriptor-to-logical-path regression in source HUD');
assert.equal(before['368320'].asset.width, 50);
assert.equal(roboHudAsset(hud, before['368320'].logical), null, 'Sasuke recast art exists but cannot be resolved');
assert.equal(roboHudAsset(hud, before['623301'].logical), null, 'Ghost Rider skin Space art exists but cannot be resolved');

applySourceSkillIcons(hud, manifest);
const checkedFiles = new Map();
for (const [id, row] of Object.entries(hud.skills)) {
  const {logical: oldLogical, szIconPath1: oldIcon, asset: oldAsset, ...oldFields} = before[id];
  const {logical, szIconPath1, asset, ...newFields} = row;
  assert.deepEqual(JSON.parse(JSON.stringify(newFields)), JSON.parse(JSON.stringify(oldFields)),
    `icon repair must not alter native skill fields ${id}`);
  if (!(asset?.width > 2)) continue; // Internal projectiles/unused source rows deliberately remain blank.
  assert.equal(roboHudAsset(hud, logical)?.url, asset.url, `HUD resolves current descriptor ${id}`);
  if (!checkedFiles.has(asset.url)) {
    const data = await fs.readFile(path.join(root, 'client/www', asset.url));
    assert.equal(data.length, asset.bytes, `icon size ${id}`);
    assert.equal(createHash('sha256').update(data).digest('hex'), asset.sha256, `icon SHA ${id}`);
    checkedFiles.set(asset.url, asset);
  }
}
const stable = JSON.stringify(hud.skills);
applySourceSkillIcons(hud, manifest);
assert.equal(JSON.stringify(hud.skills), stable, 'repeated loading is idempotent');
const noChange = structuredClone(hud);
assert.throws(() => applySourceSkillIcons(noChange, {schemaVersion: 1, aliases: {
  '368410': {fromSkillId: 368401, tankId: 10000093, slot: 10},
  '999999': {fromSkillId: 368401, tankId: 10000093, slot: 10}
}}), /Thiếu bản ghi/);
assert.equal(JSON.stringify(noChange.skills), stable, 'invalid mappings do not publish a partial repair');

const catalog = {skills: {}, modePresentation: {}};
assert.equal(new Set(audit.families.map(row => row.tankId)).size, 91);
assert.equal(audit.readySkinCount, 323);
for (const family of audit.families) {
  const source = await fs.readFile(path.join(root, family.source));
  assert.equal(createHash('sha256').update(source).digest('hex'), family.sourceSha256,
    `re-audit Status branches after source changes: ${family.name}`);
}
for (const item of audit.cases) {
  // Exercise the real S1572/S1579 reducers and real HUD selector for every audited
  // branch. Never substitute the skillId with the icon's donor template.
  const state = createCombatState({sceneId: 1, mapId: 19, characters: []}, 10001, 1000);
  state.selfObjectId = 1;
  state.actors['1'] = {objectId: 1, accountId: 10001, tankId: item.tankId};
  const skill = {skillId: item.skillId, slot: item.slot, count: 2, endTime: '5000', nextChargeTime: '6000'};
  applyCombatPacket(state, {type: 'skillCooldown', ownerId: 1, skill}, 1000);
  applyCombatPacket(state, {type: 'skillChanged', ownerId: 1, skill}, 1001);
  const row = roboHudSkills(state, catalog, hud, 1001, () => ({ready: false, reason: 'cooldown'}))
    .find(row => row.slot === item.slot);
  assert.ok(row?.icon?.width > 2 && row.icon.height > 2, `visible icon tank${item.tankId}/skin${item.externalId}/skill${item.skillId}`);
  assert.equal(row.skill.skillId, item.skillId);
  assert.equal(row.skill.endTime, '5000');
  assert.equal(row.skill.count, 2);
  assert.equal(row.availability.ready, false, 'icon repair never enables an unavailable skill');
}

// Run installed hooks against real source battle and menu loader methods.
const {M8UIAssets} = await evaluated(path.join(web, 'm8_assets.js'));
installSourceSkillIconLoader(M7Assets, M8UIAssets);
const hook = M7Assets.prototype.loadRoboCatalog;
installSourceSkillIconLoader(M7Assets, M8UIAssets);
assert.equal(M7Assets.prototype.loadRoboCatalog, hook, 'installing twice does not nest loaders');
const battle = new M7Assets();
const repaired = await battle.loadRoboCatalog();
const resourcesAfterRepair = repaired.resources;
assert.equal(await battle.loadRoboCatalog(), repaired);
assert.equal(repaired.resources, resourcesAfterRepair, 'cached packet preparation does not rebuild resources');
assert.equal(roboHudAsset(repaired, repaired.skills['368320'].logical).width, 50);
const menus = {resources: new Map(), preloadImages: async () => {}};
await M8UIAssets.prototype.load.call(menus);
assert.ok(menus.hud.skills['368410'].asset.width > 2);
assert.equal(roboHudAsset(menus.hud, menus.hud.skills['623301'].logical)?.url,
  menus.hud.skills['623301'].asset.url, 'menu copy of HUD keeps the same icon repairs');

console.log(`PASS skill icons: 91 tanks, 323 ready skins, ${audit.cases.length} visible slot/branch cases, ${checkedFiles.size} source icon files with SHA; 63 resource joins and ${Object.keys(manifest.aliases).length} same-slot fallbacks; native IDs/CD/charges unchanged. No browser pixel claim.`);
