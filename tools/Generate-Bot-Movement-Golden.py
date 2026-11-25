"""Đối chiếu advance_goal/evade bằng AST; không import game Python."""

import ast
import hashlib
import json
import math
from pathlib import Path
from types import SimpleNamespace

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT.parent / "BangBang_Offline" / "server"
MANIFEST_PATH = ROOT / "docs" / "BOT-REFERENCE-MANIFEST.json"
OUTPUT = ROOT / "tests" / "fixtures" / "python-bot-movement-golden.json"

manifest_bytes = MANIFEST_PATH.read_bytes()
manifest = json.loads(manifest_bytes.decode("utf-8-sig"))
reference_rows = {
    row["path"]: row
    for row in manifest["files"]
    if row["role"] == "python-reference"
}

sources = []


def sha256(raw):
    return hashlib.sha256(raw).hexdigest()


def extract(filename, names, scope):
    raw = (SOURCE / filename).read_bytes()
    actual_hash = sha256(raw)
    reference = reference_rows.get(filename)

    if filename == "bot_ai.py" and reference is None:
        raise RuntimeError("bot_ai.py chưa có trong manifest đã rà.")

    if reference is not None and reference["sha256"] != actual_hash:
        raise RuntimeError(f"SHA không khớp manifest: {filename}")

    tree = ast.parse(raw, filename=filename)
    functions = [
        node
        for node in tree.body
        if isinstance(node, ast.FunctionDef) and node.name in names
    ]

    if {node.name for node in functions} != set(names):
        raise RuntimeError(f"Thiếu hàm đã yêu cầu trong {filename}")

    isolated = dict(scope)
    module = ast.fix_missing_locations(
        ast.Module(body=functions, type_ignores=[])
    )

    # Chỉ biên dịch các hàm được chỉ định; không chạy import/module gốc.
    exec(
        compile(module, f"<AST-only {filename}>", "exec"),
        isolated,
    )

    sources.append({
        "file": filename,
        "symbols": list(names),
        "sha256": actual_hash,
    })

    return isolated


geometry_functions = extract(
    "combat_geometry.py",
    ("point_at",),
    {},
)

functions = extract(
    "bot_ai.py",
    ("advance_goal", "evade"),
    {
        "math": math,
        "point_at": geometry_functions["point_at"],
    },
)

geometry_definition = {
    "width": 2400,
    "height": 1200,
    "bounds": [36, 36, 2364, 1164],
    "spawns": [[180, 600], [1380, 600]],
    "respawns": [[204, 624], [1356, 624]],
}


class Geometry:
    def __init__(self, walk_allowed=()):
        self.walk_allowed = list(walk_allowed)
        self.walk_checks = []

    def spawn(self, camp, index):
        return tuple(geometry_definition["spawns"][camp - 1])

    def clamp_tank_position(self, point):
        left, top, right, bottom = geometry_definition["bounds"]
        return (
            round(max(left, min(right, point[0]))),
            round(max(top, min(bottom, point[1]))),
        )

    def walk_end(self, start, destination, water):
        index = len(self.walk_checks)
        self.walk_checks.append(list(destination))

        allowed = (
            self.walk_allowed[index]
            if index < len(self.walk_allowed)
            else True
        )

        # Kiểm thứ tự chọn hướng với kết quả đường đi được tiêm vào.
        # Đây không phải bộ giả lập vật lý của bản đồ.
        return destination if allowed else start


def actor(actor_id, camp, position):
    return SimpleNamespace(
        id=actor_id,
        camp=camp,
        position_at=lambda now: tuple(position),
    )


def arena(geometry):
    return SimpleNamespace(
        geometry=geometry,
        water_rects=lambda now: [],
    )


patrol = []


def add_patrol(name, actor_id, camp, position, stage):
    brain = {"advance_stage": stage}

    goal = functions["advance_goal"](
        arena(Geometry()),
        actor(actor_id, camp, position),
        brain,
        1000,
    )

    patrol.append({
        "name": name,
        "actorId": actor_id,
        "camp": camp,
        "position": list(position),
        "stage": stage,
        "expectedGoal": list(goal),
        "expectedStage": brain["advance_stage"],
    })


