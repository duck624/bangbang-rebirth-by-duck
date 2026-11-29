"""Isolated operator tests; no Docker mutation, real users or VPS calls."""
import contextlib
import copy
import importlib.util
import io
import json
import os
from pathlib import Path
import re
import stat
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('beta_batch', ROOT / 'deploy/create-beta-accounts.py')
mod = importlib.util.module_from_spec(spec); spec.loader.exec_module(mod)


class Journal:
    path = Path('/private/batch/credentials.json')
    def __init__(self): self.writes = []
    def write(self, report): self.writes.append(copy.deepcopy(report))


class Transport:
    def __init__(self, journal, statuses=None):
        self.journal, self.statuses = journal, iter(statuses or [201] * 5)
        self.calls = []
    def create(self, username, password):
        prepared = next(r for r in self.journal.writes[-1]['accounts'] if r['username'] == username)
        assert prepared['password'] == password and prepared['status'] == 'in_flight', 'request was not journaled first'
        self.calls.append((username, password))
        code = next(self.statuses)
        if isinstance(code, BaseException): raise code
        return code


class BatchChecks(unittest.TestCase):
    def execute(self, statuses=None):
        journal = Journal(); transport = Transport(journal, statuses)
        stdout, stderr = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(stdout), contextlib.redirect_stderr(stderr):
            result = mod.run_batch(transport, journal, lambda p: print(p, flush=True))
        self.assertEqual(stdout.getvalue(), str(journal.path) + '\n')
        self.assertEqual(stderr.getvalue(), '')
        self.assertTrue(all(p not in stdout.getvalue() + stderr.getvalue() for _, p in transport.calls))
        return result, journal.writes[-1], transport

    def test_five_secure_unique_credentials_and_only_path_output(self):
        result, report, transport = self.execute()
        self.assertEqual(result, 0); self.assertEqual(len(transport.calls), 5)
        self.assertEqual(report['created'], 5)
        self.assertEqual(len({u for u, _ in transport.calls}), 5)
        self.assertEqual(len({p for _, p in transport.calls}), 5)
        self.assertTrue(all(re.fullmatch(r'tk_[a-f0-9]{8}', u) for u, _ in transport.calls))
        self.assertTrue(all(re.fullmatch(r'[A-Za-z0-9_-]{32}', p) for _, p in transport.calls))
        self.assertTrue(all(r['status'] == 'created' for r in report['accounts']))

    def test_409_gets_new_name_and_password_without_modifying_existing_account(self):
        result, report, transport = self.execute([409] + [201] * 5)
        self.assertEqual(result, 0); self.assertEqual(len(transport.calls), 6)
        self.assertTrue(transport.calls[0][0] != transport.calls[1][0] and transport.calls[0][1] != transport.calls[1][1])
        self.assertEqual(report['accounts'][0]['attempts'][0]['httpStatus'], 409)
        self.assertEqual(report['accounts'][0]['username'], transport.calls[1][0])

    def test_conflict_retries_bounded_for_each_slot(self):
        result, report, transport = self.execute([409] * (5 * mod.MAX_ATTEMPTS))
        self.assertEqual(result, 1); self.assertEqual(len(transport.calls), 5 * mod.MAX_ATTEMPTS)
        self.assertTrue(all(r['status'] == 'failed' and r['reason'] == 'username_conflict_limit' for r in report['accounts']))

    def test_known_http_rejections_stop_and_report_every_slot(self):
        for status in (400, 401, 403, 404, 405, 429):
            with self.subTest(status=status):
                result, report, transport = self.execute([status])
                self.assertEqual(result, 1); self.assertEqual(len(transport.calls), 1)
                self.assertEqual(report['accounts'][0]['status'], 'failed')
                self.assertTrue(all(r['status'] == 'skipped' for r in report['accounts'][1:]))

    def test_uncertain_response_or_timeout_never_retried(self):
        for response in (500, 503, 200, mod.Failure('secret-must-not-be-recorded')):
            with self.subTest(kind=type(response).__name__):
                result, report, transport = self.execute([201, response])
                self.assertEqual(result, 1); self.assertEqual(len(transport.calls), 2)
                self.assertEqual(report['created'], 1)
                self.assertEqual(report['accounts'][1]['status'], 'unknown')
                self.assertTrue(all(r['status'] == 'skipped' for r in report['accounts'][2:]))
                self.assertNotIn('secret-must-not-be-recorded', json.dumps(report))

    def test_interrupt_preserves_in_flight_credentials(self):
        result, report, transport = self.execute([KeyboardInterrupt()])
        self.assertEqual(result, 1); self.assertEqual(len(transport.calls), 1)
        self.assertEqual(report['error'], 'interrupted')
        self.assertEqual(report['accounts'][0]['status'], 'unknown')
        self.assertTrue(report['accounts'][0]['password'] == transport.calls[0][1])

    def test_journal_failure_before_post_prevents_request(self):
        journal = Journal(); transport = Transport(journal)
        journal.write = lambda report: (_ for _ in ()).throw(OSError('private-IO-details'))
        with self.assertRaises(OSError): mod.run_batch(transport, journal, lambda p: None)
        self.assertEqual(transport.calls, [])

    def test_local_rng_collisions_do_not_reuse_passwords_or_names(self):
        names, passwords = {'tk_00000000'}, {'same-password'}
        with patch.object(mod.secrets, 'token_hex', side_effect=['00000000', '00000001']), \
             patch.object(mod.secrets, 'token_urlsafe', side_effect=['same-password', 'different-password']):
            u, p = mod.new_credentials(names, passwords)
        self.assertEqual(u, 'tk_00000001'); self.assertTrue(p == 'different-password')

    def test_transport_credentials_stdin_only_and_key_never_read_on_host(self):
        transport = object.__new__(mod.DockerTransport)
        transport.docker = ['docker', '--host', 'unix:///var/run/docker.sock']; transport.container = 'a' * 64
        seen = []
        transport.command = lambda args, body=None: (seen.append((args, body)) or b'201\n')
        password = mod.secrets.token_urlsafe(24)
        self.assertEqual(transport.create('tk_12345678', password), 201)
        args, body = seen[0]
        self.assertNotIn(password, ' '.join(args))
        self.assertTrue(json.loads(body)['password'] == password)
        self.assertIn('exec', args); self.assertIn('-i', args)
        self.assertNotIn('-t', args)
        self.assertNotIn('restart', args); self.assertNotIn('up', args)
        for invalid in (b'', b'201\npassword\n', b'garbage'):
            transport.command = lambda *args: invalid
            with self.assertRaises(mod.Failure): transport.create('tk_12345678', password)

    def test_subprocess_errors_are_sanitized(self):
        transport = object.__new__(mod.DockerTransport); transport.deploy = ROOT; transport.env = {}
        with patch.object(mod.subprocess, 'run', side_effect=subprocess.TimeoutExpired('private', 20, output=b'private')):
            with self.assertRaises(mod.Failure) as error: transport.command(['docker'])
        self.assertEqual(str(error.exception), 'transport_uncertain')

    def test_compose_preflight_one_running_app_and_mount_boundary(self):
        with tempfile.TemporaryDirectory() as tmp:
            deploy = Path(tmp) / 'repo/deploy'; deploy.mkdir(parents=True)
            (deploy / '.env').write_text('BangBang__AdminKey=not-read-as-an-api-key\nCOMPOSE_FILE=fake\n', encoding='utf-8')
            (deploy / 'docker-compose.yml').write_text('services: {}\n')
            commands = []
            def command(self, args, body=None):
                commands.append(args)
                return b'a' * 64 + b'\n' if 'ps' in args else b'[{"Source":"/custom/public-assets"}]'
            with patch.object(mod.DockerTransport, 'command', command):
                transport = mod.DockerTransport(deploy, 'deploy')
            self.assertEqual(len(commands), 2)
            self.assertIn(Path('/custom/public-assets'), transport.forbidden)
            self.assertTrue(all(not any(x in c for x in ('up', 'restart', 'stop', 'logs')) for c in commands))
            with patch.object(mod.DockerTransport, 'command', return_value=b'a' * 64 + b'\n' + b'b' * 64):
                with self.assertRaises(mod.Failure): mod.DockerTransport(deploy, 'deploy')

    def test_caller_compose_and_docker_overrides_removed(self):
        with tempfile.TemporaryDirectory() as tmp:
            deploy = Path(tmp); (deploy / '.env').write_text('BangBang__AdminKey=x\nGIT_SHA=y\n', encoding='utf-8')
            with patch.dict(os.environ, {'BangBang__AdminKey':'private', 'GIT_SHA':'wrong', 'COMPOSE_FILE':'wrong', 'DOCKER_HOST':'wrong', 'BASH_ENV':'wrong'}):
                env = mod.clean_environment(deploy)
            self.assertTrue(all(k not in env for k in ('BangBang__AdminKey','GIT_SHA','COMPOSE_FILE','DOCKER_HOST','BASH_ENV')))

    def test_argument_error_does_not_echo_arbitrary_secret(self):
        parser = mod.QuietParser()
        with contextlib.redirect_stderr(io.StringIO()) as output:
            with self.assertRaises(mod.Failure): parser.parse_args(['--private-secret'])
        self.assertEqual(output.getvalue(), '')

    def test_exchange_bash_syntax(self):
        bash = Path('C:/Program Files/Git/bin/bash.exe') if os.name == 'nt' else Path('/bin/bash')
        if not bash.is_file(): self.skipTest('bash unavailable')
        result = subprocess.run([str(bash), '--noprofile', '--norc', '-n', '-c', mod.EXCHANGE], capture_output=True)
        self.assertEqual(result.returncode, 0)

    @unittest.skipUnless(os.name == 'posix', 'Requires real POSIX subprocess/filesystem')
    def test_full_cli_secure_files_repeat_runs_collision_and_uncertain_reply(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp); os.chmod(root, 0o700)
            deploy = root/'repo/deploy'; deploy.mkdir(parents=True)
            (deploy/'.env').write_text('BangBang__AdminKey=fixture-container-key\n', encoding='utf-8')
            (deploy/'docker-compose.yml').write_text('services: {}\n')
            bin_dir = root/'bin'; bin_dir.mkdir()
            fake = bin_dir/'docker'
            fake.write_text('#!'+sys.executable+'\n'+r'''
import sys,os,json
from pathlib import Path
args=sys.argv[1:]
if 'ps' in args: print('a'*64)
elif 'inspect' in args: print('[{"Source":"/custom/webroot"}]')
elif 'exec' in args:
    body=json.load(sys.stdin)
    state=Path(os.environ['FIXTURE_COUNTER'])
    n=int(state.read_text())if state.exists()else 0
    state.write_text(str(n+1))
    mode=os.environ.get('FIXTURE_MODE','ok')
    if mode=='lost':
        sys.stderr.write(json.dumps(body));sys.exit(9)
    print('409'if mode=='collision'and n==0 else '201')
else: sys.exit(10)
''', encoding='utf-8'); fake.chmod(0o700)
            env = dict(os.environ, PATH=str(bin_dir)+os.pathsep+os.environ['PATH'], FIXTURE_COUNTER=str(root/'count'))
            cmd = [sys.executable, '-B', str(ROOT/'deploy/create-beta-accounts.py'), '--deploy-dir', str(deploy), '--output-dir', str(root/'private')]
            seen = []
            for mode in ('collision', 'ok', 'lost'):
                (root/'count').unlink(missing_ok=True)
                result = subprocess.run(cmd, env=dict(env, FIXTURE_MODE=mode), capture_output=True, timeout=30)
                self.assertEqual(result.returncode, 1 if mode=='lost' else 0)
                self.assertTrue(result.stderr==b'', 'CLI must not forward raw exec stderr')
                output = Path(result.stdout.decode().strip())
                self.assertTrue(output.is_absolute() and output.is_file())
                self.assertTrue(result.stdout.decode()==str(output)+'\n')
                self.assertEqual(stat.S_IMODE(output.stat().st_mode), 0o600)
                self.assertEqual(stat.S_IMODE(output.parent.stat().st_mode), 0o700)
                self.assertEqual(stat.S_IMODE(output.parent.parent.stat().st_mode), 0o700)
                report = json.loads(output.read_text())
                self.assertEqual(len(report['accounts']), 5)
                self.assertTrue(all(r['password'].encode()not in result.stdout+result.stderr for r in report['accounts']))
                self.assertEqual(report['created'], 0 if mode=='lost' else 5)
                self.assertEqual(int((root/'count').read_text()), 1 if mode=='lost' else 6 if mode=='collision' else 5)
                if mode=='lost': self.assertEqual(report['accounts'][0]['status'], 'unknown')
                self.assertTrue(all(old!=output and old.read_bytes()==before for old,before in seen))
                seen.append((output, output.read_bytes()))
            denied = subprocess.run(cmd[:-1]+[str(root/'repo/private')], env=env, capture_output=True, timeout=15)
            self.assertEqual(denied.returncode, 2)
            self.assertTrue(denied.stdout==denied.stderr==b'')
            self.assertFalse((root/'repo/private').exists())

    @unittest.skipUnless(os.name == 'posix', 'Requires real POSIX filesystem, not Windows chmod emulation')
    def test_real_posix_journal_permissions_boundary_symlinks_and_atomic_updates(self):
        with tempfile.TemporaryDirectory() as tmp:
            base = Path(tmp) / 'private'; forbidden = Path(tmp) / 'web'; forbidden.mkdir()
            os.chmod(Path(tmp), 0o700)
            journal = mod.PrivateJournal(base, [forbidden])
            journal.write({'status':'before'}); journal.write({'status':'after'})
            self.assertEqual(stat.S_IMODE(base.stat().st_mode), 0o700)
            self.assertEqual(stat.S_IMODE(journal.directory.stat().st_mode), 0o700)
            self.assertEqual(stat.S_IMODE(journal.path.stat().st_mode), 0o600)
            self.assertEqual(json.loads(journal.path.read_text())['status'], 'after')
            self.assertEqual(len(list(journal.directory.iterdir())), 1)
            other = mod.PrivateJournal(base, [forbidden]); self.assertNotEqual(other.directory, journal.directory)
            with self.assertRaises(mod.Failure): mod.PrivateJournal(forbidden/'private', [forbidden])
            link = Path(tmp)/'link'; link.symlink_to(base, target_is_directory=True)
            with self.assertRaises(mod.Failure): mod.PrivateJournal(link, [])
            os.chmod(base, 0o755)
            with self.assertRaises(mod.Failure): mod.PrivateJournal(base, [])


if __name__ == '__main__': unittest.main(verbosity=2)
