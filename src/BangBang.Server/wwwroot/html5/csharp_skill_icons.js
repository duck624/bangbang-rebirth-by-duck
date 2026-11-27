// C# integration only: keep imported client/catalog bytes and gameplay unchanged.
// A resolved skill row may carry an icon descriptor which the legacy HUD cannot
// find by logical path. Register it after all source overlays have merged.
const iconReady = asset => asset?.exists === true && typeof asset.url === 'string'
  && asset.url.startsWith('/') && !asset.url.startsWith('//')
  && asset.width > 2 && asset.height > 2 && asset.bytes > 0
  && /^[a-f0-9]{64}$/.test(asset.sha256 || '')
  && !/offline_empty|\.swf(?:$|\?)/i.test(asset.url);
const own = (object, key) => Object.prototype.hasOwnProperty.call(object, key);
let manifestTask;

export function applySourceSkillIcons(hud, manifest) {
  if (!hud?.skills || manifest?.schemaVersion !== 1 || !manifest.aliases
      || typeof manifest.aliases !== 'object' || Array.isArray(manifest.aliases))
    throw new Error('Cấu hình icon kỹ năng không hợp lệ.');

  // Validate all aliases before publishing any changes. Only icon fields can
  // change: skill identity, native CD/count, selection metadata and text survive.
  const writes = [];
  for (const [id, rule] of Object.entries(manifest.aliases)) {
    if (!/^[1-9][0-9]*$/.test(id) || !Number.isSafeInteger(rule?.fromSkillId)
        || ![1, 2, 3, 10].includes(rule.slot) || !Number.isSafeInteger(rule.tankId))
      throw new Error(`Ánh xạ icon kỹ năng ${id} không hợp lệ.`);
    const current = hud.skills[id];
    if (!current) throw new Error(`Thiếu bản ghi icon kỹ năng ${id}.`);
    if (iconReady(current.asset)) continue; // Preserve any distinct original icon.
    const source = hud.skills[String(rule.fromSkillId)];
    if (!source?.logical || !iconReady(source.asset))
      throw new Error(`Thiếu icon nguồn cùng ô kỹ năng ${id}.`);
    writes.push([id, {...current, logical: source.logical,
      szIconPath1: source.szIconPath1, asset: source.asset}]);
  }

  // The HUD resolves logical paths from resources before the base asset table.
  // Use the descriptor from the fully merged row, never an outdated base URL.
  const resources = {...hud.resources};
  for (const row of Object.values(hud.skills))
    if (row.logical && iconReady(row.asset)) resources[row.logical] = row.asset;
  for (const [, row] of writes) resources[row.logical] = row.asset;
  for (const [id, row] of writes) hud.skills[id] = row;
  hud.resources = resources;
  return hud;
}

async function sourceIconManifest() {
  if (!manifestTask) manifestTask = (async () => {
    const response = await fetch('./csharp_skill_icons.json', {cache: 'no-store'});
    if (!response.ok) throw new Error('Không tải được ánh xạ icon kỹ năng C#.');
    return response.json();
  })().catch(error => { manifestTask = null; throw error; });
  return manifestTask;
}

// Catalog loaders are also called while preparing repeated packets. Repair each
// merged catalog once, rather than scanning thousands of skill rows per packet.
const applied = new WeakMap();
async function repairLoadedCatalog(hud) {
  const manifest = await sourceIconManifest();
  if (applied.get(hud) !== manifest) {
    applySourceSkillIcons(hud, manifest);
    applied.set(hud, manifest);
  }
}
const installed = new WeakSet();
export function installSourceSkillIconLoader(BattleAssets, MenuAssets) {
  if (!installed.has(BattleAssets)) {
    const original = BattleAssets.prototype.loadRoboCatalog;
    if (typeof original !== 'function') throw new Error('Thiếu bộ nạp HUD nguồn.');
    BattleAssets.prototype.loadRoboCatalog = async function (...args) {
      const result = await original.apply(this, args);
      await repairLoadedCatalog(result);
      return result;
    };
    installed.add(BattleAssets);
  }
  if (MenuAssets && !installed.has(MenuAssets)) {
    const original = MenuAssets.prototype.load;
    if (typeof original !== 'function' || !own(MenuAssets.prototype, 'load'))
      throw new Error('Thiếu bộ nạp giao diện nguồn.');
    MenuAssets.prototype.load = async function (...args) {
      const result = await original.apply(this, args);
      await repairLoadedCatalog(this.hud);
      return result;
    };
    installed.add(MenuAssets);
  }
}
