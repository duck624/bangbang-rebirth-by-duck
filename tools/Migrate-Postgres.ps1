param([int]$GamePort=5091)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root
$private=Join-Path $root 'data/postgres-local'
& (Join-Path $PSScriptRoot 'Protect-LocalData.ps1')
$settingsFile=Join-Path $private 'database.local.json'
if(Test-Path -LiteralPath $settingsFile){throw 'Database configuration already exists. Refusing an automatic repeat/cutover over current data.'}
$probe=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,$GamePort)
try{$probe.Start()}catch{throw 'Close the game server before the database cutover.'}finally{$probe.Stop()}
& (Join-Path $PSScriptRoot 'Start-LocalPostgres.ps1')
$cfg=Get-Content -Raw -LiteralPath (Join-Path $private 'management.json') | ConvertFrom-Json
$connection='Host=127.0.0.1;Port='+$cfg.port+';Database='+$cfg.database+';Username='+$cfg.gameUser+';Password='+$cfg.gamePassword+';Timeout=5;Command Timeout=15;Include Error Detail=false'
$backupRoot=Join-Path $private ('backups/cutover-'+[DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')+'-'+[guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $backupRoot | Out-Null
$source=Join-Path $root 'data/bangbang-csharp.sqlite3'
$backup=Join-Path $backupRoot 'bangbang-csharp.sqlite3'
$keys=Join-Path $root 'data/keys'
if(Test-Path -LiteralPath $keys){Copy-Item -LiteralPath $keys -Destination (Join-Path $backupRoot 'keys') -Recurse}
$env:DOTNET_CLI_HOME=Join-Path $root '.dotnet'
$migrationDll=Join-Path $root 'tools/BangBang.Migration/bin/Debug/net10.0/BangBang.Migration.dll'
$oldConnection=$env:BANGBANG_POSTGRES_CONNECTION
$oldPassword=$env:PGPASSWORD
try{
 $env:BANGBANG_POSTGRES_CONNECTION=$connection
 dotnet $migrationDll postgres-cutover $source $backupRoot $settingsFile (Join-Path $cfg.bin 'pg_dump.exe')
 if($LASTEXITCODE -ne 0){throw 'PostgreSQL cutover failed; inspect backup/logs. No automatic SQLite fallback.'}
 Write-Output ('PostgreSQL cutover verified. SQLite and PostgreSQL backups: '+$backupRoot)
}finally{$env:BANGBANG_POSTGRES_CONNECTION=$oldConnection;$env:PGPASSWORD=$oldPassword}
