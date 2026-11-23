param([string]$SourceDirectory='D:\source game\BangBang_Offline')
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$env:DOTNET_CLI_HOME=Join-Path $projectRoot '.dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
dotnet build (Join-Path $projectRoot 'tools\BangBang.Migration\BangBang.Migration.csproj') --no-restore -m:1
if($LASTEXITCODE -ne 0){throw 'Audit build failed'}
dotnet (Join-Path $projectRoot 'tools\BangBang.Migration\bin\Debug\net10.0\BangBang.Migration.dll') audit-port $SourceDirectory $projectRoot
if($LASTEXITCODE -ne 0){throw 'Audit requires review; inspect docs/port-audit-result.json'}
