"""Deterministic operator-tool tests; no VPS, personal DB, or Docker mutation."""
import copy
import importlib.util
import json
import math
from pathlib import Path
import sys
import tempfile
import types
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
import release_assets as assets


def load(name, file):
    spec = importlib.util.spec_from_file_location(name, file)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


perf = load('perf', ROOT / 'deploy/collect-performance.py')


def metric(tick=10, p99=3, uptime=20):
    value = {'uptimeSeconds': uptime, 'rooms': dict.fromkeys(perf.ROOM_FIELDS, 0),
             'process': dict.fromkeys(perf.PROCESS_FIELDS, 0), 'ticks': {}, 'guardLockOutside': {}, 'sockets': {}}
    for group, field in perf.COUNTERS.values():
        value[group][field] = tick
    for group, field in perf.LATENCIES.values():
        value[group][field] = dict(avgMs=1, p50Ms=1, p95Ms=2, p99Ms=p99, maxMs=p99 + 1, samples=1024)
    value['rooms'].update(activeMatches=2, connectedHumans=10, activeBots=10, totalPendingQueueBytes=42)
    value['process'].update(cpuCores=2, cpuPercent=12, workingSetMb=150)
    return value


def sample(value, runtime='app-a', at='2026-11-28T01:00:00Z'):
    return {'atUtc': at, 'runtime': runtime, 'metrics': perf.sanitize(value)}


class PerformanceChecks(unittest.TestCase):
    def test_window_statistics_are_not_averaged(self):
        rows = [sample(metric(p99=100)), sample(metric(tick=14, p99=3, uptime=30))]
        result = perf.summarize(rows)
        self.assertEqual(100, result['maxObservedWindowStatisticsMs']['tickTotal']['p99Ms'])
        self.assertEqual(4, result['observedCounterDeltas']['totalTicks'])
        self.assertEqual(10, result['observedPeaks']['rooms.activeBots'])
        self.assertEqual(42, result['observedPeaks']['rooms.totalPendingQueueBytes'])
        self.assertIn('không phải percentile toàn phiên', perf.markdown(result, rows))

    def test_restarts_and_missing_windows(self):
        rows = [sample(metric(tick=90)), sample(metric(tick=5), runtime='app-b'),
                sample(metric(tick=9, uptime=24), runtime='app-b')]
        result = perf.summarize(rows)
        self.assertEqual(2, result['runtimeSegments'])
        self.assertEqual(4, result['observedCounterDeltas']['sendTimeouts'])
        self.assertEqual(2, perf.summarize([sample(metric(90)), sample(metric(1, uptime=1))])['runtimeSegments'])
        empty = metric()
        for g, f in perf.LATENCIES.values():
            empty[g][f]['samples'] = 0
        self.assertIsNone(perf.summarize([sample(empty)])['maxObservedWindowStatisticsMs']['tickTotal']['p99Ms'])

    def test_invalid_numeric_and_unknown_fields(self):
        for invalid in (True, -1, math.nan, math.inf, '1'):
            value = metric()
            value['ticks']['totalTicks'] = invalid
            with self.assertRaises(perf.Failure):
                perf.sanitize(value)
        value = metric()
        value['privateConnection'] = 'DO-NOT-EXPORT'
        self.assertNotIn('DO-NOT-EXPORT', json.dumps(perf.sanitize(value)))
        value['ticks']['totalMs']['p95Ms'] = 999
        with self.assertRaises(perf.Failure):
            perf.sanitize(value)

    def test_chunked_http_and_denial_redaction(self):
        raw = json.dumps(metric()).encode()
        response = b'HTTP/1.1 200 OK\r\nTransfer-Encoding: chunked\r\n\r\n' + f'{len(raw):x}\r\n'.encode() + raw + b'\r\n0\r\n\r\n'
        self.assertEqual(10, perf.parse_http(response)['ticks']['totalTicks'])
        with self.assertRaises(perf.Failure) as error:
            perf.parse_http(b'HTTP/1.1 401 Unauthorized\r\nContent-Length: 6\r\n\r\nSECRET')
        self.assertNotIn('SECRET', str(error.exception))

    def test_loopback_only(self):
        for url in ('https://127.0.0.1:5091', 'http://example.com:5091', 'http://localhost:5091',
                    'http://127.0.0.1:5091/path', 'http://user:pass@127.0.0.1:5091', 'http://127.0.0.1:5091?token=secret'):
            with self.assertRaises(perf.Failure):
                perf.LoopbackReader(url, 'synthetic-test-key-1234')
        perf.LoopbackReader('http://127.0.0.1:5091', 'synthetic-test-key-1234')

    def test_compose_env_and_exact_single_runtime(self):
        with tempfile.TemporaryDirectory() as temp:
            path = Path(temp)
            (path / '.env').write_text('GIT_SHA=fixture\nBangBang__AdminKey=fixture\n', encoding='utf-8')
            with patch.dict(perf.os.environ, {'GIT_SHA': 'wrong', 'BangBang__AdminKey': 'DO-NOT-EXPORT', 'COMPOSE_FILE': 'wrong'}):
                reader = perf.DockerReader(path, 'deploy')
            self.assertNotIn('GIT_SHA', reader.env)
            self.assertNotIn('BangBang__AdminKey', reader.env)
            self.assertNotIn('COMPOSE_FILE', reader.env)
            rows = iter([b'a' * 64, b'HTTP/1.1 200 OK\r\nConnection: close\r\n\r\n' + json.dumps(metric()).encode(), b'b' * 64])
            reader.command = lambda args: next(rows)
            with self.assertRaises(perf.Failure):
                reader.read()

    def test_collection_and_partial_report_no_raw_errors(self):
        class Broken:
            def read(self):
                raise Exception('SECRET')
        with tempfile.TemporaryDirectory() as temp:
            target = Path(temp) / 'report'
            with patch.object(perf.time, 'sleep'):
                self.assertEqual(1, perf.collect(Broken(), target, 5, 1))
            report = json.loads((target / 'summary.json').read_text(encoding='utf-8'))
            self.assertEqual(3, report['failedSamples'])
            for p in target.iterdir():
                self.assertNotIn('SECRET', p.read_text(encoding='utf-8'))
            with self.assertRaises(FileExistsError):
                perf.collect(Broken(), target, 5, 1)

    def test_interrupted_report_is_retained(self):
        class Interrupt:
            def read(self):
                raise KeyboardInterrupt()
        with tempfile.TemporaryDirectory() as temp:
            target = Path(temp) / 'report'
            self.assertEqual(130, perf.collect(Interrupt(), target, 5, 1))
            self.assertTrue(json.loads((target / 'summary.json').read_text(encoding='utf-8'))['interrupted'])


