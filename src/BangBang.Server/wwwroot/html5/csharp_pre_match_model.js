import {BATTLE_MAPS,battleObjectiveText} from './m810_modes.js';

export const FLOW_GROUPS=['Tất cả','PK','Phá trụ','Chiếm cứ điểm','Sinh Tử','Hộ tống'];
export const TANK_GROUPS=[{id:4,label:'Tất cả'},{id:1,label:'Tấn công'},{id:2,label:'Phòng thủ'},{id:3,label:'Hỗ trợ'}];
export const searchText=value=>String(value??'').normalize('NFD').replace(/[\u0300-\u036f]/g,'').replace(/đ/g,'d').replace(/Đ/g,'D').toLocaleLowerCase('vi').trim();
export function roomMaps(readyIds,group='Tất cả',query='') {
  const ready=new Set(readyIds||[]),q=searchText(query);
  return BATTLE_MAPS.filter(m=>m.mode!=='test_desert'&&ready.has(m.mapId)
    &&(group==='Tất cả'||m.group===group)&&(!q||searchText(`${m.name} ${m.group} ${m.mapId}`).includes(q)));
}
export function matchTanks(state,catalog,readyIds,category=4,query='') {
  const ready=new Set(readyIds||[]),q=searchText(query);
  return (state.meta?.tanks||[]).filter(t=>t.containerType===0&&ready.has(t.tankId)&&catalog.tanks[t.tankId]
    &&(category===4||catalog.tanks[t.tankId].classification===category)
    &&(!q||searchText(`${catalog.tanks[t.tankId].name||''} ${t.tankId}`).includes(q)))
    .sort((a,b)=>(b.level||1)-(a.level||1)||b.tankId-a.tankId);
}
export function readyCount(flow) {
  const roster=flow?.roster||[],locked=new Set(flow?.lockedAccountIds||[]);
  return {total:roster.length,ready:roster.filter(p=>locked.has(p.accountId)).length};
}
export function selectedMap(readyIds,mode) {
  const maps=roomMaps(readyIds);return maps.find(m=>m.mode===mode)||maps.find(m=>m.mapId===19)||maps[0]||null;
}
export function roomSetup(previous,map) {
  // Keep the acknowledged account preferences; this screen creates human rooms.
  // Never quietly submit the original UI's default4/5bots to a human-only server.
  return {...previous,mode:map.mode,allies:[],enemies:[],bot_ai:'legacy',bot_ai_allies:'legacy',bot_ai_enemies:'legacy'};
}
export const mapObjective=map=>map?battleObjectiveText(map.mapId):'';
