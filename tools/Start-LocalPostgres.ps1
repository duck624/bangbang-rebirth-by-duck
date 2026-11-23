param([string]$DataRoot=(Join-Path (Split-Path -Parent $PSScriptRoot) 'data'),[switch]$Bootstrap)
$ErrorActionPreference='Stop'
$private=Join-Path $DataRoot 'postgres-local'
$cfg=Get-Content -Raw -LiteralPath (Join-Path $private 'management.json') | ConvertFrom-Json
$expected=[IO.Path]::GetFullPath((Join-Path $DataRoot 'postgres'))
if([IO.Path]::GetFullPath($cfg.cluster) -ne $expected){throw 'Unexpected local PostgreSQL cluster path.'}
$pgCtl=Join-Path $cfg.bin 'pg_ctl.exe'
function Test-ProjectDatabase{
 $oldPassword=$env:PGPASSWORD
 try{
  $env:PGPASSWORD=if($Bootstrap){$cfg.adminPassword}else{$cfg.gamePassword}
  $dbName=if($Bootstrap){'postgres'}else{$cfg.database}
  $dbUser=if($Bootstrap){$cfg.adminUser}else{$cfg.gameUser}
  $database=& (Join-Path $cfg.bin 'psql.exe') -w -h $cfg.host -p $cfg.port -U $dbUser -d $dbName -tAc 'SELECT current_database()'
  return ($LASTEXITCODE -eq 0 -and $null -ne $database -and $database.Trim() -eq $dbName)
 }finally{$env:PGPASSWORD=$oldPassword}
}
& (Join-Path $cfg.bin 'pg_isready.exe') -h $cfg.host -p $cfg.port *> $null
if($LASTEXITCODE -eq 0){
 if(!(Test-ProjectDatabase)){throw 'Port is occupied by a different or inaccessible database.'}
 return
}
$pgArgs='start -D "{0}" -l "{1}" -o "-h 127.0.0.1 -p {2}" -w -t 30' -f $cfg.cluster,(Join-Path $private 'postgres.log'),$cfg.port
# Redirect daemon-inherited handles to files, not the launcher's output pipeline.
# Wait for pg_ctl itself, not its persistent PostgreSQL descendant.
$process=Start-Process -FilePath $pgCtl -ArgumentList $pgArgs -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $private 'start.out') -RedirectStandardError (Join-Path $private 'start.err')
$process.WaitForExit()
# PowerShell5 may lose pg_ctl.ExitCode after daemon handoff; authenticate to the actual DB instead.
if(!(Test-ProjectDatabase)){throw 'PostgreSQL local failed to start; inspect data/postgres-local/postgres.log. No SQLite fallback.'}
