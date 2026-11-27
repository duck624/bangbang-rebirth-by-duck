"""Hash immutable runtime assets, validating the pinned import manifest first."""
import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess

REQUIRED = ('client/www/html5/index.html', 'client/www/html5/m81314_assets_catalog.json',
            'client/www/html5/m8_garage_catalog.json', 'client/www/html5/m8_account_catalog.json',
            'client/www/html5/m81331_locale_catalog.json', 'client/www/html5/m81333_lac_skin_catalog.json',
            'client/import-manifest.json', 'content/catalog.json', 'content/skin-effects.json',
            'content/maps/source-map-catalog.json', 'content/maps/world-boss-40002.json')
TREES = ('client/www', 'content/maps', 'content/templates', 'content/public')
CONTENT_FILES = ('content/catalog.json', 'content/skin-effects.json', 'content/import-manifest.json')


def sha(path):
    digest = hashlib.sha256()
    with path.open('rb') as stream:
        for chunk in iter(lambda: stream.read(1024 * 1024), b''):
            digest.update(chunk)
    return digest.hexdigest()


def safe_path(value):
    if not isinstance(value, str) or '\\' in value or ':' in value or any(ord(c) < 32 for c in value):
        raise ValueError('Unsafe asset path')
    path = PurePosixPath(value)
    if path.is_absolute() or '..' in path.parts or str(path) != value or not path.parts:
        raise ValueError('Noncanonical asset path')
    return value


def validate_file(path):
    if path.is_symlink() or not path.is_file():
        raise ValueError('Asset links or nonfiles are not supported: ' + path.name)
    if (path.name.lower().startswith('.env') or path.suffix.lower() in
            ('.db', '.sqlite', '.sqlite3', '.pem', '.key', '.pfx', '.p12', '.dmp', '.log')
            or '__pycache__' in path.parts or path.name.lower() in ('secrets.json', 'database.local.json')):
        raise ValueError('Private/non-runtime file in asset tree: ' + path.name)


def inventory(root):
    root = root.resolve()
    if any((root / name).is_symlink() for name in ('client', 'content')):
        raise ValueError('Asset root links are not supported')
    for name in REQUIRED:
        validate_file(root / name)
    entries = {}
    seen_case = set()
    def add(file):
        validate_file(file)
        if not file.resolve().is_relative_to(root):
            raise ValueError('Asset escapes runtime root')
        relative = safe_path(file.relative_to(root).as_posix())
        if relative in entries:
            return
        if relative.lower() in seen_case:
            raise ValueError('Case-insensitive collision: ' + relative)
        seen_case.add(relative.lower())
        entries[relative] = {'path': relative, 'bytes': file.stat().st_size, 'sha256': sha(file)}
    for name in TREES:
        directory = root / name
        if directory.is_symlink() or not directory.is_dir():
            raise ValueError('Missing runtime asset tree: ' + name)
        for file in sorted(directory.rglob('*')):
            if file.is_symlink():
                raise ValueError('Nested asset symlink rejected')
            if file.is_file():
                add(file)
    if not any(name.startswith('client/www/rez/') for name in entries):
        raise ValueError('Missing art/audio assets')
    add(root / 'client/import-manifest.json')
    for name in CONTENT_FILES:
        if (root / name).exists():
            add(root / name)
    source = json.loads((root / 'client/import-manifest.json').read_text(encoding='utf-8-sig'))
    if not isinstance(source.get('files'), list) or not source['files']:
        raise ValueError('Empty import manifest')
    declared = set()
    for row in source['files']:
        relative = 'client/www/' + safe_path(row['path'])
        if relative in declared:
            raise ValueError('Duplicate import manifest path')
        declared.add(relative)
        actual = entries.get(relative)
        if not actual or actual['bytes'] != row['bytes'] or actual['sha256'] != row['sha256'].lower():
            raise ValueError('Pinned asset hash/size mismatch: ' + relative)
    # Every file copied into the release gets hashed, including supplemental files
    # not present in the historical import manifest.
    return [entries[k] for k in sorted(entries)], len(declared)


def write_bundle(root, output, revision, branch, *, copy_assets=False):
    if not re.fullmatch('[a-f0-9]{40}', revision):
        raise ValueError('Release requires the full Git SHA')
    if output.exists() or output.resolve().is_relative_to(root.resolve() / 'client') or output.resolve().is_relative_to(root.resolve() / 'content'):
        raise ValueError('Use a fresh output directory outside the runtime trees')
    entries, imported = inventory(root)
    checksums = ''.join(f"{row['sha256']}  {row['path']}\n" for row in entries)
    manifest = {
        'schemaVersion': 2, 'gitSha': revision, 'gitBranch': branch,
        'exportedAtUtc': datetime.now(timezone.utc).isoformat(), 'rehashedClient': True,
        'clientManifestEntries': imported, 'hashedFiles': len(entries),
        'clientWwwFiles': sum(r['path'].startswith('client/www/') for r in entries),
        'clientWwwBytes': sum(r['bytes'] for r in entries if r['path'].startswith('client/www/')),
        'contentFiles': sum(r['path'].startswith('content/') for r in entries),
        'contentBytes': sum(r['bytes'] for r in entries if r['path'].startswith('content/')),
        'assetSetSha256': hashlib.sha256(checksums.encode()).hexdigest(),
        'manifestOnly': not copy_assets,
    }
    output.mkdir(parents=True)
    if copy_assets:
        for row in entries:
            target = output / row['path']
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(root / row['path'], target)
            if sha(target) != row['sha256']:
                raise ValueError('Copied file changed during export')
    (output / 'release-checksums.sha256').write_text(checksums, encoding='utf-8', newline='\n')
    (output / 'release-manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8', newline='\n')
    return manifest


def clean_revision(root):
    # Never label uncommitted runtime/tool code as the published HEAD.
    status = subprocess.check_output(['git', '-C', str(root), 'status', '--porcelain'], text=True)
    if status.strip():
        raise ValueError('Commit reviewed changes before preparing a SHA-bound release')
    revision = subprocess.check_output(['git', '-C', str(root), 'rev-parse', 'HEAD'], text=True).strip()
    branch = subprocess.check_output(['git', '-C', str(root), 'branch', '--show-current'], text=True).strip()
    return revision, branch


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root', type=Path, default=Path(__file__).resolve().parents[1])
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--copy-assets', action='store_true')
    args = parser.parse_args()
    revision, branch = clean_revision(args.root)
    print(json.dumps(write_bundle(args.root, args.output, revision, branch, copy_assets=args.copy_assets)))


if __name__ == '__main__':
    main()
