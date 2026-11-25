"""AST-isolated LEGACY Zoro/Ichigo policy goldens; no game imports or runtime."""
import ast
from collections import Counter
from copy import deepcopy
import hashlib
import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT.parent / 'BangBang_Offline' / 'server'
MANIFEST_PATH = ROOT / 'docs' / 'BOT-REFERENCE-MANIFEST.json'
OUT = ROOT / 'tests' / 'fixtures' / 'python-bot-policy-golden.json'
MANIFEST = json.loads(MANIFEST_PATH.read_text(encoding='utf-8'))
MANIFEST_ROWS = {row['path']: row for row in MANIFEST['files'] if row['role'] == 'python-reference'}
SYMBOLS = {
    'bot_ai.py': ('_legacy_aim',),
    'bot_ai01.py': ('ratio', 'aim_in_range'),
    'bot_ai04.py': ('near', 'mobility', 'mobility_goal_ok'),
    'bot_ai05.py': ('observation', 'basic_range', 'desired_range', 'incoming', 'steer', 'choices'),
    'bot_ai11.py': ('observation', 'basic_range', 'desired_range', 'recast', 'cleanse',
                    'can_recover', 'safe_endpoint', 'airborne_choice', 'support_choices', 'choices'),
    'melee_common.py': ('aimed', 'in_strip'),
    'combat_geometry.py': ('point_at',),
}


def digest(raw):
    return hashlib.sha256(raw).hexdigest()


def extract(filename, names, scope):
    raw = (SOURCE / filename).read_bytes()
    actual = digest(raw)
    row = MANIFEST_ROWS.get(filename)
    if row is not None and row['sha256'] != actual:
        raise RuntimeError(f'SHA mismatch for {filename}: {actual} != manifest {row["sha256"]}')
    tree = ast.parse(raw, filename=filename)
    nodes = [node for node in tree.body if isinstance(node, ast.FunctionDef) and node.name in names]
    if {node.name for node in nodes} != set(names):
        raise RuntimeError(f'Missing reviewed functions in {filename}')
    module = ast.fix_missing_locations(ast.Module(body=nodes, type_ignores=[]))
    isolated = dict(scope)
    exec(compile(module, f'<AST-only {filename}>', 'exec'), isolated)
    return isolated


SOURCES = []
for filename, symbols in SYMBOLS.items():
    raw = (SOURCE / filename).read_bytes()
    row = MANIFEST_ROWS.get(filename)
    SOURCES.append({
        'file': filename,
        'symbols': list(symbols),
        'sha256': digest(raw),
        'manifestSha256': row['sha256'] if row else None,
        'sha256Provenance': 'docs/BOT-REFERENCE-MANIFEST.json (verified against bytes)' if row
                            else 'computed from read-only source; file absent from manifest',
    })
SOURCE_BY_FILE = {row['file']: row for row in SOURCES}

GEOMETRY = extract('combat_geometry.py', ('point_at',), {})
AI01 = extract('bot_ai01.py', SYMBOLS['bot_ai01.py'], {'math': math, 'point_at': GEOMETRY['point_at']})
MELEE = extract('melee_common.py', SYMBOLS['melee_common.py'],
                {'math': math, 'point_at': GEOMETRY['point_at']})
AI04 = extract('bot_ai04.py', SYMBOLS['bot_ai04.py'], {
    'math': math, 'point_at': GEOMETRY['point_at'], 'ratio': AI01['ratio'],
    'aim_in_range': AI01['aim_in_range'], 'aimed': MELEE['aimed'],
})
AI05 = extract('bot_ai05.py', SYMBOLS['bot_ai05.py'], {
    'math': math, 'ratio': AI01['ratio'], 'aim_in_range': AI01['aim_in_range'],
    'near': AI04['near'], 'mobility': AI04['mobility'], 'mobility_goal_ok': AI04['mobility_goal_ok'],
    'point_at': GEOMETRY['point_at'], 'aimed': MELEE['aimed'], 'in_strip': MELEE['in_strip'],
})


def unreviewed(name):
    def reject(*args, **kwargs):
        raise RuntimeError(f'Unreviewed function reached: {name}')
    return reject


