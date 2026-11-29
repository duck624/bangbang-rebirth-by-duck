#!/usr/bin/env python3
"""Create exactly five closed-beta accounts through the running app's internal API.
No password/key arguments, public registration, app restart, SQL or skin grants.
"""
import argparse
import json
import os
from pathlib import Path
import re
import secrets
import signal
import stat
import subprocess
import sys
import tempfile

COUNT = 5
MAX_ATTEMPTS = 20
REPO = next((p for p in Path(__file__).resolve().parents if (p / '.git').exists()), None)
DEFAULT_OUTPUT = Path('/srv/bangbang/private/beta-accounts')

# Constant argv only. The JSON request travels through exec stdin, while the
# admin key stays in the container environment. exec output is captured, never
# attached to the app's primary stdout/stderr or Docker logging driver.
EXCHANGE = r'''
set +x
set -eu
LC_ALL=C
IFS= read -r body
test -n "${BangBang__AdminKey:-}"
test "${#BangBang__AdminKey}" -ge 16
case "$BangBang__AdminKey" in *[[:cntrl:]]*) exit 3;; esac
exec 3<>/dev/tcp/127.0.0.1/5091
printf 'POST /api/admin/accounts HTTP/1.1\r\nHost: localhost\r\nX-Admin-Key: %s\r\nContent-Type: application/json\r\nContent-Length: %d\r\nConnection: close\r\n\r\n%s' \
    "$BangBang__AdminKey" "${#body}" "$body" >&3
unset body
IFS= read -r status <&3
case "$status" in HTTP/1.0\ [0-9][0-9][0-9]\ *|HTTP/1.1\ [0-9][0-9][0-9]\ *) ;; *) exit 4;; esac
code="${status#* }"; code="${code%% *}"
# Drain into /dev/null, not a terminal/log. The outer timeout bounds a stalled
# response; the host treats any uncertain outcome as unknown without retries.
cat <&3 >/dev/null
exec 3<&-; exec 3>&-
printf '%s\n' "$code"
'''


class Failure(Exception):
    """Contains only a fixed error code, never raw subprocess/HTTP/input data."""


class QuietParser(argparse.ArgumentParser):
    def error(self, message):
        # argparse's normal error includes arbitrary argv; never echo it.
        raise Failure('invalid_arguments')


def clean_environment(deploy):
    env = dict(os.environ)
    # Compose must use this deployment's env file rather than caller overrides.
    for line in (deploy / '.env').read_text(encoding='utf-8').splitlines():
        if line.strip() and not line.lstrip().startswith('#') and '=' in line:
            name = line.split('=', 1)[0].strip()
            if re.fullmatch(r'[A-Za-z_][A-Za-z0-9_]*', name):
                env.pop(name, None)
    for name in list(env):
        if name.startswith(('COMPOSE_', 'DOCKER_')) or name in ('BASH_ENV', 'ENV', 'SHELLOPTS', 'BASHOPTS'):
            env.pop(name, None)
    return env


