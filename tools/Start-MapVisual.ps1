$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $projectRoot
$runRoot=Join-Path $projectRoot ('.run/map-visual-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $runRoot | Out-Null
$serverOutput=Join-Path $projectRoot '.run/map-native-0e8c0c15ecd04c9f9ffd308781fee23d/server-bin'
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$listener.Start()
$port=$listener.LocalEndpoint.Port
$listener.Stop()
$url='http://127.0.0.1:'+$port
$dotnet=(Get-Command dotnet).Source
$arguments=@('"'+(Join-Path $serverOutput 'BangBang.Server.dll')+'"','--urls',$url,'--contentRoot','"'+(Join-Path $projectRoot 'src/BangBang.Server')+'"','--BangBang:DataRoot','"'+(Join-Path $runRoot 'data')+'"')
$serverProcess=Start-Process -FilePath $dotnet -ArgumentList $arguments -WorkingDirectory $projectRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $runRoot 'server.out') -RedirectStandardError (Join-Path $runRoot 'server.err')
$credentials=@{username=('mapvisual_'+[Guid]::NewGuid().ToString('N').Substring(0,10));password='Synthetic-Map-Visual-2026'}
try{
 $ready=$false
 for($i=0;$i -lt 50;$i++){try{$h=Invoke-RestMethod -Uri ($url+'/health') -TimeoutSec 1;if($h.ok){$ready=$true;break}}catch{};Start-Sleep -Milliseconds 200}
 if(!$ready){throw 'Visual server health failed'}
 $body=$credentials|ConvertTo-Json
 Invoke-RestMethod -Uri ($url+'/api/auth/register') -Method Post -ContentType 'application/json' -Body $body|Out-Null
 Invoke-RestMethod -Uri ($url+'/api/auth/login') -Method Post -ContentType 'application/json' -Body $body -SessionVariable visualSession|Out-Null
 $setup=@{mode='occupy_desert';allies=@();enemies=@();bot_ai='legacy';bot_ai_allies='legacy';bot_ai_enemies='legacy'}|ConvertTo-Json
 Invoke-RestMethod -Uri ($url+'/api/bots/save') -Method Post -ContentType 'application/json' -Body $setup -WebSession $visualSession|Out-Null
 Invoke-RestMethod -Uri ($url+'/api/auth/logout') -Method Post -WebSession $visualSession|Out-Null
 $node=(Get-Command node).Source
 $guestArguments=@('--no-warnings','--experimental-vm-modules','"'+(Join-Path $projectRoot 'tests/map-visual-companion.mjs')+'"','"'+$projectRoot+'"',$url)
 $guestProcess=Start-Process -FilePath $node -ArgumentList $guestArguments -WorkingDirectory $projectRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $runRoot 'guest.out') -RedirectStandardError (Join-Path $runRoot 'guest.err')
 @{url=$url;username=$credentials.username;password=$credentials.password;serverPid=$serverProcess.Id;guestPid=$guestProcess.Id;runRoot=$runRoot}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $runRoot 'qa.json') -Encoding utf8
 Write-Output $runRoot
}catch{if(!$serverProcess.HasExited){Stop-Process -Id $serverProcess.Id};throw}
