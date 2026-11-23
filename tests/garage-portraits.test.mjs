import assert from 'node:assert/strict';
import fs from 'node:fs/promises';import path from 'node:path';import vm from 'node:vm';import {webcrypto} from 'node:crypto';
const root=path.resolve(process.argv[2]||'.'),modules=new Map();
const context=vm.createContext({console,URL,TextEncoder,TextDecoder,crypto:webcrypto,performance,structuredClone,Uint8Array,ArrayBuffer,DataView,DOMException,atob,btoa,setTimeout,clearTimeout,
 document:{hidden:false,addEventListener(){},removeEventListener(){}},fetch:async input=>{const u=new URL(input,'https://audit.local/html5/');if(u.origin!=='https://audit.local'||u.pathname.includes('..'))throw Error('Only local static resources allowed');for(const base of ['src/BangBang.Server/wwwroot','client/www'])try{return new Response(await fs.readFile(path.join(root,base,decodeURIComponent(u.pathname))),{status:200});}catch(e){if(e.code!=='ENOENT')throw e;}return new Response('',{status:404});}});
async function load(id){if(modules.has(id))return modules.get(id);const u=new URL(id);if(u.origin!=='https://audit.local')throw Error('Remote module blocked');let code;for(const base of ['src/BangBang.Server/wwwroot','client/www'])try{code=await fs.readFile(path.join(root,base,u.pathname),'utf8');break;}catch(e){if(e.code!=='ENOENT')throw e;}if(code===undefined)throw Error('Missing module '+id);const m=new vm.SourceTextModule(code,{context,identifier:id,initializeImportMeta(meta,module){meta.url=module.identifier;}});modules.set(id,m);return m;}
const m=await load('https://audit.local/html5/m8_assets.js');await m.link((s,m)=>load(new URL(s,m.identifier).href));await m.evaluate();const fixes=await load("https://audit.local/html5/csharp_portraits.js");await fixes.link((s,m)=>load(new URL(s,m.identifier).href));await fixes.evaluate();
fixes.namespace.installSourcePortraitLoader(m.namespace.M8UIAssets);
fixes.namespace.installSourcePortraitLoader(m.namespace.M8UIAssets);
const assets=new m.namespace.M8UIAssets();assets.preloadImages=async()=>{};await assets.load();
assert.equal(assets.csharpSourcePortraits,true,'first load started by the inherited constructor installs the policy');
const catalogBytes=await fs.readFile(path.join(root,'src/BangBang.Server/wwwroot/html5/csharp_portrait_fallbacks.json'),'utf8');
const fallbackCatalog=JSON.parse(catalogBytes);
assert.equal(fallbackCatalog.rows.length,13);
assert.equal(new Set(fallbackCatalog.rows.map(r=>r.tankId)).size,13);
for(const row of fallbackCatalog.rows){assert.equal(assets.hud.portraits[row.unavailableExternal],undefined,'source alias is actually missing');assert.ok(assets.hud.portraits[row.sourceFallbackExternal],'source replacement exists');}

for(const row of fallbackCatalog.rows){
 const tank={tankId:row.tankId,level:6,externalId:row.unavailableExternal};const saved=JSON.stringify(tank);
 assert.equal(assets.tankExternal(tank),row.sourceFallbackExternal);
 assert.equal(JSON.stringify(tank),saved,'display mapping never changes saved equipment');
 assert.equal(fixes.namespace.resolveSourcePortrait(tank,999999,fallbackCatalog.rows),999999,'explicit unrelated skins are not replaced');
 assert.equal(fixes.namespace.resolveSourcePortrait({tankId:10000064},row.unavailableExternal,fallbackCatalog.rows),row.unavailableExternal,'other tank identities are not mapped');
}
const catalog=JSON.parse(await fs.readFile(path.join(root,'content/catalog.json'),'utf8'));const rows=[];
for(const tank of catalog.tanks){const external=assets.tankExternal({tankId:tank.id,level:6});const p=assets.hud.portraits?.[external];const presentation=assets.presentation?.portraits?.[external];const urls=new Set();function collect(v){if(!v||typeof v!=='object')return;if(v.url)urls.add(v.url);if(Array.isArray(v)){for(const c of v)collect(c);}else for(const[k,c]of Object.entries(v))if(!['source','derived'].includes(k))collect(c);}
 collect(p);collect(presentation);const missing=[];for(const url of urls){const u=new URL(url,'https://audit.local/html5/');try{await fs.access(path.join(root,'client/www',decodeURIComponent(u.pathname)));}catch{try{await fs.access(path.join(root,'src/BangBang.Server/wwwroot',decodeURIComponent(u.pathname)));}catch{missing.push(url);}}}
 rows.push({id:tank.id,name:tank.name,external,portrait:!!p,presentation:!!presentation,sequence:!!p?.sequence,urlCount:urls.size,missing});}
const report={scope:'Static merged menu catalogs and referenced files; no game window or account data',total:rows.length,rows,missing:rows.filter(r=>!r.portrait||r.missing.length)};assert.equal(report.total,91);assert.deepEqual(report.missing,[]);await fs.writeFile(path.join(root,'.run/garage-portraits-audit.json'),JSON.stringify(report,null,2));console.log('PASS 91 merged source menu portraits,13 source fallback aliases,all referenced files present; equipment/skin/other-tank identity preserved. No browser pixel claim.');
