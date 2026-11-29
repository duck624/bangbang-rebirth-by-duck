import { BATTLE_MAPS, battleObjectiveText } from './m810_modes.js';

export const legacyBotMap = mapId => [1, 4, 7, 9, 10, 12, 14, 17, 18, 19, 20, 21, 30, 34, 35, 36, 37, 40, 50, 70, 169, 170].includes(Number(mapId));
export const LEGACY_BOT_TANKS = [
  10000077, 10000064,
  10000019, 10000001, 10000056, 10000031, 10000065,
  10000003, 10000029, 10000032, 10000041, 10000063,
  10000002, 10000037, 10000073, 10000085,
  10000039, 10000047, 10000043, 10000069, 10000089,
  10000034, 10000036, 10000046, 10000066, 10000103,
  10000067, 10000075, 10000081, 10000096, 10000099,
  10000045, 10000074, 10000107, 10000086, 10000106, 10000079,
  10000105, 10000112, 10000058, 10000088, 10000098,
  10000008, 10000100, 10000078, 10000110, 10000111,
  10000048, 10000030, 10000071, 10000114, 10000108,
  10000038, 10000059, 10000070, 10000076,
  10000051, 10000042, 10000062, 10000082,
  10000061, 10000092, 10000044, 10000093,
  10000049, 10000053, 10000090, 10000104, 10000102,
  10000033, 10000101, 10000052, 10000060, 10000095,
  10000035, 10000040, 10000072, 10000087,
  10000050, 10000109, 10000083, 10000080,
  10000054, 10000057, 10000091, 10000115,
  10000084,
  10000055, 10000094, 10000097, 10000113
];
export const FLOW_GROUPS = ['Tất cả', 'PK', 'Phá trụ', 'Chiếm cứ điểm', 'Sinh Tử', 'Hộ tống'];
export const BOT_DIFFICULTIES = [
  { id: 'easy', label: 'Dễ (phản ứng chậm hơn)' },
  { id: 'normal', label: 'Vừa' },
  { id: 'hard', label: 'Khó (phản ứng nhanh & ngắm chuẩn)' }
];
export const TANK_GROUPS = [{ id: 4, label: 'Tất cả' }, { id: 1, label: 'Tấn công' }, { id: 2, label: 'Phòng thủ' }, { id: 3, label: 'Hỗ trợ' }];
export const searchText = value => String(value ?? '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'D').toLocaleLowerCase('vi').trim();
export function roomMaps(readyIds, group = 'Tất cả', query = '') {
  const ready = new Set(readyIds || []), q = searchText(query);
  return BATTLE_MAPS.filter(m => m.mode !== 'test_desert' && ready.has(m.mapId)
    && (group === 'Tất cả' || m.group === group) && (!q || searchText(`${m.name} ${m.group} ${m.mapId}`).includes(q)));
}
export function matchTanks(state, catalog, readyIds, category = 4, query = '') {
  const ready = new Set(readyIds || []), q = searchText(query);
  return (state.meta?.tanks || []).filter(t => t.containerType === 0 && ready.has(t.tankId) && catalog.tanks[t.tankId]
    && (category === 4 || catalog.tanks[t.tankId].classification === category)
    && (!q || searchText(`${catalog.tanks[t.tankId].name || ''} ${t.tankId}`).includes(q)))
    .sort((a, b) => (b.level || 1) - (a.level || 1) || b.tankId - a.tankId);
}
export function readyCount(flow) {
  const roster = (flow?.roster || []).filter(p => !p.bot), locked = new Set(flow?.lockedAccountIds || []);
  return { total: roster.length, ready: roster.filter(p => locked.has(p.accountId)).length };
}
export function selectedMap(readyIds, mode) {
  const maps = roomMaps(readyIds); return maps.find(m => m.mode === mode) || maps.find(m => m.mapId === 19) || maps[0] || null;
}
export const PVP_FORMATIONS = [
  { size: 1, label: 'PvP 1v1 (2 người, không bot)' },
  { size: 2, label: 'PvP 2v2 (4 người, không bot)' },
  { size: 3, label: 'PvP 3v3 (6 người, không bot)' },
  { size: 4, label: 'PvP 4v4 (8 người, không bot)' },
  { size: 5, label: 'PvP 5v5 (10 người, không bot)' }
];
export function roomSetup(previous, map, botTankId = 0, botDifficulty = 'normal', pvpTeamSize = 0) {
  const id = Number(botTankId);
  const ok = legacyBotMap(map.mapId);
  const teamSize = ok && [-2, -3, -4, -5].includes(id) ? Math.abs(id) : 0;
  const random1v1 = ok && id === -1;
  const fixed = ok && LEGACY_BOT_TANKS.includes(id) ? id : 0;
  const isBot = !!(teamSize || random1v1 || fixed);
  const difficulty = BOT_DIFFICULTIES.some(d => d.id === botDifficulty) ? botDifficulty : 'normal';
  const normalizedPvpSize = [1, 2, 3, 4, 5].includes(Number(pvpTeamSize)) ? Number(pvpTeamSize) : 0;

  return {
    ...previous,
    mode: map.mode,
    room_mode: isBot ? 'bot' : 'pvp',
    team_size: isBot ? (teamSize || 1) : normalizedPvpSize,
    allies: teamSize ? Array(teamSize - 1).fill(6) : [],
    enemies: teamSize ? Array(teamSize).fill(6) : (random1v1 || fixed) ? [6] : [],
    ally_tank_ids: [],
    enemy_tank_ids: fixed ? [fixed] : [],
    bot_ai: 'legacy',
    bot_ai_allies: 'legacy',
    bot_ai_enemies: 'legacy',
    bot_difficulty: difficulty
  };
}
export const mapObjective = map => map ? battleObjectiveText(map.mapId) : '';
