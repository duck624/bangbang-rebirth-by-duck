param([Parameter(Mandatory=$true)][string]$OutputDir, [switch]$CopyAssets, [string]$PreviousCommit)
$ErrorActionPreference='Stop'
$scriptPath=Join-Path $PSScriptRoot 'prepare_beta_release.py'
$arguments=@($scriptPath,'--output',$OutputDir)
if($CopyAssets){$arguments+='--copy-assets'}
if($PreviousCommit){$arguments+=@('--previous-commit',$PreviousCommit)}
& python @arguments
if($LASTEXITCODE -ne 0){throw 'Release preparation failed. Inspect local files; no deploy or grant performed.'}