for actor_id in range(1, 7):
    for camp in (1, 2):
        for stage in (0, 1):
            add_patrol(
                f"patrol-{actor_id}-{camp}-{stage}",
                actor_id,
                camp,
                (100, 100),
                stage,
            )

for stage in (0, 1):
    goal = functions["advance_goal"](
        arena(Geometry()),
        actor(1, 1, (100, 100)),
        {"advance_stage": stage},
        1000,
    )

    for distance in (119, 120):
        add_patrol(
            f"stage-boundary-{stage}-{distance}",
            1,
            1,
            (goal[0] + distance, goal[1]),
            stage,
        )


def shot(position, velocity, observed_at=1000):
    return {
        "pos": list(position),
        "velocity": list(velocity),
        "observed_at": observed_at,
    }


evade = []


def add_evade(name, bullets, actor_id=1, walk_allowed=()):
    position = (600, 600)
    geometry = Geometry(walk_allowed)
    brain = {"bullets": bullets}

    functions["evade"](
        arena(geometry),
        actor(actor_id, 1, position),
        brain,
        1000,
    )

    evade.append({
        "name": name,
        "actorId": actor_id,
        "position": list(position),
        "now": 1000,
        "bullets": bullets,
        "walkAllowed": list(walk_allowed),
        "expectedGoal": (
            list(brain["goal"]) if "goal" in brain else None
        ),
        "expectedForceRepath": brain.get("repath_at") == 0,
        "expectedWalkChecks": geometry.walk_checks,
    })


horizontal = shot((200, 600), (1000, 0))
vertical = shot((600, 200), (0, 1000))

add_evade("horizontal", [horizontal])
add_evade("even-id-opposite-side", [horizontal], actor_id=2)
add_evade("vertical", [vertical])
add_evade("diagonal", [shot((200, 200), (1000, 1000))])
add_evade("stationary", [shot((600, 600), (0, 0))])
add_evade("arrival-zero", [shot((600, 600), (1000, 0))])
add_evade("arrival-exactly-seven-tenths", [
    shot((-100, 600), (1000, 0)),
])
add_evade("moving-away", [shot((800, 600), (1000, 0))])
add_evade("wide-miss", [shot((200, 500), (1000, 0))])
add_evade("miss-distance-68", [shot((200, 532), (1000, 0))])
add_evade("miss-distance-69", [shot((200, 531), (1000, 0))])
add_evade("aged-observation", [
    shot((200, 600), (1000, 0), observed_at=900),
])
add_evade("future-observation-preserves-source-age", [
    shot((-50, 600), (1000, 0), observed_at=1100),
])
add_evade("first-side-blocked", [horizontal], walk_allowed=(False, True))
add_evade("both-sides-blocked", [horizontal], walk_allowed=(False, False))
add_evade(
    "try-next-bullet-after-blocked-sides",
    [horizontal, vertical],
    walk_allowed=(False, False, True),
)
add_evade(
    "skip-stationary-before-threat",
    [shot((600, 600), (0, 0)), horizontal],
)

if len(patrol) != 28 or len(evade) != 17:
    raise RuntimeError("Số trường hợp đối chiếu thay đổi ngoài dự kiến.")

result = {
    "sourceManifestSha256": sha256(manifest_bytes),
    "sources": sources,
    "scope": (
        "Hàm nguồn advance_goal và evade; tính toán và thứ tự thử hướng. "
        "Kết quả đường đi được tiêm vào, không chứng nhận vật lý bản đồ."
    ),
    "geometry": geometry_definition,
    "patrol": patrol,
    "evade": evade,
}

OUTPUT.parent.mkdir(parents=True, exist_ok=True)
OUTPUT.write_text(
    json.dumps(result, ensure_ascii=False, indent=2) + "\n",
    encoding="utf-8",
)

print(f"Đã tạo {OUTPUT}")
print(f"{len(patrol)} patrol + {len(evade)} evade; nguồn chỉ đọc.")