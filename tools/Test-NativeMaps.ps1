$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $projectRoot
$env:DOTNET_CLI_HOME=Join-Path $projectRoot '.dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$runRoot=Join-Path $projectRoot ('.run/map-native-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $runRoot | Out-Null
$serverOutput=Join-Path $runRoot 'server-bin'
dotnet build (Join-Path $projectRoot 'src/BangBang.Server/BangBang.Server.csproj') --no-restore -m:1 --output $serverOutput
if($LASTEXITCODE -ne 0){throw 'Isolated server build failed'}
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$listener.Start()
$port=$listener.LocalEndpoint.Port
$listener.Stop()
$url='http://127.0.0.1:'+$port
$dotnet=(Get-Command dotnet).Source
$arguments=@('"'+(Join-Path $serverOutput 'BangBang.Server.dll')+'"','--urls',$url,'--contentRoot','"'+(Join-Path $projectRoot 'src/BangBang.Server')+'"','--BangBang:DataRoot','"'+(Join-Path $runRoot 'data')+'"')
$serverProcess=Start-Process -FilePath $dotnet -ArgumentList $arguments -WorkingDirectory $projectRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $runRoot 'server.out') -RedirectStandardError (Join-Path $runRoot 'server.err')
try{
 $ready=$false
 for($i=0;$i -lt 50;$i++){
  if($serverProcess.HasExited){throw ('Server exited: '+$runRoot)}
  try{$health=Invoke-RestMethod -Uri ($url+'/health') -TimeoutSec 1;if($health.ok){$ready=$true;break}}catch{}
  Start-Sleep -Milliseconds 200
 }
 if(!$ready){throw 'Isolated server health failed'}
 node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests/native-map.test.mjs') $projectRoot $url 2>&1 | Tee-Object -FilePath (Join-Path $runRoot 'native-maps.log')
 if($LASTEXITCODE -ne 0){throw ('Native maps failed: '+$runRoot)}
 @{result='PASS';url=$url;dataIsolated=$true;pixelQa=$false;maps=@(1,4,7,9,10,12,14,17,18,19,20,21,30,34,35,36,37,40,50,70,169,170)}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $runRoot 'result.json') -Encoding utf8
 Write-Host ('PASS native maps: '+$runRoot)
}finally{if(!$serverProcess.HasExited){Stop-Process -Id $serverProcess.Id}}
