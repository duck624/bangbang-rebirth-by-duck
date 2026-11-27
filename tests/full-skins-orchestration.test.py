"""Offline lifecycle tests: mocks Docker, admin HTTP, locks and all DB access."""
import builtins
import contextlib
import importlib.util
import io
import json
import os
import sys
import tempfile
import types
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / "deploy/grant-full-skins.py"
sys.modules.setdefault("fcntl", types.SimpleNamespace(
    LOCK_EX=1, LOCK_NB=2, flock=lambda *args: None))
spec = importlib.util.spec_from_file_location("skin_wrapper", SCRIPT)
mod = importlib.util.module_from_spec(spec)
spec.loader.exec_module(mod)
SHA = "a" * 40
mod.SHA = SHA
cases = {}


def run_case(case):
    with tempfile.TemporaryDirectory(dir=None, prefix="skins-mock-") as tmp:
        base = Path(tmp)
        deploy = base / "repo/deploy"
        deploy.mkdir(parents=True)
        (deploy / ".env").write_text(
            "GIT_SHA=fixture\nPOSTGRES_APP_PASSWORD=synthetic\n", encoding="utf-8")
        asset = base / "asset/release-manifest.json"
        asset.parent.mkdir()
        asset.write_text(json.dumps({"gitSha": "b" * 40 if case == "old_assets" else SHA}), encoding="utf-8")
        real_path = Path

        def mapped_path(value):
            if str(value) == str(asset):
                return asset
            return real_path(value)

        mod.Path = mapped_path
        mod.REPO, mod.DEPLOY = base / "repo", deploy
        mod.HERE = base / "bundle"
        mod.HERE.mkdir()
        mod.check_bundle = lambda: None
        mod.os = types.SimpleNamespace(geteuid=lambda: 0, environ={
            "GIT_SHA": "wrong-env", "POSTGRES_APP_PASSWORD": "wrong-env",
            "COMPOSE_PROJECT_NAME": "wrong-env", "PATH": os.environ["PATH"],
        })
        mod.sys = types.SimpleNamespace(
            argv=["grant-full-skins.py"],
            stdin=types.SimpleNamespace(isatty=lambda: True),
            stderr=io.StringIO(),
        )
        mod.input = lambda prompt: "skin_target"
        mod.open = lambda *args, **kwargs: builtins.open(base / "lock", "a")
        events = []
        maintenance = case == "already_maintenance"

        def fake_command(args, *, env, capture=False, timeout=60, input_bytes=None):
            nonlocal maintenance
            assert "GIT_SHA" not in env
            assert "POSTGRES_APP_PASSWORD" not in env
            assert "COMPOSE_PROJECT_NAME" not in env
            args = [str(x) for x in args]
            if args[0] == "git":
                return ("b" * 40 if case == "old_git" else SHA).encode()
            if args[:2] == ["docker", "inspect"]:
                if "{{json .Mounts}}" in args:
                    return json.dumps([
                        {"Type":"bind","Destination":"/srv/bangbang/release/client/www","Source":str(base / "asset/client/www")},
                        {"Type":"bind","Destination":"/srv/bangbang/release/content","Source":str(base / "asset/content")}
                    ]).encode()
                return ("b" * 40 if case == "old_image" else SHA).encode()
            if args[:3] == ["docker", "ps", "-a"]:
                return b"worker-id running" if case == "grant_still_running" else b""
            if args[:2] == ["docker", "stop"]:
                events.append("stop_worker")
                return b""
            if args[0] == "bash":
                events.append("backup")
                if case == "backup_failure":
                    raise mod.Failure("synthetic backup failure")
                return b""
            if "ps" in args and args[-1] == "app":
                return b"app-id"
            if "exec" in args and "postgres" in args:
                events.append("check_owner")
                return b"0" if case == "missing_owner" else b"1"
            if "exec" in args and "app" in args:
                method, path, body = args[-3:]
                if method == "GET":
                    events.append("status")
                    value = {"maintenance": {"enabled": maintenance}}
                else:
                    maintenance = json.loads(body)["enabled"]
                    events.append("pause" if maintenance else "resume")
                    value = {
                        "maintenance": {"enabled": maintenance},
                        "safeToStop": case != "active_match",
                    }
                data = json.dumps(value).encode()
                if case == "chunked_success":
                    return (b"HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n"
                            + f"{len(data):x}\r\n".encode() + data + b"\r\n0\r\n\r\n")
                return (b"HTTP/1.1 200 OK\r\nContent-Length: "
                        + str(len(data)).encode() + b"\r\n\r\n" + data)
            if "stop" in args:
                events.append("stop")
                return b""
            if "run" in args:
                events.append("grant")
                assert args[-4:] == [
                    mod.DLL, "grant-all-skins", "/srv/bangbang/release", "skin_target"]
                assert "--no-deps" in args and "--rm" in args
                if case in {"grant_failure", "recovery_failure", "grant_still_running"}:
                    raise mod.Failure("synthetic grant failure")
                if case == "interrupted":
                    raise KeyboardInterrupt()
                return json.dumps({
                    "provider": "Postgres", "added": 323, "bag6Total": 323,
                    "revision": 9, "username": "skin_target",
                }).encode()
            if "up" in args:
                events.append("restart")
                if case == "recovery_failure":
                    raise mod.Failure("synthetic recovery failure")
                return b""
            raise AssertionError("Unexpected command: " + " ".join(args))

        mod.command = fake_command
        error = None
        output = io.StringIO()
        try:
            with contextlib.redirect_stdout(output):
                mod.main()
        except BaseException as caught:
            error = caught
        if case in {"success", "chunked_success"}:
            assert error is None, str(error)
            assert events == [
                "check_owner", "status", "pause", "backup", "stop",
                "grant", "restart", "resume"], events
            assert "skin_target" not in output.getvalue()
            assert not maintenance
        elif case in {"old_git", "old_image", "old_assets"}:
            assert isinstance(error, mod.Failure)
            assert events == []
        elif case == "missing_owner":
            assert isinstance(error, mod.Failure)
            assert events == ["check_owner"]
        elif case == "already_maintenance":
            assert isinstance(error, mod.Failure)
            assert events == ["check_owner", "status"]
            assert maintenance
        elif case == "active_match":
            assert isinstance(error, mod.Failure)
            assert events == ["check_owner", "status", "pause", "resume"]
            assert not maintenance
        elif case == "backup_failure":
            assert isinstance(error, mod.Failure)
            assert events == ["check_owner", "status", "pause", "backup", "resume"]
            assert not maintenance
        elif case in {"grant_failure", "interrupted"}:
            assert error is not None
            assert events[-3:] == ["grant", "restart", "resume"]
            assert not maintenance
        elif case == "recovery_failure":
            assert isinstance(error, mod.Failure)
            assert events[-2:] == ["grant", "restart"]
            assert "resume" not in events
        elif case == "grant_still_running":
            assert isinstance(error, mod.Failure)
            assert events[-4:] == ["grant", "stop_worker", "restart", "resume"]
            assert not maintenance
        cases[case] = "PASS"


for name in [
    "old_git", "old_image", "old_assets", "success", "chunked_success", "missing_owner", "already_maintenance",
    "active_match", "backup_failure", "grant_failure", "interrupted",
    "recovery_failure",
    "grant_still_running",
]:
    run_case(name)
report = {"status": "PASS", "scope": "mocked orchestration; no Docker or DB", "cases": cases}

print(json.dumps(report))
