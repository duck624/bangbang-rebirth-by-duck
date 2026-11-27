#!/usr/bin/env python3
"""Read-only, internal metric sampling. Python 3.9+, standard library only."""
import argparse
from datetime import datetime, timezone
import http.client
import io
import json
import math
import os
from pathlib import Path
import re
import subprocess
import sys
import time
import urllib.request
from urllib.parse import urlsplit

LATENCIES = {
    'tickTotal': ('ticks', 'totalMs'),
    'simulation': ('ticks', 'simulationMs'),
    'presentation': ('ticks', 'presentationMs'),
    'perMatch': ('ticks', 'perMatchMs'),
    'lateness': ('ticks', 'latenessMs'),
    'outsideLockWait': ('guardLockOutside', 'lockWaitMs'),
    'outsideLockHold': ('guardLockOutside', 'lockHoldMs'),
    'dbInsideLock': ('guardLockOutside', 'dbInsideLockMs'),
    'dbOutsideLock': ('guardLockOutside', 'dbOutsideLockMs'),
}
COUNTERS = {
    'totalTicks': ('ticks', 'totalTicks'),
    'over20MsCount': ('ticks', 'over20MsCount'),
    'lockedCalls': ('guardLockOutside', 'lockedCalls'),
    'unlockedDbCalls': ('guardLockOutside', 'unlockedDbCalls'),
    'holdOver5MsCount': ('guardLockOutside', 'holdOver5MsCount'),
    **{k: ('sockets', k) for k in ('connects', 'disconnects', 'sendTimeouts', 'rateExceeded')},
    **{k: ('process', k) for k in ('gen0', 'gen1', 'gen2')},
}
ROOM_FIELDS = ('connectedHumans', 'reservedHumanSlots', 'waitingRooms', 'selectingRooms',
               'activeMatches', 'postMatchRooms', 'activeBots', 'totalPendingQueueBytes')
PROCESS_FIELDS = ('cpuCores', 'cpuPercent', 'allocKbPerSec', 'workingSetMb', 'gcHeapMb')
HTTP_EXCHANGE = r'''
set -eu
test "${#BangBang__AdminKey}" -ge 16
exec 3<>/dev/tcp/127.0.0.1/5091
printf 'GET /api/admin/ops/metrics HTTP/1.1\r\nHost: localhost\r\nX-Admin-Key: %s\r\nConnection: close\r\n\r\n' "$BangBang__AdminKey" >&3
cat <&3
'''


class Failure(Exception):
    pass


def number(value, *, integer=False):
    if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value) or value < 0:
        raise Failure('Metric phải là số hữu hạn không âm.')
    if integer and int(value) != value:
        raise Failure('Metric đếm phải là số nguyên.')
    return value


def sanitize(value):
    """Allowlist numeric metrics; never persist arbitrary API fields or raw errors."""
    out = {'uptimeSeconds': number(value['uptimeSeconds']), 'rooms': {}, 'process': {}}
    for key in ROOM_FIELDS:
        out['rooms'][key] = number(value['rooms'][key], integer=True)
    for key in PROCESS_FIELDS:
        out['process'][key] = number(value['process'][key])
    for group, field in COUNTERS.values():
        out.setdefault(group, {})[field] = number(value[group][field], integer=True)
    for group, field in LATENCIES.values():
        row = value[group][field]
        clean = {k: number(row[k]) for k in ('avgMs', 'p50Ms', 'p95Ms', 'p99Ms', 'maxMs')}
        clean['samples'] = number(row['samples'], integer=True)
        if not clean['p50Ms'] <= clean['p95Ms'] <= clean['p99Ms'] <= clean['maxMs']:
            raise Failure('Thứ tự percentile không hợp lệ.')
        out.setdefault(group, {})[field] = clean
    return out