AI11 = extract('bot_ai11.py', SYMBOLS['bot_ai11.py'], {
    'math': math, 'ratio': AI01['ratio'], 'aim_in_range': AI01['aim_in_range'],
    'near': AI04['near'], 'mobility': AI04['mobility'], 'mobility_goal_ok': AI04['mobility_goal_ok'],
    'in_strip': MELEE['in_strip'], 'ally_escape': unreviewed('bot_ai11.ally_escape'),
})
LEGACY = extract('bot_ai.py', SYMBOLS['bot_ai.py'], {'math': math})


class TapeRng:
    """Ordered, explicit values; unexpected calls or unread tape entries fail."""
    def __init__(self, tape):
        self.tape = deepcopy(tape)
        self.calls = []

    def _take(self, method, args):
        if not self.tape:
            raise RuntimeError(f'Unexpected RNG call {method}{args}')
        item = self.tape.pop(0)
        if item['method'] != method or item['args'] != list(args):
            raise RuntimeError(f'RNG tape mismatch: {item} versus {method}{list(args)}')
        self.calls.append(item)
        return item['result']

    def uniform(self, a, b):
        return self._take('uniform', (a, b))

    def gauss(self, mu, sigma):
        return self._take('gauss', (mu, sigma))

    def done(self):
        if self.tape:
            raise RuntimeError(f'Unread RNG tape: {self.tape}')
        return len(self.calls)


class Geometry:
    def __init__(self, spec):
        self.id = spec.get('id', 19)
        self.bounds = spec.get('bounds', [0, 0, 1600, 1200])
        self.spec = spec

    def clamp_tank_position(self, pos):
        left, top, right, bottom = self.bounds
        return (round(min(right, max(left, pos[0]))), round(min(bottom, max(top, pos[1]))))

    def native_endpoint(self, kind, start, requested):
        for row in self.spec.get(kind, []):
            if tuple(row['start']) == tuple(start) and tuple(row['requested']) == tuple(requested):
                return tuple(row['end'])
        return self.clamp_tank_position(requested)


class Arena:
    def __init__(self, geometry, rng):
        self.geometry = geometry
        self.rng = rng
        self.actors = {}


class Actor:
    def __init__(self, spec, tank_id=None):
        self.spec = deepcopy(spec)
        self.id = spec.get('id', 1)
        self.camp = spec.get('camp', 1)
        self.position = tuple(spec.get('position', [0, 0]))
        self.hp = spec.get('hp', 1000)
        self.max_hp = spec.get('maxHp', 1000)
        self.mp = spec.get('mp', 100)
        self.alive = spec.get('alive', True)
        self.info = {'tank_id': tank_id or spec.get('tankId', 0),
                     'npc_template': spec.get('npcTemplate')}
        self.stats = deepcopy(spec.get('stats', {'nFireRange': 300}))
        self.buffs = {int(row['id']): deepcopy(row) for row in spec.get('buffs', [])}
        self.buff_sources = {ident: row.get('source', self.id) for ident, row in self.buffs.items()}
        self.blocked_actions = set(spec.get('blockedActions', []))
        self.scatter_count = spec.get('scatterCount', 0)
        self.ready = deepcopy(spec.get('ready'))
        self.vanish = deepcopy(spec.get('vanish'))
        self.airborne = spec.get('airborne', False)
        self.skills = {int(key): value for key, value in spec.get('skills', {}).items()}
        self.untargetable = spec.get('untargetable', False)
        self.arena = None

    def position_at(self, now):
        return self.position

    def has_buff(self, ident, now):
        row = self.buffs.get(ident)
        return bool(row and row.get('start', 0) <= now < row.get('end', now + 1))

    def blocked(self, action, now):
        return action in self.blocked_actions

    def _airborne(self, target, now):
        return target.airborne

    def _skill(self, slot, now):
        if slot in self.skills:
            return self.skills[slot]
        return 339303 if self.has_buff(339303, now) else 339301

    def blink_destination(self, start, requested):
        return self.arena.geometry.native_endpoint('blinkEndpoints', start, requested)

    def move_destination(self, start, requested):
        return self.arena.geometry.native_endpoint('moveEndpoints', start, requested)

    def is_untargetable(self):
        return self.untargetable


