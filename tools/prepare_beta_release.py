#!/usr/bin/env python3
"""Prepare a local SHA-bound operations handoff; never deploy or run grants."""
import argparse
import json
import os
import re
from pathlib import Path
import shutil
import subprocess
import tarfile

from release_assets import clean_revision, sha, validate_file, write_bundle


def prepare(root, output, copy_assets=False, previous_commit=None):
    root = root.resolve()
    output = output.resolve()
    revision, branch = clean_revision(root)
    if previous_commit is not None and not re.fullmatch('[a-f0-9]{40}', previous_commit):
        raise ValueError('Previous commit must be the full trusted Git SHA')
    baseline = previous_commit or subprocess.check_output(['git', '-C', str(root), 'merge-base', 'HEAD', 'main'], text=True).strip()
    subprocess.run(['git', '-C', str(root), 'merge-base', '--is-ancestor', baseline, revision], check=True)
    changed = subprocess.check_output(['git', '-C', str(root), 'diff', '--name-only', baseline, revision], text=True).splitlines()
    if output.exists() or output.is_relative_to(root / 'src') or output.is_relative_to(root / 'client') or output.is_relative_to(root / 'content'):
        raise ValueError('Use a fresh output directory outside runtime/source trees')
    output.mkdir(parents=True)
    assets = write_bundle(root, output / 'assets', revision, branch, copy_assets=copy_assets)
    bundle = output / ('bangbang-full-skins-' + revision[:12])
    bundle.mkdir()
    shutil.copyfile(root / 'deploy/grant-full-skins.py', bundle / 'grant-full-skins.py')
    shutil.copyfile(root / 'docs/FULL-SKINS-TOOL.md', bundle / 'README.md')
    env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_CLI_HOME=str(root / '.dotnet'))
    result = subprocess.run(['dotnet', 'publish', str(root / 'tools/BangBang.Migration/BangBang.Migration.csproj'),
                             '-c', 'Release', '--no-restore', '-o', str(bundle / 'tool')], cwd=root, env=env,
                            stdout=subprocess.PIPE, stderr=subprocess.STDOUT, check=False)
    if result.returncode:
        raise RuntimeError('Migration CLI publish failed; no handoff-manifest written')
    # HEAD must still be the reviewed commit after the potentially long publish/hash.
    if clean_revision(root)[0] != revision:
        raise RuntimeError('Source changed during release preparation')
    files = {}
    for file in sorted(bundle.rglob('*')):
        if file.is_file():
            validate_file(file)
            files[file.relative_to(bundle).as_posix()] = sha(file)
    (bundle / 'bundle-manifest.json').write_text(json.dumps({'schemaVersion': 1, 'sourceCommit': revision,
                                                           'files': files}, indent=2) + '\n', encoding='utf-8', newline='\n')
    archive = bundle.with_suffix('.tar.gz')
    with tarfile.open(archive, 'w:gz') as tar:
        for file in sorted(bundle.rglob('*')):
            info = tar.gettarinfo(str(file), arcname=bundle.name + '/' + file.relative_to(bundle).as_posix())
            info.uid = info.gid = 0
            info.uname = info.gname = ''
            info.mode = 0o755 if file.is_dir() else 0o644
            if file.is_file():
                with file.open('rb') as stream:
                    tar.addfile(info, stream)
            elif file.is_dir():
                tar.addfile(info)
            else:
                raise ValueError('Nonregular file in tool package')
    archive.with_name(archive.name + '.sha256').write_text(sha(archive) + '  ' + archive.name + '\n', encoding='ascii', newline='\n')
    shutil.copyfile(root / 'docs/BETA-RELEASE-PERFORMANCE.md', output / 'DEPLOY-HANDOFF.md')
    # Backend wwwroot overrides ship in the app image, not the vendor asset mount.
    override_files = sorted((root / 'src/BangBang.Server/wwwroot').rglob('*'))
    override_files += sorted((root / 'client/reference').glob('*.json'))
    source_lines = ''.join(sha(f) + '  ' + f.relative_to(root).as_posix() + '\n' for f in override_files if f.is_file())
    (output / 'server-source-checksums.sha256').write_text(source_lines, encoding='utf-8', newline='\n')
    patch = subprocess.check_output(['git', '-C', str(root), 'diff', '--binary', baseline, revision, '--',
                                     'tools', 'deploy', 'docs', 'tests', '.gitignore', 'README.md', 'CHECKPOINT.md'])
    (output / 'source-review.patch').write_bytes(patch)
    if clean_revision(root)[0] != revision:
        raise RuntimeError('Source changed while packaging; handoff not published')
    hashes = {f.relative_to(output).as_posix(): sha(f) for f in sorted(output.rglob('*'))
              if f.is_file() and not f.relative_to(output).as_posix().startswith(('assets/client/', 'assets/content/'))}
    handoff = {'schemaVersion': 1, 'sourceCommit': revision, 'gitBranch': branch,
               'assetSetSha256': assets['assetSetSha256'], 'fullSkinBundle': archive.name,
               'reviewBaseCommit': baseline,
               'assetPayloadIncluded': copy_assets,
               # False only certifies that relevant source was untouched vs this baseline;
               # null requires semantic review, never assert a schema/gameplay change from a filename.
               'dbSchemaChanged': None if not changed or any(p.startswith(('src/BangBang.Infrastructure/', 'tools/BangBang.Migration/')) or p.endswith('.sql') for p in changed) else False,
               'backendGameplayChanged': None if not changed or any(p.startswith('src/') and p.endswith('.cs') for p in changed) else False,
               'adminEndpointExposureChanged': None if not changed or any(p in ('src/BangBang.Server/Program.cs', 'src/BangBang.Server/AdminOpsEndpoints.cs', 'deploy/Caddyfile', 'deploy/docker-compose.yml') for p in changed) else False,
               'frontendOverrideChanged': any(p.startswith('src/BangBang.Server/wwwroot/') for p in changed),
               'files': hashes}
    (output / 'handoff-manifest.json').write_text(json.dumps(handoff, indent=2) + '\n', encoding='utf-8', newline='\n')
    return handoff


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--copy-assets', action='store_true')
    parser.add_argument('--previous-commit', help='Full SHA of reviewed previous/deployed release; default merge-base with main')
    args = parser.parse_args()
    manifest = prepare(Path(__file__).resolve().parents[1], args.output, args.copy_assets, args.previous_commit)
    print(json.dumps({'sourceCommit': manifest['sourceCommit'], 'output': str(args.output),
                      'assetPayloadIncluded': manifest['assetPayloadIncluded']}))
