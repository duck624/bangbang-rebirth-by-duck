#!/usr/bin/env python3
"""Owner-operated beta grant, reusing the CLI from the pinned game commit."""
import fcntl
import hashlib
import http.client
import io
import json
import os
import re
import signal
import subprocess
import sys
import uuid
from pathlib import Path

SHA = None  # Read from the checksum-verified, commit-bound release bundle.
HERE = Path(__file__).resolve().parent
REPO = Path("/srv/bangbang/repo")
DEPLOY = REPO / "deploy"
BACKUPS = Path("/srv/bangbang/backups")
DLL = "/opt/bb-grant/BangBang.Migration.dll"

# The key stays inside app; no secret enters host argv or output.
HTTP_EXCHANGE = r"""
set -eu
LC_ALL=C
method="$1"
path="$2"
body="$3"
test "${#BangBang__AdminKey}" -ge 16
exec 3<>/dev/tcp/127.0.0.1/5091
printf '%s %s HTTP/1.1\r\nHost: localhost\r\nX-Admin-Key: %s\r\nContent-Type: application/json\r\nContent-Length: %d\r\nConnection: close\r\n\r\n%s' \
    "$method" "$path" "$BangBang__AdminKey" "${#body}" "$body" >&3
cat <&3
"""
PROFILE_CHECK = """
SELECT count(*)
FROM users u
JOIN profiles p USING(username)
JOIN game_profiles g USING(username)
WHERE u.username = :'owner'
  AND (g.state_json::jsonb ->> 'helperStarterReceived') = 'true';
"""


class Failure(Exception):
    pass


def command(args, *, env, capture=False, timeout=60, input_bytes=None):
    result = subprocess.run(
        [str(x) for x in args], cwd=DEPLOY, env=env, input=input_bytes,
        stdout=subprocess.PIPE if capture else None,
        stderr=subprocess.PIPE if capture else None,
        timeout=timeout, check=False,
    )
    if result.returncode:
        # Never echo connection strings, full argv, profile data or raw errors.
        raise Failure("Lenh quan tri that bai, exit=" + str(result.returncode))
    return result.stdout if capture else b""


def compose(*args):
    return [
        "docker", "compose", "--project-name", "deploy",
        "--project-directory", str(DEPLOY), "--env-file", str(DEPLOY / ".env"),
        "-f", str(DEPLOY / "docker-compose.yml"), *args,
    ]


def clean_environment():
    result = dict(os.environ)
    for line in (DEPLOY / ".env").read_text(encoding="utf-8").splitlines():
        if line.strip() and not line.lstrip().startswith("#") and "=" in line:
            key = line.split("=", 1)[0].strip()
            if re.fullmatch(r"[A-Za-z_][A-Za-z0-9_]*", key):
                result.pop(key, None)
    for key in list(result):
        if key.startswith("COMPOSE_"):
            result.pop(key, None)
    return result


def admin(env, method, path, data=None):
    body = "" if data is None else json.dumps(data, ensure_ascii=True)
    raw = command(
        compose("exec", "-T", "app", "bash", "-ceu",
                HTTP_EXCHANGE, "--", method, path, body),
        env=env, capture=True, timeout=25,
    )

    class Socket:
        def makefile(self, *args, **kwargs):
            return io.BytesIO(raw)

    # Handles both Content-Length and chunked HTTP response bodies.
    response = http.client.HTTPResponse(Socket())
    response.begin()
    if response.status != 200:
        raise Failure("Admin API tu choi, HTTP=" + str(response.status))
    value = json.loads(response.read())
    if not isinstance(value, dict):
        raise Failure("Admin API tra du lieu khong hop le.")
    return value