def parse_http(raw):
    if len(raw) > 2 * 1024 * 1024:
        raise Failure('Phản hồi metric quá lớn.')
    class Socket:
        def makefile(self, *args, **kwargs):
            return io.BytesIO(raw)
    response = http.client.HTTPResponse(Socket())
    response.begin()
    if response.status != 200:
        raise Failure('Metric bị từ chối: HTTP ' + str(response.status))
    return json.loads(response.read())


def compose_environment(deploy):
    env = dict(os.environ)
    # Host shell must not silently override the VPS compose .env.
    for line in (deploy / '.env').read_text(encoding='utf-8').splitlines():
        key = line.split('=', 1)[0].strip()
        if re.fullmatch(r'[A-Za-z_][A-Za-z0-9_]*', key):
            env.pop(key, None)
    for key in list(env):
        if key.startswith('COMPOSE_'):
            env.pop(key, None)
    return env


class DockerReader:
    def __init__(self, deploy, project):
        self.deploy = Path(deploy).resolve()
        self.env = compose_environment(self.deploy)
        self.prefix = ['docker', 'compose', '--project-name', project, '--project-directory', str(self.deploy),
                       '--env-file', str(self.deploy / '.env'), '-f', str(self.deploy / 'docker-compose.yml')]

    def command(self, args):
        result = subprocess.run(args, cwd=self.deploy, env=self.env, stdout=subprocess.PIPE,
                                stderr=subprocess.PIPE, timeout=12, check=False)
        if result.returncode:
            raise Failure('Không đọc được metric nội bộ (Docker exit ' + str(result.returncode) + ').')
        return result.stdout

    def read(self):
        # Capture container identity on both sides so a recreate cannot join two runtimes.
        before = self.command(self.prefix + ['ps', '-q', 'app']).decode().strip().splitlines()
        if len(before) != 1 or not re.fullmatch('[a-f0-9]{12,64}', before[0]):
            raise Failure('Cần đúng một container app đang chạy.')
        value = parse_http(self.command(self.prefix + ['exec', '-T', 'app', 'bash', '-ceu', HTTP_EXCHANGE]))
        after = self.command(self.prefix + ['ps', '-q', 'app']).decode().strip().splitlines()
        if before != after:
            raise Failure('App vừa recreate trong lúc đọc; mẫu này bị loại.')
        return value, before[0]


class LoopbackReader:
    """Local development/isolated integration tests only; no public/admin route exposure."""
    def __init__(self, base, key):
        url = urlsplit(base)
        if (url.scheme != 'http' or url.hostname not in ('127.0.0.1', '::1') or not url.port
                or url.username or url.password or url.path not in ('', '/') or url.query or url.fragment):
            raise Failure('--local-url chỉ nhận HTTP loopback tường minh kèm port.')
        if len(key) < 16 or '\r' in key or '\n' in key:
            raise Failure('Thiếu admin key thử nghiệm trong biến môi trường.')
        self.url = base.rstrip('/') + '/api/admin/ops/metrics'
        self.key = key
        class NoRedirect(urllib.request.HTTPRedirectHandler):
            def redirect_request(self, *args, **kwargs):
                raise Failure('Không theo redirect của endpoint quản trị.')
        self.opener = urllib.request.build_opener(urllib.request.ProxyHandler({}), NoRedirect())

    def read(self):
        request = urllib.request.Request(self.url, headers={'X-Admin-Key': self.key})
        with self.opener.open(request, timeout=10) as response:
            raw = response.read(2 * 1024 * 1024 + 1)
        if len(raw) > 2 * 1024 * 1024:
            raise Failure('Phản hồi metric quá lớn.')
        return json.loads(raw), 'loopback-development'


