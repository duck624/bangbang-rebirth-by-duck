"""Runs the shipped CLI against synthetic SQLite only, never the user's DB."""
import copy
import hashlib
import json
import os
import sqlite3
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT
BUNDLE = Path(sys.argv[1]).resolve() # Directory containing newly published CLI DLLs
FIXTURE = Path(tempfile.mkdtemp(prefix="full-skins-fixture-", dir=ROOT / ".run"))
DB = FIXTURE / "bangbang-csharp.sqlite3"
HTML = PROJECT / "client/www/html5"


def read(name):
    return json.loads((HTML / name).read_text("utf-8"))


m14 = read("m81314_assets_catalog.json")
ready = {
    (int(tank), int(ext))
    for tank, group in m14["supportedSkins"].items()
    for ext, value in group.items() if value.get("status") == "ready"
}
skins = set()
for skin in read("m8_garage_catalog.json")["skins"]:
    if skin["ready"] or (skin["tankId"], skin["externalId"]) in ready:
        skins.add((skin["itemId"], skin["tankId"], skin["externalId"]))
for name in ["m81333_skins_catalog.json", "m81334_skins_catalog.json", "m81335_skins_catalog.json"]:
    doc = read(name)
    for target in doc["targets"]:
        if name == "m81333_skins_catalog.json":
            if target["dependency"]["nativeSupport"] == "ready":
                for item in target["items"]:
                    skins.add((item["itemId"], target["tankId"], target["externalId"]))
        elif target["ready"]:
            skins.add((target["itemId"], target["tankId"], target["externalId"]))
lac = read("m81333_lac_skin_catalog.json")
skins.add((lac["itemId"], lac["tankId"], lac["externalId"]))
groups = {}
for item, tank, external in skins:
    groups[(tank, external)] = min(item, groups.get((tank, external), item))
canonical = [groups[key] for key in sorted(groups)]
assert len(set(canonical)) == len(canonical)


def bag_item(item, slot, uuid, lifetime=0):
    return dict(uuid=uuid, templateId=item, lifeTime=lifetime, extFlag=1,
                count=1, level=0, upgradeLevel=0, exp=0, rank=0,
                upgradeCost=0, rankCost=0, createTime=123, slotNo=slot)


state = dict(
    revision=7, name="SyntheticSkinTarget", selectedTankId=10000077,
    avatarId=77, decorateId=88, currency=[11, 22, 33, 44, 55, 66],
    settingFlag=101, options={"skillSlot": [10, 1, 2, 4], "keyBoardSet": []},
    tanks=[dict(uuid="synthetic-tank", tankId=10000077, level=6,
                strengthenLevel=2, strengthenCount=1, exp=25,
                externalId=10000077, containerType=0, haloId=0,
                crystalSchemeId=1, commonSkillId=0)],
    bags={"6": [bag_item(canonical[0], 3, "existing-permanent"),
                bag_item(canonical[1], 8, "existing-temporary", 3600)],
          "2": [bag_item(99999999, 0, "unrelated-inventory")],
          "3": [], "4": [], "5": [], "7": [], "9": [], "10": []},
    boards={"1": {"name": "fixture", "items": [0] * 30},
            "2": {"name": "", "items": [0] * 30}},
    crystalRolls=[2, 3], helperStarterReceived=True,
    activeCompanionUuid="", groceryCapacity=45,
)
original = copy.deepcopy(state)
other_json = json.dumps(dict(state, name="SyntheticOther"), separators=(",", ":"))
with sqlite3.connect(DB) as db:
    db.executescript("""
CREATE TABLE users(username TEXT PRIMARY KEY, password_hash TEXT, created_utc TEXT);
CREATE TABLE profiles(username TEXT PRIMARY KEY REFERENCES users(username), selected_tank INTEGER, completed_matches INTEGER);
CREATE TABLE player_ids(id INTEGER PRIMARY KEY AUTOINCREMENT, username TEXT NOT NULL UNIQUE REFERENCES users(username));
CREATE TABLE game_profiles(username TEXT PRIMARY KEY REFERENCES users(username), state_json TEXT NOT NULL);
""")
    for index, name in enumerate(["skin_target", "skin_other"], 1):
        db.execute("INSERT INTO users VALUES(?,?,?)", (name, "synthetic-not-a-password-hash", "fixture"))
        db.execute("INSERT INTO profiles VALUES(?,?,?)", (name, 10000077, 3))
        db.execute("INSERT INTO player_ids VALUES(?,?)", (index, name))
        raw = json.dumps(state) if name == "skin_target" else other_json
        db.execute("INSERT INTO game_profiles VALUES(?,?)", (name, raw))