LOADOUT = {'tankLevel': 6, 'guild': None, 'crystals': [], 'militaryRank': None}
DEFAULT_GEOMETRY = {'id': 19, 'bounds': [0, 0, 1600, 1200], 'blinkEndpoints': [], 'moveEndpoints': []}


def merged(base, patch):
    result = deepcopy(base)
    for key, value in patch.items():
        if isinstance(value, dict) and isinstance(result.get(key), dict):
            result[key] = merged(result[key], value)
        else:
            result[key] = deepcopy(value)
    return result


def source(file, symbol):
    row = SOURCE_BY_FILE[file]
    return {'file': file, 'symbol': symbol, 'sha256': row['sha256']}


def vector_shell(ident, group, tank_id, now, file, symbol, tape, input_value):
    return {
        'id': ident,
        'group': group,
        'source': source(file, symbol),
        'tankId': tank_id,
        'mapId': 19,
        'loadout': deepcopy(LOADOUT),
        'clock': {'nowMs': now, 'observationTimesMs': 'per observation/bullet; zero-age unless explicit'},
        'randomTape': deepcopy(tape),
        'input': input_value,
    }


def make_aim_vectors():
    vectors = []
    distances = [0, 40, 120, 280, 552.4, 552.5, 552.6, 850, 960,
                 72, 180, 330, 408, 480, 600, 720, 240, 510,
                 36, 144, 264, 456, 640, 900, 1000]
    angles = [0, 30, 90, 180, 270, 45, 135, 225, 315,
              10, 80, 170, 260, 350, 60, 150, 240, 330,
              20, 110, 200, 290, 120, 300]
    uniforms = [.5, .95, .73, .61, .88, .5, .95, .67, .82, .55, .91, .7,
                .58, .86, .64, .78, .52, .94, .69, .84, .57, .9, .62, .75]
    errors = [0, 4, -7, 12, -15, 3.5, -2.25, 20, -24, 6, -9, 14,
              -5, 8, -11, 17, -19, 2, -3, 10, -13, 5.5, -6.5, 22]
    for index in range(24):
        start = [180 + index % 3 * 20, 180 + index % 4 * 20]
        angle = math.radians(angles[index])
        distance = distances[index]
        pos = [start[0] + math.cos(angle) * distance, start[1] + math.sin(angle) * distance]
        actual_distance = math.dist(start, pos)
        sigma = 8 + actual_distance * .025
        velocity = [0, 0] if index % 4 == 0 else [-120 + index * 11, 80 - index * 7]
        tape = [
            {'method': 'uniform', 'args': [.5, .95], 'result': uniforms[index]},
            {'method': 'gauss', 'args': [0, sigma], 'result': errors[index]},
        ]
        observation = {'id': 2, 'pos': pos, 'velocity': velocity, 'observed_at': 9000 + index * 50}
        input_value = {'actor': {'id': 1, 'position': start}, 'observation': observation,
                       'geometry': {'id': 19, 'bounds': [0, 0, 1600, 1200]}}
        now = 10000 + index * 50
        vector = vector_shell(f'legacy-aim-{index + 1:02d}', 'legacyAim',
                              10000077 if index % 2 == 0 else 10000064, now,
                              'bot_ai.py', '_legacy_aim', tape, input_value)
        geometry = Geometry(input_value['geometry'])
        actor = Actor(input_value['actor'], vector['tankId'])
        arena = Arena(geometry, TapeRng(tape))
        actor.arena = arena
        result = LEGACY['_legacy_aim'](arena, actor, observation, now)
        vector['expected'] = {'aim': result, 'randomTapeConsumed': arena.rng.done()}
        vectors.append(vector)
    return vectors


BASE_TARGET = {
    'id': 2, 'generation': 0, 'pos': [300, 0], 'velocity': [0, 0], 'hp': 1.0,
    'observed_at': 10000, 'objective': False,
}