class DockerTransport:
    def __init__(self, deploy, project):
        self.deploy = deploy.resolve(strict=True)
        if not (self.deploy / '.env').is_file() or not (self.deploy / 'docker-compose.yml').is_file():
            raise Failure('deployment_files_missing')
        if not re.fullmatch(r'[a-z0-9][a-z0-9_-]{0,62}', project):
            raise Failure('invalid_project')
        self.env = clean_environment(self.deploy)
        self.docker = ['docker', '--host', 'unix:///var/run/docker.sock']
        compose = self.docker + ['compose', '--project-name', project, '--project-directory', str(self.deploy),
            '--env-file', str(self.deploy / '.env'), '-f', str(self.deploy / 'docker-compose.yml')]
        ids = self.command(compose + ['ps', '--status', 'running', '-q', 'app']).decode('ascii').split()
        if len(ids) != 1 or not re.fullmatch('[a-f0-9]{64}', ids[0]):
            raise Failure('need_one_running_app')
        self.container = ids[0]
        mounts = json.loads(self.command(self.docker + ['inspect', '--format', '{{json .Mounts}}', self.container]))
        if not isinstance(mounts, list):
            raise Failure('invalid_mount_inventory')
        # Reject all app mounts, not merely the common webroot spelling.
        self.forbidden = ([REPO] if REPO is not None else []) + [self.deploy.parent, Path('/var/www'), Path('/srv/http'),
            Path('/usr/share/nginx/html'), Path('/srv/bangbang/assets')]
        for mount in mounts:
            source = mount.get('Source')
            if not isinstance(source, str) or not source.startswith('/'):
                raise Failure('invalid_mount_source')
            self.forbidden.append(Path(source))

    def command(self, args, body=None):
        try:
            result = subprocess.run(args, cwd=self.deploy, env=self.env, input=body,
                stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=20, check=False)
        except (OSError, subprocess.SubprocessError):
            raise Failure('transport_uncertain') from None
        if result.returncode != 0:
            raise Failure('transport_uncertain')
        return result.stdout

    def create(self, username, password):
        # All dynamic credentials are stdin only, never argv or host env.
        body = json.dumps({'username': username, 'password': password}, separators=(',', ':'), ensure_ascii=True).encode() + b'\n'
        args = self.docker + ['exec', '-i', self.container, '/usr/bin/env', '-u', 'BASH_ENV', '-u', 'ENV',
            '-u', 'SHELLOPTS', '-u', 'BASHOPTS', 'timeout', '-k', '2', '15',
            'bash', '--noprofile', '--norc', '-eu', '-c', EXCHANGE]
        output = self.command(args, body)
        if not re.fullmatch(rb'[1-5][0-9]{2}\n', output):
            raise Failure('transport_uncertain')
        return int(output)


def secure_output_base(base, forbidden):
    """Only an owned, non-symlink POSIX directory outside all published trees."""
    if os.name != 'posix' or not base.is_absolute() or '..' in base.parts or any(ord(c) < 32 or ord(c) == 127 for c in str(base)):
        raise Failure('posix_absolute_output_required')
    for part in [*reversed(base.parents), base]:
        if part.is_symlink():
            raise Failure('output_symlink_rejected')
    for ancestor in base.parents:
        if ancestor.exists():
            info = ancestor.stat()
            if info.st_mode & 0o022 and not (info.st_mode & stat.S_ISVTX and info.st_uid == 0):
                raise Failure('output_ancestor_writable_by_others')
    resolved = base.resolve()
    if any(resolved == p.resolve() or resolved.is_relative_to(p.resolve()) for p in forbidden):
        raise Failure('output_inside_published_tree')
    base.mkdir(mode=0o700, parents=True, exist_ok=True)
    info = base.stat()
    if not stat.S_ISDIR(info.st_mode) or info.st_uid != os.geteuid() or stat.S_IMODE(info.st_mode) != 0o700:
        raise Failure('output_must_be_owned_700')
    return base


class PrivateJournal:
    def __init__(self, base, forbidden):
        base = secure_output_base(base, forbidden)
        self.directory = Path(tempfile.mkdtemp(prefix='batch-', dir=base))
        os.chmod(self.directory, 0o700)
        # Persist the new batch directory entry before journaling a request.
        base_fd = os.open(base, os.O_RDONLY | os.O_DIRECTORY)
        try:
            os.fsync(base_fd)
        finally:
            os.close(base_fd)
        self.path = self.directory / 'credentials.json'

    def write(self, report):
        # Atomic replace + fsync: before every POST, credentials and in_flight
        # state are durable. Loss of the reply cannot lose a created password.
        fd, temp = tempfile.mkstemp(prefix='.result-', dir=self.directory)
        try:
            with os.fdopen(fd, 'w', encoding='utf-8', newline='\n') as stream:
                os.fchmod(stream.fileno(), 0o600)
                json.dump(report, stream, ensure_ascii=True, indent=2)
                stream.write('\n'); stream.flush(); os.fsync(stream.fileno())
            os.replace(temp, self.path)
            directory_fd = os.open(self.directory, os.O_RDONLY | os.O_DIRECTORY)
            try:
                os.fsync(directory_fd)
            finally:
                os.close(directory_fd)
        finally:
            if os.path.exists(temp):
                os.unlink(temp)