env = dict(os.environ)
for key in list(env):
    if key.startswith("BangBang__") or key.startswith("ConnectionStrings__"):
        env.pop(key)
env.update(BangBang__DataRoot=str(FIXTURE), BangBang__Storage__Provider="Sqlite",
           DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_NOLOGO="1")


def grant(owner):
    result = subprocess.run(
        ["dotnet", str(BUNDLE / "BangBang.Migration.dll"),
         "grant-all-skins", str(PROJECT), owner],
        env=env, cwd=ROOT, capture_output=True, text=True, timeout=90,
    )
    if result.returncode:
        raise AssertionError(f"CLI exit={result.returncode}: {result.stderr[:1200]}")
    return json.loads(result.stdout)


first = grant("skin_target")
assert first["added"] == len(canonical) - 1, first
with sqlite3.connect(DB) as db:
    after = json.loads(db.execute("SELECT state_json FROM game_profiles WHERE username='skin_target'").fetchone()[0])
    assert db.execute("SELECT state_json FROM game_profiles WHERE username='skin_other'").fetchone()[0] == other_json
    assert db.execute("SELECT completed_matches FROM profiles WHERE username='skin_target'").fetchone()[0] == 3
for key in original:
    if key not in {"revision", "bags"}:
        assert after[key] == original[key], key
for bag, items in original["bags"].items():
    if bag != "6":
        assert after["bags"][bag] == items
bag = after["bags"]["6"]
assert bag[:2] == original["bags"]["6"]
permanent = [item for item in bag if item["count"] > 0 and item["lifeTime"] == 0]
assert sorted(item["templateId"] for item in permanent) == sorted(canonical)
assert len({item["slotNo"] for item in bag}) == len(bag)
assert len({item["uuid"] for item in bag}) == len(bag)
assert all(len(item["uuid"]) <= 32 for item in bag)
assert after["revision"] == 8

second = grant("skin_target")
assert second["added"] == 0
with sqlite3.connect(DB) as db:
    again = json.loads(db.execute("SELECT state_json FROM game_profiles WHERE username='skin_target'").fetchone()[0])
    assert again["bags"] == after["bags"]
    assert again["currency"] == original["currency"]
    assert again["revision"] == 9
    assert db.execute("SELECT count(*) FROM game_receipts WHERE username='skin_target'").fetchone()[0] == 2
    assert db.execute("SELECT state_json FROM game_profiles WHERE username='skin_other'").fetchone()[0] == other_json
    before_missing = {row[0]: row[1] for row in db.execute("SELECT username,state_json FROM game_profiles")}
result = subprocess.run(
    ["dotnet", str(BUNDLE / "BangBang.Migration.dll"),
     "grant-all-skins", str(PROJECT), "missing_fixture_user"],
    env=env, cwd=ROOT, capture_output=True, text=True, timeout=90,
)
assert result.returncode != 0
with sqlite3.connect(DB) as db:
    assert {row[0]: row[1] for row in db.execute("SELECT username,state_json FROM game_profiles")} == before_missing

report = dict(
    status="PASS", storage="synthetic SQLite, not production PostgreSQL",
    canonicalSupportedSkins=len(canonical), firstAdded=first["added"],
    secondAdded=second["added"], preservesExistingItems=True,
    preservesOtherBagsWalletProgressAndOtherOwner=True,
    missingOwnerRejected=True,
)
(FIXTURE / "result.json").write_text(
    json.dumps(report, indent=2) + "\n", encoding="utf-8")
print(json.dumps(report))
