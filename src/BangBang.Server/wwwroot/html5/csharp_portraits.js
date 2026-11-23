/** Port only the source's temporary_*_visuals/base_external presentation policy.
 * Original templates, saved equipment, ownership and combat are never rewritten.
 */
export function resolveSourcePortrait(tank,nativeExternal,rows){
  const external=Number(nativeExternal)||0;
  const rule=rows.find(r=>r.tankId===Number(tank?.tankId)&&r.unavailableExternal===external);
  return rule?.sourceFallbackExternal??external;
}
export function installSourcePortraitFallbacks(assets,catalog){
  if(catalog?.schemaVersion!==1||!Array.isArray(catalog.rows)||catalog.rows.length!==13)
    throw Error('Cấu hình ảnh tank chưa khớp nguồn.');
  if(assets.csharpSourcePortraits)return assets;
  const rows=catalog.rows;
  for(const row of rows){
    if(!Number.isSafeInteger(row.tankId)||!Number.isSafeInteger(row.unavailableExternal)||!Number.isSafeInteger(row.sourceFallbackExternal)
      ||!assets.hud?.portraits?.[String(row.sourceFallbackExternal)]||!/^[a-f0-9]{64}$/.test(row.sourceValueSha256))
      throw Error('Thiếu ảnh thay thế đã được nguồn xác minh cho tank '+row.tankId);
  }
  const external=assets.tankExternal.bind(assets),portrait=assets.createPortrait.bind(assets);
  assets.tankExternal=tank=>resolveSourcePortrait(tank,external(tank),rows);
  assets.createPortrait=(id,options={})=>portrait(resolveSourcePortrait(options.tank,id,rows),options);
  assets.csharpSourcePortraits=true;
  return assets;
}
export async function loadSourcePortraitFallbacks(assets){
  const response=await fetch('./csharp_portrait_fallbacks.json',{cache:'no-store'});
  if(!response.ok)throw Error('Không tải được cấu hình ảnh tank.');
  return installSourcePortraitFallbacks(assets,await response.json());
}

const installedClasses=new WeakSet();
/** The original UI starts assets.load inside super(), so install before constructing it. */
export function installSourcePortraitLoader(Assets){
  if(installedClasses.has(Assets))return;
  const original=Assets.prototype.load;
  Assets.prototype.load=async function(){await original.call(this);return loadSourcePortraitFallbacks(this);};
  installedClasses.add(Assets);
}