def new_credentials(used_names, used_passwords):
    for _ in range(100):
        name = 'tk_' + secrets.token_hex(4)
        password = secrets.token_urlsafe(24)  # 192 random bits, 32 ASCII chars.
        if name not in used_names and password not in used_passwords:
            used_names.add(name); used_passwords.add(password)
            return name, password
    raise Failure('random_collision_limit')


def run_batch(transport, journal, announce):
    report = {'schemaVersion': 1, 'requested': COUNT, 'status': 'running', 'accounts': []}
    names, passwords = set(), set()
    for slot in range(1, COUNT + 1):
        name, password = new_credentials(names, passwords)
        report['accounts'].append(dict(slot=slot, username=name, password=password, status='not_attempted', attempts=[]))
    journal.write(report)
    announce(str(journal.path))  # The only execution output; flushed before POST.
    current = None
    try:
        for row in report['accounts']:
            current = row
            for attempt in range(MAX_ATTEMPTS):
                row['status'] = 'in_flight'
                journal.write(report)  # If this fails, do not send this POST.
                code = transport.create(row['username'], row['password'])
                row['attempts'].append({'username': row['username'], 'httpStatus': code})
                if code == 201:
                    row['status'] = 'created'
                    break
                if code == 409:
                    row['status'] = 'failed'; row['reason'] = 'username_conflict' if attempt + 1 < MAX_ATTEMPTS else 'username_conflict_limit'
                    journal.write(report)
                    if attempt + 1 < MAX_ATTEMPTS:
                        row['username'], row['password'] = new_credentials(names, passwords)
                        row.pop('reason', None)
                        continue
                    break
                if code in (400, 401, 403, 404, 405, 429):
                    row['status'] = 'failed'; row['reason'] = 'http_rejected'
                    raise Failure('request_rejected')
                row['status'] = 'unknown'; row['reason'] = 'uncertain_http_response'
                raise Failure('uncertain_http_response')
            journal.write(report)
            current = None
    except BaseException as exc:
        # Even exceptions carrying credentials/raw HTTP never enter output/file.
        if current and current['status'] == 'in_flight':
            current['status'] = 'unknown'; current['reason'] = 'response_not_confirmed'
        report['error'] = 'interrupted' if isinstance(exc, (KeyboardInterrupt, SystemExit)) else 'batch_stopped'
    for row in report['accounts']:
        if row['status'] == 'not_attempted':
            row['status'] = 'skipped'; row['reason'] = 'batch_stopped_before_request'
    report['created'] = sum(row['status'] == 'created' for row in report['accounts'])
    report['status'] = 'complete' if report['created'] == COUNT else 'incomplete'
    journal.write(report)
    return 0 if report['created'] == COUNT else 1


def main():
    parser = QuietParser(description=__doc__)
    parser.add_argument('--deploy-dir', type=Path, default=REPO / 'deploy' if REPO is not None else Path('/srv/bangbang/repo/deploy'))
    parser.add_argument('--project-name', default='deploy')
    parser.add_argument('--output-dir', type=Path, default=DEFAULT_OUTPUT)
    args = parser.parse_args()
    if os.name != 'posix':
        raise Failure('linux_ssh_required')
    os.umask(0o077)
    import resource
    resource.setrlimit(resource.RLIMIT_CORE, (0, 0))
    transport = DockerTransport(args.deploy_dir, args.project_name)
    journal = PrivateJournal(args.output_dir, transport.forbidden)
    signal.signal(signal.SIGTERM, lambda *args: sys.exit(1))
    return run_batch(transport, journal, lambda path: print(path, flush=True))


if __name__ == '__main__':
    try:
        sys.exit(main())
    except BaseException as error:
        if isinstance(error, SystemExit):
            raise
        # Preflight errors occur before any account request. No arbitrary argv,
        # secret, exception body or traceback is printed. See documented exit2.
        sys.exit(2)