def summarize(records):
    samples = [r for r in records if 'metrics' in r]
    errors = len(records) - len(samples)
    totals = dict.fromkeys(COUNTERS, 0)
    segments, previous = 0, None
    for row in samples:
        m = row['metrics']
        fresh = (previous is None or row['runtime'] != previous['runtime']
                 or m['uptimeSeconds'] < previous['metrics']['uptimeSeconds']
                 or any(m[g][f] < previous['metrics'][g][f] for g, f in COUNTERS.values()))
        if fresh:
            segments += 1
        else:
            for key, (group, field) in COUNTERS.items():
                totals[key] += m[group][field] - previous['metrics'][group][field]
        previous = row
    windows = {}
    for label, (group, field) in LATENCIES.items():
        rows = [r for r in samples if r['metrics'][group][field]['samples'] > 0]
        windows[label] = {
            'observationsWithSamples': len(rows),
            **{key: max((r['metrics'][group][field][key] for r in rows), default=None)
               for key in ('avgMs', 'p50Ms', 'p95Ms', 'p99Ms', 'maxMs')},
            'worstP99AtUtc': max(rows, key=lambda r: r['metrics'][group][field]['p99Ms'])['atUtc'] if rows else None,
        }
    peak_fields = {'rooms.' + k: ('rooms', k) for k in ROOM_FIELDS}
    peak_fields.update({'process.' + k: ('process', k) for k in PROCESS_FIELDS})
    peaks = {label: max((r['metrics'][g][f] for r in samples), default=None)
             for label, (g, f) in peak_fields.items()}
    return {'schemaVersion': 1, 'successfulSamples': len(samples), 'failedSamples': errors,
            'runtimeSegments': segments, 'observedCounterDeltas': totals,
            'maxObservedWindowStatisticsMs': windows, 'observedPeaks': peaks,
            'notes': [
                'Percentile là cửa sổ rolling tối đa 1024 mẫu backend, không phải percentile toàn phiên.',
                'Cửa sổ có thể gồm dữ liệu trước lúc bắt đầu đo; DB ít hoạt động có thể giữ mẫu cũ rất lâu.',
                'Không cộng số mẫu cửa sổ chồng nhau và không lấy trung bình p95/p99.',
                'Delta chỉ tính giữa hai mẫu cùng runtime, không cộng counter lifetime đầu mỗi segment.',
                'DB là thời gian thao tác Outside có truy cập DB, không phải log mọi SQL hoặc PG lock wait.',
                'Lock wait/hold đo Outside guard; tick tổng có thể còn chờ khóa chưa tách riêng.',
                'Queue là byte chờ tại lúc lấy mẫu, không gồm toàn bộ byte đang gửi hoặc đỉnh giữa các mẫu.',
                'CPU chuẩn hóa theo cpuCores .NET; cần đối chiếu quota container, không suy ra từ CPU host.',
            ]}


def markdown(report, records):
    lines = ['# Báo cáo hiệu năng trận', '',
             f"Mẫu thành công: {report['successfulSamples']}; lỗi: {report['failedSamples']}; runtime segment: {report['runtimeSegments']}.", '',
             'Các p95/p99 dưới đây là **giá trị lớn nhất của các cửa sổ đã quan sát**, không phải percentile toàn phiên.', '',
             '| Nhóm | p95 ms | p99 ms | max ms | Cửa sổ có mẫu |', '| --- | ---: | ---: | ---: | ---: |']
    for label, row in report['maxObservedWindowStatisticsMs'].items():
        lines.append(f"| {label} | {row['p95Ms']} | {row['p99Ms']} | {row['maxMs']} | {row['observationsWithSamples']} |")
    lines += ['', '## Đỉnh quan sát và counter tăng trong lúc đo', '', '```json',
              json.dumps({'peaks': report['observedPeaks'], 'deltas': report['observedCounterDeltas']}, indent=2), '```', '',
              '## Mốc tick p99 cao nhất', '']
    rows = [r for r in records if 'metrics' in r and r['metrics']['ticks']['totalMs']['samples'] > 0]
    if rows:
        worst = max(rows, key=lambda r: r['metrics']['ticks']['totalMs']['p99Ms'])
        lines += ['Cùng mẫu đo này (số phòng/người/bot, CPU/RAM, queue, lock/DB và socket):', '',
                  '```json', json.dumps(worst, ensure_ascii=False, indent=2), '```']
    lines += ['', '## Giới hạn diễn giải', ''] + ['- ' + note for note in report['notes']]
    lines += ['', 'Không tự kết luận nguyên nhân hoặc thay gameplay từ số đo. Giữ samples.jsonl để đối chiếu các mốc khựng.', '']
    return '\n'.join(lines)


