param([string]$PostgresBin='C:\Program Files\PostgreSQL\16\bin')
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$cluster=Join-Path $projectRoot 'data\postgres'
$private=Join-Path $projectRoot 'data\postgres-local'
New-Item -ItemType Directory -Path $private -Force | Out-Null
& (Join-Path $PSScriptRoot 'Protect-LocalData.ps1')
if(Test-Path -LiteralPath (Join-Path $private 'management.json')){& (Join-Path $PSScriptRoot 'Start-LocalPostgres.ps1');return}
if(Test-Path -LiteralPath $cluster){throw 'A cluster exists without its matching local configuration. Refusing to overwrite it.'}
function New-LocalPassword{
 $bytes=New-Object byte[] 32
 $rng=[Security.Cryptography.RandomNumberGenerator]::Create()
 try{$rng.GetBytes($bytes);return [BitConverter]::ToString($bytes).Replace('-','')}finally{$rng.Dispose()}
}
$adminPassword=New-LocalPassword
$gamePassword=New-LocalPassword
$pwFile=Join-Path $private 'init-password'
[IO.File]::WriteAllText($pwFile,$adminPassword,[Text.UTF8Encoding]::new($false))
try {
 & (Join-Path $PostgresBin 'initdb.exe') -D $cluster -U bb_admin --pwfile=$pwFile --auth=scram-sha-256 --encoding=UTF8 --locale=C > (Join-Path $private 'initdb.log') 2>&1
 if($LASTEXITCODE -ne 0){throw 'initdb failed; inspect private initdb.log'}
 @{bin=$PostgresBin;cluster=$cluster;host='127.0.0.1';port=55432;adminUser='bb_admin';adminPassword=$adminPassword;gameUser='bb_game';gamePassword=$gamePassword;database='bangbang_rebirth'} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $private 'management.json') -Encoding utf8
 Write-Output 'Created isolated PostgreSQL cluster on D; SCRAM authentication; credentials remain in private ignored directory.'
} finally {Remove-Item -LiteralPath $pwFile -ErrorAction SilentlyContinue}


& (Join-Path $PSScriptRoot 'Start-LocalPostgres.ps1') -Bootstrap
$oldPassword=$env:PGPASSWORD
try{
 $env:PGPASSWORD=$adminPassword
 $sql="CREATE ROLE bb_game LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD '$gamePassword'; CREATE DATABASE bangbang_rebirth OWNER bb_game TEMPLATE template0 ENCODING 'UTF8'; REVOKE CONNECT ON DATABASE bangbang_rebirth FROM PUBLIC; GRANT CONNECT ON DATABASE bangbang_rebirth TO bb_game;"
 $sqlFile=Join-Path $private 'bootstrap.sql'
 [IO.File]::WriteAllText($sqlFile,$sql,[Text.UTF8Encoding]::new($false))
 & (Join-Path $PostgresBin 'psql.exe') -w -h 127.0.0.1 -p 55432 -U bb_admin -d postgres -v ON_ERROR_STOP=1 -f $sqlFile
 if($LASTEXITCODE -ne 0){throw 'Database provisioning failed. Do not reset an existing cluster.'}
}finally{$env:PGPASSWORD=$oldPassword;Remove-Item -LiteralPath (Join-Path $private 'bootstrap.sql') -ErrorAction SilentlyContinue}