class AssetChecks(unittest.TestCase):
    def make_source(self, root):
        for name in assets.REQUIRED:
            file = root / name
            file.parent.mkdir(parents=True, exist_ok=True)
            file.write_text('{}', encoding='utf-8')
        for name in assets.TREES:
            (root / name).mkdir(parents=True, exist_ok=True)
        art = root / 'client/www/rez/icon.bin'
        art.parent.mkdir(parents=True)
        art.write_bytes(b'actual-image-fixture')
        # Supplemental files get included even when the import manifest has fewer rows.
        supplemental = root / 'client/www/html5/extra.bin'
        supplemental.write_bytes(b'supplemental')
        (root / 'client/import-manifest.json').write_text(json.dumps({'files': [
            {'path': 'rez/icon.bin', 'bytes': art.stat().st_size, 'sha256': assets.sha(art)}]}), encoding='utf-8')

    def test_all_files_rehashed_and_metadata_reuses_exact_bytes(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp) / 'repo'
            self.make_source(root)
            original = {p: p.read_bytes() for p in root.rglob('*') if p.is_file()}
            metadata = Path(temp) / 'metadata'
            first = assets.write_bundle(root, metadata, 'a' * 40, 'fixture')
            checks = (metadata / 'release-checksums.sha256').read_text()
            self.assertIn('client/www/html5/extra.bin', checks)
            self.assertTrue(first['manifestOnly'])
            self.assertFalse((metadata / 'client').exists())
            second = assets.write_bundle(root, Path(temp) / 'full', 'b' * 40, 'fixture', copy_assets=True)
            self.assertEqual(first['assetSetSha256'], second['assetSetSha256'])
            self.assertEqual('b' * 40, second['gitSha'])
            self.assertEqual(original, {p: p.read_bytes() for p in root.rglob('*') if p.is_file()})
            with self.assertRaises(ValueError):
                assets.write_bundle(root, metadata, 'a' * 40, 'fixture')

    def test_tamper_secret_and_traversal_rejected(self):
        with tempfile.TemporaryDirectory() as temp:
            root = Path(temp)
            self.make_source(root)
            target = root / 'client/www/rez/icon.bin'
            target.write_bytes(b'wrong-but-same-size!!')
            with self.assertRaisesRegex(ValueError, 'hash/size'):
                assets.inventory(root)
            target.write_bytes(b'actual-image-fixture')
            (root / 'client/www/.env').write_text('SECRET')
            with self.assertRaisesRegex(ValueError, 'Private'):
                assets.inventory(root)
        for path in ('../secret', '/etc/passwd', 'a\\b', 'C:/secret', 'a/../b', 'a\nb', './a', ''):
            with self.assertRaises(ValueError):
                assets.safe_path(path)


class SkinBundleChecks(unittest.TestCase):
    def test_bundle_exact_sha_and_tamper_guards(self):
        # fcntl exists on the target Linux host; Windows tests never acquire a real lock.
        with patch.dict(sys.modules, {'fcntl': types.SimpleNamespace(LOCK_EX=1, LOCK_NB=2, flock=lambda *a: None)}):
            skins = load('skins', ROOT / 'deploy/grant-full-skins.py')
        with tempfile.TemporaryDirectory() as temp:
            bundle = Path(temp)
            skins.HERE = bundle
            for name in ('grant-full-skins.py', 'README.md', 'tool/BangBang.Migration.dll'):
                p = bundle / name
                p.parent.mkdir(parents=True, exist_ok=True)
                p.write_bytes(name.encode())
            files = {p.relative_to(bundle).as_posix(): assets.sha(p) for p in bundle.rglob('*') if p.is_file()}
            manifest = bundle / 'bundle-manifest.json'
            manifest.write_text(json.dumps({'sourceCommit': 'a' * 40, 'files': files}))
            skins.check_bundle()
            self.assertEqual('a' * 40, skins.SHA)
            (bundle / 'README.md').write_bytes(b'tampered')
            with self.assertRaises(skins.Failure):
                skins.check_bundle()
            manifest.write_text(json.dumps({'sourceCommit': 'short', 'files': files}))
            with self.assertRaises(skins.Failure):
                skins.check_bundle()
            manifest.write_text(json.dumps({'sourceCommit': 'a' * 40, 'files': {'../escape': 'a' * 64}}))
            with self.assertRaises(skins.Failure):
                skins.check_bundle()


if __name__ == '__main__':
    unittest.main(testRunner=unittest.TextTestRunner(stream=sys.stdout))