def check_bundle():
    global SHA
    manifest = json.loads((HERE / "bundle-manifest.json").read_text("utf-8"))
    SHA = manifest.get("sourceCommit")
    if not isinstance(SHA, str) or not re.fullmatch(r"[a-f0-9]{40}", SHA):
        raise Failure("Goi cong cu thieu full Git SHA.")
    if not isinstance(manifest.get("files"), dict) or not manifest["files"]:
        raise Failure("Goi cong cu thieu checksum.")
    expected = set(manifest["files"])
    actual = {p.relative_to(HERE).as_posix() for p in HERE.rglob("*")
              if p.is_file() and p.name != "bundle-manifest.json" and "__pycache__" not in p.parts}
    if actual != expected or not {"grant-full-skins.py", "README.md", "tool/BangBang.Migration.dll"} <= expected:
        raise Failure("Danh sach file goi cong cu khong khop.")
    for name, digest in manifest["files"].items():
        path = (HERE / name).resolve()
        if (not path.is_relative_to(HERE) or not path.is_file()
                or (HERE / name).is_symlink() or Path(name).is_absolute()
                or ".." in Path(name).parts or "\\" in name
                or not re.fullmatch(r"[a-f0-9]{64}", digest)):
            raise Failure("File goi cong cu khong hop le.")
        if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
            raise Failure("Checksum goi cong cu sai.")
    if not (HERE / "tool/BangBang.Migration.dll").is_file():
        raise Failure("Thieu cong cu .NET.")


def stop_grant_if_running(name, env):
    listing = command(
        ["docker", "ps", "-a", "--filter", "name=^/" + name + "$",
         "--format", "{{.ID}} {{.State}}"],
        env=env, capture=True,
    ).decode().strip()
    if listing:
        # A timed-out Docker client can leave its one-off container running.
        fields = listing.split()
        if len(fields) != 2:
            raise Failure("Khong xac dinh duoc trang thai cong cu cap.")
        if fields[1] in {"running", "restarting", "paused"}:
            if fields[1] == "paused":
                command(["docker", "unpause", fields[0]], env=env)
            command(["docker", "stop", "--time", "20", fields[0]],
                    env=env, timeout=60)


