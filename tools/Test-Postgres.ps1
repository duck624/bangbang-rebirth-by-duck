param([switch]$SkipSmoke)
$storageEnvironment=@("BangBang__Storage__Provider","ConnectionStrings__BangBangDatabase","BANGBANG_POSTGRES_CONNECTION","BANGBANG_POSTGRES_MIGRATION_CONNECTION")
$priorStorageEnvironment=@{}
foreach($name in $storageEnvironment){$priorStorageEnvironment[$name]=[Environment]::GetEnvironmentVariable($name)}
try{
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
$env:DOTNET_CLI_HOME=Join-Path $root '.dotnet'
& (Join-Path $PSScriptRoot 'Start-LocalPostgres.ps1')
$cfg=Get-Content -Raw -LiteralPath (Join-Path $root 'data/postgres-local/management.json') | ConvertFrom-Json
$run=Join-Path $root ('.run/postgres-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $run | Out-Null
$names=@(('bb_test_'+[guid]::NewGuid().ToString('N')),('bb_test_'+[guid]::NewGuid().ToString('N')))
$oldPassword=$env:PGPASSWORD
try {
 $env:PGPASSWORD=$cfg.adminPassword
 foreach($name in $names){
  & (Join-Path $cfg.bin 'psql.exe') -w -h $cfg.host -p $cfg.port -U $cfg.adminUser -d postgres -v ON_ERROR_STOP=1 -c ('CREATE DATABASE '+$name+' OWNER bb_game TEMPLATE template0') | Out-Null
  if($LASTEXITCODE -ne 0){throw 'Could not provision isolated PostgreSQL test database'}
 }
 $env:PGPASSWORD=$oldPassword
 $env:BANGBANG_POSTGRES_CONNECTION='Host=127.0.0.1;Port='+$cfg.port+';Database='+$names[0]+';Username=bb_game;Password='+$cfg.gamePassword+';Timeout=5;Command Timeout=15;Include Error Detail=false'
 $env:BANGBANG_POSTGRES_MIGRATION_CONNECTION=$env:BANGBANG_POSTGRES_CONNECTION.Replace($names[0],$names[1])
 dotnet build (Join-Path $root 'BangBang.sln') --no-restore -m:1 > (Join-Path $run 'build.log') 2>&1
 if($LASTEXITCODE -ne 0){throw ('Build failed; inspect '+$run)}
 dotnet (Join-Path $root 'tests/BangBang.Checks/bin/Debug/net10.0/BangBang.Checks.dll') $root --postgres > (Join-Path $run 'postgres-checks.log') 2>&1
 if($LASTEXITCODE -ne 0){throw ('PostgreSQL contracts failed; inspect '+$run)}
 if(!$SkipSmoke){& (Join-Path $PSScriptRoot 'Smoke.ps1') -Postgres > (Join-Path $run 'smoke.log') 2>&1;if($LASTEXITCODE -ne 0){throw ('PostgreSQL smoke failed; inspect '+$run)}}
 @{result='PASS';testDatabases=$names;realPlayerData=$false;smoke=(-not $SkipSmoke)} | ConvertTo-Json | Set-Content (Join-Path $run 'result.json') -Encoding utf8
 $env:PGPASSWORD=$cfg.adminPassword
 foreach($name in $names){
  if($name -notmatch '^bb_test_[a-f0-9]{32}$'){throw 'Unexpected cleanup database; refusing to drop.'}
  & (Join-Path $cfg.bin 'psql.exe') -w -h $cfg.host -p $cfg.port -U $cfg.adminUser -d postgres -v ON_ERROR_STOP=1 -c ('DROP DATABASE '+$name+' WITH (FORCE)') | Out-Null
  if($LASTEXITCODE -ne 0){throw 'Could not remove disposable test database.'}
 }
 Write-Output ('PASS PostgreSQL test run: '+$run)
} finally {
 $env:PGPASSWORD=$oldPassword
}

}finally{
 foreach($name in $storageEnvironment){[Environment]::SetEnvironmentVariable($name,$priorStorageEnvironment[$name],'Process')}
}
