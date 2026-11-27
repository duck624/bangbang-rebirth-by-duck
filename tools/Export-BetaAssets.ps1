param(
    [Parameter(Mandatory=$true)][string]$OutputDir,
    [switch]$RehashClient,
    [switch]$ManifestOnly
)
$ErrorActionPreference='Stop'
# -RehashClient remains accepted for old runbooks; hashing is now always mandatory.
$arguments=@((Join-Path $PSScriptRoot 'release_assets.py'),'--output',$OutputDir)
if(!$ManifestOnly){$arguments+='--copy-assets'}
& python @arguments
if($LASTEXITCODE -ne 0){throw 'Asset export failed. Incomplete output is not a release.'}