def main():
    if len(sys.argv) != 1:
        raise Failure("Khong truyen tham so. Script se hoi username.")
    if os.geteuid() != 0 or not sys.stdin.isatty():
        raise Failure("Chay bang root trong terminal SSH tuong tac.")
    if HERE == REPO or HERE.is_relative_to(REPO):
        raise Failure("Dat goi cong cu ngoai repo/source game.")
    check_bundle()
    env = clean_environment()
    current = command(["git", "-C", REPO, "rev-parse", "HEAD"],
                      env=env, capture=True).decode().strip()
    if current != SHA:
        raise Failure("Code VPS doi commit. Can goi cong cu cung phien ban.")
    app_id = command(compose("ps", "-q", "app"),
                     env=env, capture=True).decode().strip()
    if not app_id:
        raise Failure("App chua chay.")
    mounts = json.loads(command(
        ["docker", "inspect", "--format", "{{json .Mounts}}", app_id],
        env=env, capture=True).decode())
    bound = {m["Destination"]: Path(m["Source"]) for m in mounts if m.get("Type") == "bind"}
    client_root = bound.get("/srv/bangbang/release/client/www")
    content_root = bound.get("/srv/bangbang/release/content")
    if not client_root or not content_root or client_root.parent.parent.resolve() != content_root.parent.resolve():
        raise Failure("Client/content khong cung bo asset release.")
    assets = json.loads((content_root.parent / "release-manifest.json").read_text("utf-8"))
    if assets.get("gitSha") != SHA:
        raise Failure("Asset khong khop commit.")
    revision = command(
        ["docker", "inspect", "--format",
         '{{index .Config.Labels "org.opencontainers.image.revision"}}', app_id],
        env=env, capture=True,
    ).decode().strip()
    if revision != SHA:
        raise Failure("Image dang chay khong khop cong cu.")
    owner = input("Username can cap skin (chi 1 tai khoan): ")
    if not re.fullmatch(r"[A-Za-z0-9_]{3,32}", owner):
        raise Failure("Username can 3-32 chu/so ASCII hoac dau gach duoi.")
    exists = command(
        compose("exec", "-T", "postgres", "sh", "-ceu",
                'exec psql -X -qAt -v ON_ERROR_STOP=1 -U "$POSTGRES_USER" '
                '-d "$POSTGRES_DB" -v owner="$1"', "--", owner),
        env=env, capture=True, input_bytes=PROFILE_CHECK.encode(),
    ).decode().strip()
    if exists != "1":
        raise Failure("Khong co profile da khoi tao. Dang nhap mot lan truoc.")

    with open("/run/lock/bangbang-grant-full-skins.lock", "a") as lock:
        try:
            fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            raise Failure("Mot script cap skin khac dang chay.") from None
        maintenance_owned = False
        restart_needed = False
        primary_error = None
        recovery_error = None
        summary = None
        grant_name = "bb-skin-grant-" + uuid.uuid4().hex[:12]
        grant_started = False
        try:
            status = admin(env, "GET", "/api/admin/ops/status")
            if status.get("maintenance", {}).get("enabled") is not False:
                raise Failure("Server dang bao tri tu truoc. Khong ghi de.")
            # Set before POST: an uncertain response must also trigger cleanup.
            maintenance_owned = True
            paused = admin(env, "POST", "/api/admin/ops/maintenance", {
                "enabled": True, "reason": "Cap skin cho beta",
                "drainTimeoutSeconds": 300,
            })
            if paused.get("maintenance", {}).get("enabled") is not True:
                raise Failure("Khong xac nhan duoc bao tri.")
            if paused.get("safeToStop") is not True:
                raise Failure("Con tran/chon tank. Cho moi nguoi ve sanh roi chay lai.")
            print("[1/4] Sao luu database va keys truoc khi cap...")
            command(["bash", DEPLOY / "backup.sh", BACKUPS], env=env, timeout=300)
            print("[2/4] Dung app tam thoi; PostgreSQL van chay...")
            restart_needed = True
            command(compose("stop", "app"), env=env, timeout=90)
            print("[3/4] Cap cac skin duoc catalog ho tro...")
            grant_started = True
            output = command(
                compose(
                    "run", "--rm", "--no-deps", "-T", "--entrypoint", "dotnet",
                    "--name", grant_name,
                    "--volume", str(HERE / "tool") + ":/opt/bb-grant:ro",
                    "--volume", str(REPO / "BangBang.sln")
                    + ":/srv/bangbang/release/BangBang.sln:ro",
                    "app", DLL, "grant-all-skins", "/srv/bangbang/release", owner,
                ),
                env=env, capture=True, timeout=180,
            )
            summary = json.loads(output.decode().strip())
            if summary.get("provider") != "Postgres":
                raise Failure("Cong cu khong bao dung provider Postgres.")
        except BaseException as error:
            primary_error = error
        finally:
            worker_stopped = True
            if grant_started:
                try:
                    stop_grant_if_running(grant_name, env)
                except BaseException:
                    worker_stopped = False
                    recovery_error = Failure(
                        "Chua xac nhan cong cu cap da dung; giu app dung "
                        "de tranh ghi dong thoi. Can kiem tra Docker."
                    )
            if restart_needed and worker_stopped:
                try:
                    print("[4/4] Mo lai app va cho healthcheck...")
                    command(
                        compose("up", "-d", "--no-deps", "--no-build",
                                "--wait", "--wait-timeout", "180", "app"),
                        env=env, timeout=220,
                    )
                    restart_needed = False
                except BaseException:
                    recovery_error = Failure(
                        "Khong mo lai app duoc. Kiem tra ngay; "
                        "khong xoa DB/volume hoac tu retry grant."
                    )
            if maintenance_owned and not restart_needed:
                try:
                    admin(env, "POST", "/api/admin/ops/maintenance", {"enabled": False})
                except BaseException:
                    recovery_error = Failure("Chua xac nhan tat bao tri. Kiem tra app.")
        if recovery_error:
            if primary_error:
                print("Buoc cap cung gap loi; khong tu retry.", file=sys.stderr)
            raise recovery_error
        if primary_error:
            raise primary_error
        print(json.dumps({
            "added": summary["added"], "bag6Total": summary["bag6Total"],
            "revision": summary["revision"],
        }))
        print("OK: Da cap skin va mo lai app. Dang nhap lai de tai profile moi.")


def interrupt(signum, frame):
    raise KeyboardInterrupt()


if __name__ == "__main__":
    signal.signal(signal.SIGTERM, interrupt)
    try:
        main()
    except KeyboardInterrupt:
        print("STOP: Da huy. Xem thong bao khoi phuc app o tren.", file=sys.stderr)
        sys.exit(130)
    except Failure as error:
        print("ERROR: " + str(error), file=sys.stderr)
        sys.exit(1)
    except Exception:
        print("ERROR: Buoc quan tri that bai; khong tu retry grant. "
              "Kiem tra app va backup; khong gui secret.", file=sys.stderr)
        sys.exit(1)