def policy_case(group, ident, now=10000, actor=None, target=None, target_actor=None,
                seen=None, dest=None, retreat=False, blocked=False, brain=None,
                allies=None, geometry=None, steer=False):
    tank_id = 10000077 if group == 'zoro' else 10000064
    target_patch = target or {}
    target_value = merged(BASE_TARGET, target_patch)
    target_value['observed_at'] = target_patch.get('observed_at', now)
    if group == 'zoro':
        target_value = merged({'ai05_mark': False, 'hp_raw': 1000.0}, target_value)
    else:
        target_value = merged({'ai11_tank': True, 'ichigo_mark': False, 'airborne': False}, target_value)
    actor_base = {
        'id': 1, 'camp': 1, 'position': [0, 0], 'hp': 1000, 'maxHp': 1000, 'mp': 100,
        'stats': {'nFireRange': 300}, 'buffs': [], 'blockedActions': [], 'scatterCount': 0,
        'ready': None, 'vanish': None, 'skills': {},
    }
    actor_value = merged(actor_base, actor or {})
    if blocked and 'attack' not in actor_value['blockedActions']:
        actor_value['blockedActions'].append('attack')
    target_actor_base = {
        'id': target_value['id'], 'camp': 2, 'position': target_value['pos'],
        'hp': target_value.get('hp_raw', target_value['hp'] * 1000), 'maxHp': 1000,
        'npcTemplate': False, 'buffs': [], 'airborne': target_value.get('airborne', False),
    }
    if group == 'zoro' and target_value.get('ai05_mark'):
        target_actor_base['buffs'].append({'id': 351112, 'source': 1, 'end': now + 1000})
    if group == 'ichigo' and target_value.get('ichigo_mark'):
        target_actor_base['buffs'].append({'id': 339210, 'source': 1, 'end': now + 1000})
    target_actor_value = merged(target_actor_base, target_actor or {})
    seen_value = deepcopy(seen) if seen is not None else [deepcopy(target_value)]
    brain_value = merged({'bullets': []}, brain or {})
    geometry_value = merged(DEFAULT_GEOMETRY, geometry or {})
    dest_value = deepcopy(dest) if dest is not None else deepcopy(target_value['pos'])
    allies_value = deepcopy(allies or [])
    input_value = {
        'actor': actor_value, 'targetActor': target_actor_value, 'observation': {
            'target': target_value, 'seen': seen_value, 'bullets': deepcopy(brain_value.get('bullets', [])),
        },
        'dest': dest_value, 'retreat': retreat, 'blocked': blocked, 'brain': brain_value,
        'allies': allies_value, 'geometry': geometry_value, 'steer': steer,
    }
    filename = 'bot_ai05.py' if group == 'zoro' else 'bot_ai11.py'
    symbol = 'steer' if steer else 'support_choices' if ident.startswith('support-') else 'choices'
    vector = vector_shell(f'{group}-{ident}', group, tank_id, now, filename, symbol, [], input_value)

    geometry_object = Geometry(geometry_value)
    actor_object = Actor(actor_value, tank_id)
    target_object = Actor(target_actor_value)
    ally_objects = [Actor(merged({'camp': 1, 'position': [0, 0]}, row)) for row in allies_value]
    arena = Arena(geometry_object, TapeRng([]))
    arena.actors = {item.id: item for item in [actor_object] + ally_objects}
    for item in arena.actors.values():
        item.arena = arena
    target_object.arena = arena
    module = AI05 if group == 'zoro' else AI11
    expected = {
        'observation': module['observation'](actor_object, target_object, now),
        'basicRange': module['basic_range'](actor_object, now),
        'desiredRange': module['desired_range'](actor_object, now),
    }
    if group == 'zoro':
        expected['incoming'] = module['incoming'](actor_object, brain_value, now)
    else:
        expected['recastSlot2'] = module['recast'](actor_object, 2, now)
        expected['cleanseSlot2'] = module['cleanse'](actor_object, 2, now)
        expected['canRecover'] = module['can_recover'](actor_object)
    expected['choices'] = module['choices'](actor_object, brain_value, target_value, seen_value,
                                             dest_value, retreat, blocked, now)
    if group == 'ichigo':
        expected['supportChoices'] = module['support_choices'](actor_object, [actor_object] + ally_objects,
                                                                seen_value, now, brain_value, False)
    if steer:
        module['steer'](actor_object, brain_value, dest_value)
        expected['steer'] = {'brainAim': brain_value.get('aim'), 'vanish': actor_object.vanish}
    expected['randomTapeConsumed'] = arena.rng.done()
    vector['expected'] = expected
    return vector


