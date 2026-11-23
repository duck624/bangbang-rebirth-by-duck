param([string]$SourceDirectory='D:\source game\BangBang_Offline')
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $projectRoot
$env:DOTNET_CLI_HOME=Join-Path $projectRoot '.dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
dotnet run --project (Join-Path $PSScriptRoot 'BangBang.Migration') -- $SourceDirectory $projectRoot
if($LASTEXITCODE -ne 0) { throw 'Import failed; inspect output. Old game must remain untouched.' }
