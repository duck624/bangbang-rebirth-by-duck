$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $projectRoot
$env:DOTNET_CLI_HOME=Join-Path $projectRoot '.dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
dotnet build (Join-Path $projectRoot 'BangBang.sln') --no-restore -m:1
if($LASTEXITCODE -ne 0) { throw 'Build failed' }
dotnet run --no-build --project (Join-Path $projectRoot 'tests\BangBang.Checks') -- $projectRoot
if($LASTEXITCODE -ne 0) { throw 'Checks failed' }