def threat_bullet(now=10000):
    return {'pos': [-400, 0], 'velocity': [500, 0], 'observed_at': now - 100}


def make_zoro_vectors():
    cases = []
    add = lambda *args, **kwargs: cases.append(policy_case('zoro', *args, **kwargs))
    add('r-incoming-observed', target={'pos': [700, 0]}, brain={'bullets': [threat_bullet()]})
    add('r-negative-no-incoming', target={'pos': [700, 0]})
    add('r-negative-reflect-active', target={'pos': [700, 0]}, brain={'bullets': [threat_bullet()]},
        actor={'buffs': [{'id': 351401, 'end': 11000}]})
    add('r-negative-zero-speed', target={'pos': [700, 0]},
        brain={'bullets': [{'pos': [-100, 0], 'velocity': [0, 0], 'observed_at': 10000}]})
    add('r-negative-miss', target={'pos': [700, 0]},
        brain={'bullets': [{'pos': [-400, 200], 'velocity': [500, 0], 'observed_at': 9900}]})
    add('basic-owned-mark', target={'pos': [250, 0], 'ai05_mark': True, 'hp_raw': 875})
    add('basic-scatter', target={'pos': [250, 0]}, actor={'scatterCount': 1})
    add('basic-negative-no-owned-mark-or-scatter', target={'pos': [250, 0]})
    add('basic-negative-blocked-owned-mark', target={'pos': [250, 0], 'ai05_mark': True}, blocked=True)
    add('basic-negative-outside-330', target={'pos': [340, 0], 'ai05_mark': True},
        brain={'objective': 'survive', 'goal': [0, 0]})
    add('e-approach-native-endpoint', target={'pos': [400, 0]})
    add('e-approach-negative-native-short-endpoint', target={'pos': [400, 0]},
        geometry={'blinkEndpoints': [{'start': [0, 0], 'requested': [456, 0], 'end': [24, 0]}]})
    add('e-approach-negative-mobility-goal', target={'pos': [400, 0]},
        brain={'objective': 'survive', 'goal': [0, 0]})
    add('e-approach-negative-low-hp', target={'pos': [400, 0]}, actor={'hp': 400})
    add('e-approach-negative-crowded-endpoint', target={'pos': [400, 0]},
        seen=[merged(BASE_TARGET, {'pos': [400, 0], 'hp_raw': 1000.0, 'ai05_mark': False}),
              merged(BASE_TARGET, {'id': 3, 'pos': [500, 50], 'hp_raw': 900.0, 'ai05_mark': False}),
              merged(BASE_TARGET, {'id': 4, 'pos': [450, -50], 'hp_raw': 800.0, 'ai05_mark': False})])
    add('e-retreat-native-endpoint', actor={'position': [800, 500]}, target={'pos': [1000, 500]}, retreat=True)
    add('e-retreat-negative-insufficient-separation', actor={'position': [800, 500]},
        target={'pos': [1000, 500]}, retreat=True,
        geometry={'blinkEndpoints': [{'start': [800, 500], 'requested': [344, 500], 'end': [760, 560]}]})
    add('e-negative-approach-range-280', target={'pos': [280, 0]})
    add('e-negative-retreat-range-360', actor={'position': [800, 500]},
        target={'pos': [1160, 500]}, retreat=True)
    add('space-positive-480', target={'pos': [480, 0]}, brain={'objective': 'survive', 'goal': [0, 0]})
    add('space-negative-over-480', target={'pos': [481, 0]}, brain={'objective': 'survive', 'goal': [0, 0]})
    add('steer-aim', target={'pos': [250, 0]}, dest=[333, 444],
        actor={'vanish': {'slot': 2, 'dest': [1, 1]}}, steer=True)
    add('observation-foreign-mark-not-owned', target={'pos': [250, 0]},
        target_actor={'buffs': [{'id': 351112, 'source': 99, 'end': 11000}]})
    return cases


