param([int]$Port=5091)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$env:DOTNET_CLI_HOME=Join-Path $PSScriptRoot '.dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot 'content\catalog.json'))) {
    throw 'Chua import content. Xem README.md va chay tools/Import-Content.ps1 truoc.'
}
if (!(Test-Path -LiteralPath (Join-Path $PSScriptRoot 'client\www\html5\index.html'))) {
    throw 'Chua import giao dien goc. Chay tools/Import-Client.ps1 truoc.'
}

& (Join-Path $PSScriptRoot 'tools/Protect-LocalData.ps1')
$databaseConfig=Join-Path $PSScriptRoot 'data/postgres-local/database.local.json'
if(Test-Path -LiteralPath $databaseConfig){
    $storage=Get-Content -Raw -LiteralPath $databaseConfig | ConvertFrom-Json
    $provider=if($env:BangBang__Storage__Provider){$env:BangBang__Storage__Provider}else{$storage.BangBang.Storage.Provider}
    if($provider -eq 'Postgres'){& (Join-Path $PSScriptRoot 'tools/Start-LocalPostgres.ps1')}
}

dotnet build (Join-Path $PSScriptRoot 'BangBang.sln') --no-restore -m:1
if ($LASTEXITCODE -ne 0) { throw 'Build failed. Run dotnet restore first.' }
Write-Host 'Bang Bang Rebirth'
Write-Host ('Mo trinh duyet: http://127.0.0.1:'+$Port)
dotnet run --no-build --project (Join-Path $PSScriptRoot 'src\BangBang.Server') -- --urls ('http://127.0.0.1:'+$Port)
exit $LASTEXITCODE