def collect(reader, out, duration, interval):
    out.mkdir(mode=0o700, parents=True, exist_ok=False)
    records, failures, interrupted = [], 0, False
    start = time.monotonic()
    deadline = start + duration
    next_sample = start
    try:
        with (out / 'samples.jsonl').open('x', encoding='utf-8', newline='\n') as stream:
            while True:
                request_start = time.monotonic()
                record = {'requestStartedAtUtc': datetime.now(timezone.utc).isoformat(),
                          'elapsedSeconds': round(time.monotonic() - start, 3)}
                try:
                    raw, runtime = reader.read()
                    record.update(runtime=runtime, metrics=sanitize(raw))
                    failures = 0
                except Exception:
                    # No stderr, response body, headers, URLs, key or credentials in report.
                    record['error'] = 'metric_unavailable_or_invalid'
                    failures += 1
                record['atUtc'] = datetime.now(timezone.utc).isoformat()
                record['requestMs'] = round((time.monotonic() - request_start) * 1000, 3)
                records.append(record)
                stream.write(json.dumps(record, ensure_ascii=False, allow_nan=False) + '\n')
                stream.flush()
                if failures >= 3 or time.monotonic() >= deadline:
                    break
                next_sample += interval
                # Slow requests never cause a burst of catch-up admin requests.
                next_sample = max(next_sample, time.monotonic())
                time.sleep(max(0, min(next_sample, deadline) - time.monotonic()))
    except KeyboardInterrupt:
        interrupted = True
    report = summarize(records)
    report.update(maxCollectionRequestMs=max((r['requestMs'] for r in records), default=None),
                  interrupted=interrupted, requestedDurationSeconds=duration,
                  intervalSeconds=interval, elapsedSeconds=round(time.monotonic() - start, 3))
    (out / 'summary.json').write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
    (out / 'report.md').write_text(markdown(report, records), encoding='utf-8')
    return 130 if interrupted else (1 if report['failedSamples'] or not report['successfulSamples'] else 0)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--duration-seconds', type=int, default=180)
    parser.add_argument('--interval-seconds', type=int, default=5)
    parser.add_argument('--deploy-dir', type=Path, default=Path(__file__).resolve().parent)
    parser.add_argument('--project-name', default='deploy')
    parser.add_argument('--local-url', help='Chỉ dành cho kiểm thử backend loopback, dùng BANGBANG_METRICS_TEST_KEY')
    args = parser.parse_args()
    if not 1 <= args.duration_seconds <= 3600 or not 1 <= args.interval_seconds <= 60:
        parser.error('Duration 1..3600 giây; interval 1..60 giây.')
    if not re.fullmatch('[a-z0-9][a-z0-9_-]*', args.project_name):
        parser.error('Compose project không hợp lệ.')
    reader = (LoopbackReader(args.local_url, os.environ.get('BANGBANG_METRICS_TEST_KEY', '')) if args.local_url
              else DockerReader(args.deploy_dir, args.project_name))
    return collect(reader, args.output, args.duration_seconds, args.interval_seconds)


if __name__ == '__main__':
    try:
        sys.exit(main())
    except KeyboardInterrupt:
        sys.exit(130)
    except Exception:
        print('ERROR: Không thu thập được báo cáo. Kiểm tra đường dẫn mới, app/Compose và quyền nội bộ; không gửi secret.', file=sys.stderr)
        sys.exit(1)