def ichigo_buffs(*ids):
    return [{'id': ident, 'end': 11000} for ident in ids]


def make_ichigo_vectors():
    cases = []
    add = lambda *args, **kwargs: cases.append(policy_case('ichigo', *args, **kwargs))
    active = {'buffs': ichigo_buffs(339308)}
    enhanced = {'buffs': ichigo_buffs(339111, 339308)}
    add('basic-enhanced-strip408', actor=enhanced, target={'pos': [408, 0]}, retreat=True)
    add('basic-negative-outside-strip-length', actor=enhanced, target={'pos': [409, 0]}, retreat=True)
    add('basic-negative-outside-strip-width', actor=enhanced, target={'pos': [300, 40]},
        dest=[400, 0], retreat=True)
    add('basic-negative-without-enhancement', actor=active, target={'pos': [300, 0]}, retreat=True)
    add('basic-negative-zero-dest-direction', actor=enhanced, target={'pos': [300, 0]},
        dest=[0, 0], retreat=True)
    add('basic-enhanced-blocked-still-offered', actor=enhanced, target={'pos': [300, 0]},
        retreat=True, blocked=True)
    add('e-unmarked-safe-native-endpoint', actor=active, target={'pos': [300, 0]})
    add('e-negative-owned-mark', actor=active, target={'pos': [300, 0], 'ichigo_mark': True})
    add('e-negative-retreat', actor=active, target={'pos': [300, 0]}, retreat=True)
    add('e-negative-range-180', actor=active, target={'pos': [180, 0]})
    add('e-negative-range-over-432', actor=active, target={'pos': [433, 0]})
    add('e-negative-native-endpoint-crowded', actor=active, target={'pos': [300, 0]},
        seen=[merged(BASE_TARGET, {'pos': [300, 0], 'ai11_tank': True, 'ichigo_mark': False, 'airborne': False}),
              merged(BASE_TARGET, {'id': 3, 'pos': [320, 30], 'ai11_tank': True,
                                   'ichigo_mark': False, 'airborne': False}),
              merged(BASE_TARGET, {'id': 4, 'pos': [280, -30], 'ai11_tank': True,
                                   'ichigo_mark': False, 'airborne': False})])
    add('e-negative-mobility-goal', actor=active, target={'pos': [300, 0]},
        brain={'objective': 'survive', 'goal': [0, 0]})
    add('e-foreign-mark-is-unmarked', actor=active, target={'pos': [300, 0]},
        target_actor={'buffs': [{'id': 339210, 'source': 99, 'end': 11000}]})
    add('r-positive-600', actor=active, target={'pos': [600, 0]})
    add('r-negative-over-600', actor=active, target={'pos': [601, 0]})
    add('initial-bankai-choice', target={'pos': [600, 0]})
    add('initial-bankai-negative-over-600', target={'pos': [601, 0]})
    recast = {'buffs': ichigo_buffs(339303, 339308), 'skills': {'2': 339303}}
    add('recast-airborne-safe', actor=recast,
        target={'pos': [300, 0], 'ichigo_mark': True, 'airborne': True})
    add('recast-airborne-nearest-observed', actor=recast,
        target={'pos': [500, 0], 'ichigo_mark': True, 'airborne': True},
        seen=[merged(BASE_TARGET, {'pos': [500, 0], 'ai11_tank': True, 'ichigo_mark': True, 'airborne': True}),
              merged(BASE_TARGET, {'id': 9, 'pos': [300, 0], 'ai11_tank': True,
                                   'ichigo_mark': False, 'airborne': True})])
    add('recast-negative-no-airborne', actor=recast, target={'pos': [300, 0], 'ichigo_mark': True})
    add('recast-negative-airborne-over-600', actor=recast,
        target={'pos': [601, 0], 'ichigo_mark': True, 'airborne': True})
    add('recast-negative-retreat', actor=recast,
        target={'pos': [300, 0], 'ichigo_mark': True, 'airborne': True}, retreat=True)
    add('recast-unsafe-native-endpoint-crowded', actor=recast,
        target={'pos': [300, 0], 'ichigo_mark': True, 'airborne': True},
        seen=[merged(BASE_TARGET, {'pos': [300, 0], 'ai11_tank': True, 'ichigo_mark': True, 'airborne': True}),
              merged(BASE_TARGET, {'id': 3, 'pos': [320, 30], 'ai11_tank': True,
                                   'ichigo_mark': False, 'airborne': False}),
              merged(BASE_TARGET, {'id': 4, 'pos': [280, -30], 'ai11_tank': True,
                                   'ichigo_mark': False, 'airborne': False})])
    add('recast-unsafe-mobility-goal', actor=recast,
        target={'pos': [300, 0], 'ichigo_mark': True, 'airborne': True},
        brain={'objective': 'survive', 'goal': [0, 0]})
    add('recast-negative-without-339303', actor=active,
        target={'pos': [300, 0], 'ichigo_mark': True, 'airborne': True})
    add('support-attack-blocked', target={'pos': [700, 0]}, blocked=True)
    add('support-low-mp-near', actor={'mp': 69}, target={'pos': [600, 0]})
    add('support-negative-low-mp-no-near', actor={'mp': 69}, target={'pos': [601, 0]})
    add('support-negative-resource-and-control-ok', actor={'mp': 70}, target={'pos': [600, 0]})
    add('support-negative-bankai-active', actor=active, target={'pos': [600, 0]}, blocked=True)
    add('ready-no-choices', actor={'ready': {'slot': 2}, 'mp': 0, 'blockedActions': ['attack'],
                                   'buffs': ichigo_buffs(339303)},
        target={'pos': [300, 0], 'airborne': True})
    add('vanish-no-choices', actor={'vanish': {'slot': 2}, 'mp': 0, 'blockedActions': ['attack'],
                                    'buffs': ichigo_buffs(339303)},
        target={'pos': [300, 0], 'airborne': True})
    return cases


