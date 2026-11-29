"""Real internal API + unchanged password hasher, isolated SQLite + test key.
Docker exec is replaced by local Bash, running the SAME loopback exchange body.
No production connection, credentials in argv, skin grant, app restart or real users.
"""
import contextlib
import importlib.util
import io
import json
import os
from pathlib import Path
import secrets
import socket
import sqlite3
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.request
from unittest.mock import patch

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location('batch_live', ROOT/'deploy/create-beta-accounts.py')
mod = importlib.util.module_from_spec(spec); spec.loader.exec_module(mod)


class Journal:
    def __init__(self, path): self.path, self.value = path, None
    def write(self, report): self.value = json.loads(json.dumps(report))


def check(value, label):
    if not value: raise AssertionError(label)  # Never dump credentials on failure.


def main():
    dll = Path(sys.argv[1]).resolve()
    bash = Path('C:/Program Files/Git/bin/bash.exe') if os.name == 'nt' else Path('/bin/bash')
    check(dll.is_file() and bash.is_file(), 'test binaries required')
    with tempfile.TemporaryDirectory(prefix='bb-batch-api-') as tmp:
        tmp = Path(tmp); data = tmp/'data'; key = secrets.token_urlsafe(32)
        with socket.socket() as listener:
            listener.bind(('127.0.0.1', 0)); port = listener.getsockname()[1]
        url = f'http://127.0.0.1:{port}'
        env = dict(os.environ)
        for name in list(env):
            if name.startswith(('BangBang__', 'ConnectionStrings__', 'BANGBANG_POSTGRES_')):
                env.pop(name, None)
        env.update(BangBang__Storage__Provider='Sqlite', BangBang__AdminKey=key,
            BangBang__Beta__AllowRegistration='false', DOTNET_CLI_TELEMETRY_OPTOUT='1')
        logs = tmp/'server.log'
        with logs.open('wb') as output:
            server = subprocess.Popen(['dotnet', str(dll), '--urls', url, '--environment', 'Development',
                '--contentRoot', str(ROOT/'src/BangBang.Server'), '--BangBang:DataRoot', str(data),
                '--BangBang:Proxy:RequireHttpsInProduction', 'false'], cwd=ROOT, env=env, stdout=output, stderr=output)
            try:
                for _ in range(100):
                    if server.poll() is not None: raise AssertionError('isolated server exited')
                    try:
                        urllib.request.urlopen(url+'/health', timeout=1).close(); break
                    except (OSError, urllib.error.URLError): time.sleep(.1)
                else: raise AssertionError('isolated server not ready')
                def post(route, body, admin=False):
                    headers = {'Content-Type':'application/json'}
                    if admin: headers['X-Admin-Key'] = key
                    request = urllib.request.Request(url+route, data=json.dumps(body).encode(), headers=headers)
                    try:
                        with urllib.request.urlopen(request, timeout=10) as response: return response.status, response.headers
                    except urllib.error.HTTPError as error: error.close(); return error.code, error.headers
                old_name, old_password = 'tk_00000000', secrets.token_urlsafe(24)
                code, headers = post('/api/admin/accounts', {'username':old_name,'password':old_password}, True)
                check(code == 201 and not headers.get('Set-Cookie'), 'admin create must not sign in')
                database = data/'bangbang-csharp.sqlite3'
                def existing():
                    with contextlib.closing(sqlite3.connect(database)) as db:
                        return (db.execute('SELECT * FROM users WHERE username=?', (old_name,)).fetchone(),
                            db.execute('SELECT * FROM profiles WHERE username=?', (old_name,)).fetchone())
                before = existing()
                check(post('/api/auth/register', {'username':'public_disabled','password':secrets.token_urlsafe(24)})[0] == 403,
                    'public registration remains closed')
                journal = Journal(tmp/'credentials-not-written-test-memory.json')
                transport = object.__new__(mod.DockerTransport)
                transport.docker = ['docker']; transport.container = 'test-only'
                calls = []
                def local_exec(args, body=None):
                    check(args[1:3] == ['exec','-i'], 'only running exec allowed')
                    request = json.loads(body); calls.append(request)
                    check(request['password'] not in ' '.join(args) and key not in ' '.join(args), 'no credentials in argv')
                    check(any(r['username']==request['username'] and r['password']==request['password'] and r['status']=='in_flight'
                        for r in journal.value['accounts']), 'credentials persisted before HTTP request')
                    shell_env = dict(os.environ)
                    for name in ('BASH_ENV','ENV','SHELLOPTS','BASHOPTS'): shell_env.pop(name, None)
                    shell_env['BangBang__AdminKey'] = key
                    exchange = args[-1].replace('/5091', '/'+str(port))
                    check('/5091' not in exchange and '/'+str(port) in exchange, 'test must target its isolated listener only')
                    result = subprocess.run([str(bash), '--noprofile','--norc','-eu','-c', exchange],
                        input=body, stdout=subprocess.PIPE, stderr=subprocess.PIPE, env=shell_env, timeout=20)
                    check(result.returncode == 0, 'actual Bash exchange failed')
                    return result.stdout
                transport.command = local_exec
                original_hex = mod.secrets.token_hex; names = iter(['00000000'])
                def name_once(n): return next(names, None) or original_hex(n)
                stdout, stderr = io.StringIO(), io.StringIO()
                with patch.object(mod.secrets, 'token_hex', name_once), contextlib.redirect_stdout(stdout), contextlib.redirect_stderr(stderr):
                    result = mod.run_batch(transport, journal, lambda p: print(p, flush=True))
                check(result == 0 and journal.value['created'] == 5 and len(calls) == 6, 'five accounts with one actual409retry')
                check(stdout.getvalue() == str(journal.path)+'\n' and stderr.getvalue() == '', 'only result path printed')
                check(existing() == before, 'existing account hash/profile unchanged')
                credentials = journal.value['accounts']
                with contextlib.closing(sqlite3.connect(database)) as db:
                    check(db.execute('SELECT count(*) FROM users').fetchone()[0] == 6, 'exactly five new accounts')
                    hashes = [db.execute('SELECT password_hash FROM users WHERE username=?', (r['username'],)).fetchone()[0] for r in credentials]
                check(len(set(hashes)) == 5 and all(h.startswith('pbkdf2-sha512:210000:') for h in hashes), 'existing password hasher and independent salts')
                for row, encoded in zip(credentials, hashes):
                    check(row['password'] not in encoded, 'database stores no plaintext password')
                    check(post('/api/auth/login', {'username':row['username'],'password':row['password']})[0] == 200, 'new password authenticates')
                check(post('/api/auth/login', {'username':old_name,'password':old_password})[0] == 200, 'old password remains valid')
                check(post('/api/auth/register', {'username':'still_disabled','password':secrets.token_urlsafe(24)})[0] == 403, 'public registration stays off after batch')
                check(server.poll() is None, 'same app process remains running')
                raw_log = logs.read_bytes()
                check(all(value.encode() not in raw_log for value in [key,old_password]+[r['password'] for r in calls]), 'no passwords/admin key in application log')
                print('PASS isolated live API: 5 new accounts, actual409retry, unchanged PBKDF2 hashes/login, old account preserved, public403, same app process; no secret output/logging. Docker bridge mocked; Bash exchange real.')
            finally:
                server.terminate()
                try: server.wait(timeout=10)
                except subprocess.TimeoutExpired: server.kill(); server.wait(timeout=10)
    return 0


if __name__ == '__main__': sys.exit(main())