def slots(vectors, ident):
    return [row[0] for row in next(v for v in vectors if v['id'] == ident)['expected']['choices']]


def validate(vectors):
    counts = Counter(v['group'] for v in vectors)
    assert counts == {'legacyAim': 24, 'zoro': 23, 'ichigo': 33}, counts
    assert len({v['id'] for v in vectors}) == len(vectors)
    for vector in vectors:
        assert vector['mapId'] == 19 and vector['loadout'] == LOADOUT
        assert vector['source']['sha256'] == SOURCE_BY_FILE[vector['source']['file']]['sha256']
        assert vector['expected']['randomTapeConsumed'] == len(vector['randomTape'])
        if vector['group'] == 'legacyAim':
            assert [row['method'] for row in vector['randomTape']] == ['uniform', 'gauss']
            assert len(vector['expected']['aim']) == 2
        else:
            assert vector['randomTape'] == []
            assert isinstance(vector['expected']['choices'], list)
    assert 10 in slots(vectors, 'zoro-r-incoming-observed')
    assert 10 not in slots(vectors, 'zoro-r-negative-no-incoming')
    assert 0 in slots(vectors, 'zoro-basic-owned-mark')
    assert 0 in slots(vectors, 'zoro-basic-scatter')
    assert 0 not in slots(vectors, 'zoro-basic-negative-no-owned-mark-or-scatter')
    assert 0 not in slots(vectors, 'zoro-basic-negative-blocked-owned-mark')
    assert 1 in slots(vectors, 'zoro-e-approach-native-endpoint')
    assert 1 in slots(vectors, 'zoro-e-retreat-native-endpoint')
    assert 1 not in slots(vectors, 'zoro-e-approach-negative-native-short-endpoint')
    assert 1 not in slots(vectors, 'zoro-e-approach-negative-mobility-goal')
    assert 2 in slots(vectors, 'zoro-space-positive-480')
    assert 2 not in slots(vectors, 'zoro-space-negative-over-480')
    steer = next(v for v in vectors if v['id'] == 'zoro-steer-aim')
    assert steer['expected']['steer']['brainAim'] == [333, 444]
    assert steer['expected']['steer']['vanish']['dest'] == [1, 1]
    assert 0 in slots(vectors, 'ichigo-basic-enhanced-strip408')
    assert 0 not in slots(vectors, 'ichigo-basic-negative-outside-strip-length')
    assert 0 not in slots(vectors, 'ichigo-basic-negative-outside-strip-width')
    assert 1 in slots(vectors, 'ichigo-e-unmarked-safe-native-endpoint')
    assert 1 not in slots(vectors, 'ichigo-e-negative-owned-mark')
    assert 1 not in slots(vectors, 'ichigo-e-negative-retreat')
    assert 10 in slots(vectors, 'ichigo-r-positive-600')
    assert 10 not in slots(vectors, 'ichigo-r-negative-over-600')
    assert 2 in slots(vectors, 'ichigo-initial-bankai-choice')
    assert 2 in slots(vectors, 'ichigo-recast-airborne-safe')
    assert 2 not in slots(vectors, 'ichigo-recast-unsafe-native-endpoint-crowded')
    assert 2 not in slots(vectors, 'ichigo-recast-unsafe-mobility-goal')
    nearest = next(v for v in vectors if v['id'] == 'ichigo-recast-airborne-nearest-observed')
    assert json.loads(json.dumps(nearest['expected']['choices'][0])) == [2, [300, 0], 9]
    for ident in ('ichigo-ready-no-choices', 'ichigo-vanish-no-choices'):
        vector = next(v for v in vectors if v['id'] == ident)
        assert vector['expected']['choices'] == [] and vector['expected']['supportChoices'] == []
    for ident in ('ichigo-support-attack-blocked', 'ichigo-support-low-mp-near'):
        vector = next(v for v in vectors if v['id'] == ident)
        assert json.loads(json.dumps(vector['expected']['supportChoices'])) == [[2, [0, 0], 1]]
    assert next(v for v in vectors if v['id'] == 'ichigo-vanish-no-choices')['expected']['canRecover'] is False
    return counts


def main():
    vectors = make_aim_vectors() + make_zoro_vectors() + make_ichigo_vectors()
    counts = validate(vectors)
    fixture = {
        'schema': {
            'version': 1,
            'scope': 'LEGACY decision-only source golden on map19; no damage, HP, cooldown or executor simulation',
            'choiceEncoding': '[slot,[x,y],targetActorId]; slot0=basic, slot1=E, slot2=Space, slot10=R',
            'randomTapeEncoding': 'ordered {method,args,result}; fake RNG rejects unexpected calls and unread entries',
            'observationEncoding': 'choices receive only input.observation snapshots and input.brain.bullets; targetActor is solely for observation() derivation',
            'nativeGeometryEncoding': 'fake map19 clamp plus explicit blinkEndpoints/moveEndpoints; defaults clamp requested endpoint',
            'loadoutEncoding': 'tank level6, guild=null, crystals=[], militaryRank=null',
        },
        'sourceManifest': {
            'path': 'docs/BOT-REFERENCE-MANIFEST.json',
            'sha256': digest(MANIFEST_PATH.read_bytes()),
            'baselineCommit': MANIFEST['baselineCommit'],
        },
        'sources': SOURCES,
        'counts': dict(counts),
        'vectors': vectors,
    }
    text = json.dumps(fixture, ensure_ascii=False, indent=2) + '\n'
    parsed = json.loads(text)
    assert parsed['counts'] == {'legacyAim': 24, 'zoro': 23, 'ichigo': 33}
    assert len(parsed['vectors']) == sum(parsed['counts'].values())
    validate(parsed['vectors'])
    with OUT.open('w', encoding='utf-8', newline='\n') as handle:
        handle.write(text)
    reparsed = json.loads(OUT.read_text(encoding='utf-8'))
    assert reparsed == parsed
    print(f'{counts["legacyAim"]} legacy aim + {counts["zoro"]} Zoro + {counts["ichigo"]} Ichigo '
          f'= {len(vectors)} vectors; parse/count/expected PASS -> {OUT}')


if __name__ == '__main__':
    main()
