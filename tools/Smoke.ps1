param([switch]$Postgres)
$storageEnvironment=@("BangBang__Storage__Provider","ConnectionStrings__BangBangDatabase","BANGBANG_POSTGRES_CONNECTION","BANGBANG_POSTGRES_MIGRATION_CONNECTION")
$priorStorageEnvironment=@{}
foreach($name in $storageEnvironment){$priorStorageEnvironment[$name]=[Environment]::GetEnvironmentVariable($name)}
try{
$ErrorActionPreference='Stop'
# Explicit test provider; never inherit a production connection accidentally.
if($Postgres){
 if(!$env:BANGBANG_POSTGRES_CONNECTION){throw 'Set isolated BANGBANG_POSTGRES_CONNECTION first.'}
 $env:BangBang__Storage__Provider='Postgres'
 $env:ConnectionStrings__BangBangDatabase=$env:BANGBANG_POSTGRES_CONNECTION
}else{
 $env:BangBang__Storage__Provider='Sqlite'
 Remove-Item Env:BANGBANG_POSTGRES_CONNECTION -ErrorAction SilentlyContinue
}
$projectRoot=Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $projectRoot
$env:DOTNET_CLI_HOME=Join-Path $projectRoot '.dotnet'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$runRoot=Join-Path $projectRoot ('.run\smoke-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $runRoot | Out-Null
# Independent build outputs: an open user's dev server must not be stopped or overwritten by smoke.
$checksOutput=Join-Path $runRoot 'checks-bin'
$serverOutput=Join-Path $runRoot 'server-bin'
dotnet build (Join-Path $projectRoot 'tests\BangBang.Checks\BangBang.Checks.csproj') --no-restore -m:1 --output $checksOutput
if($LASTEXITCODE -ne 0){throw 'Checks build failed'}
dotnet build (Join-Path $projectRoot 'src\BangBang.Server\BangBang.Server.csproj') --no-restore -m:1 --output $serverOutput
if($LASTEXITCODE -ne 0){throw 'Server build failed'}
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
$listener.Start()
$port=$listener.LocalEndpoint.Port
$listener.Stop()
$url='http://127.0.0.1:'+$port
$dotnet=(Get-Command dotnet).Source
$serverDll=Join-Path $serverOutput 'BangBang.Server.dll'
$testDll=Join-Path $checksOutput 'BangBang.Checks.dll'
$contentRoot=Join-Path $projectRoot 'src\BangBang.Server'
$arguments=@('"'+$serverDll+'"','--urls',$url,'--contentRoot','"'+$contentRoot+'"','--BangBang:DataRoot','"'+(Join-Path $runRoot 'data')+'"','--BangBang:Proxy:RequireHttpsInProduction','false')
if(!$Postgres){$arguments+=@('--environment','Development')}
$serverProcess=Start-Process -FilePath $dotnet -ArgumentList $arguments -WorkingDirectory $projectRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $runRoot 'server.out') -RedirectStandardError (Join-Path $runRoot 'server.err')
try {
    $ready=$false
    for($i=0;$i -lt 50;$i++) {
        if($serverProcess.HasExited){throw ('Server exited; inspect '+$runRoot)}
        try { $health=Invoke-RestMethod -Uri ($url+'/health') -TimeoutSec 1; if($health.ok){$ready=$true;break} } catch {}
        Start-Sleep -Milliseconds 200
    }
    if(!$ready){throw 'Server did not become healthy'}
    & $dotnet $testDll $projectRoot $url (Join-Path $runRoot 'data') | Tee-Object -LiteralPath (Join-Path $runRoot 'checks.log')
    $testExit=$LASTEXITCODE
    if($testExit -ne 0){throw ('Smoke failed; inspect '+$runRoot)}
    & node (Join-Path $projectRoot 'tests/native-websocket.test.mjs') 2>&1 | Tee-Object -FilePath (Join-Path $runRoot 'native-websocket.log')
    if($LASTEXITCODE -ne 0){throw ('Test WebSocket close failed; inspect '+$runRoot)}
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests/pre-match-ui.test.mjs') $projectRoot 2>&1 | Tee-Object -LiteralPath (Join-Path $runRoot 'pre-match-ui.log')
    if($LASTEXITCODE -ne 0){throw ('Pre-match UI failed; inspect '+$runRoot)}
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests/native-match-ui.test.mjs') $projectRoot 2>&1 | Tee-Object -LiteralPath (Join-Path $runRoot 'native-match-ui.log')
    if($LASTEXITCODE -ne 0){throw ('Native match UI failed; inspect '+$runRoot)}
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests/skill-icons.test.mjs') $projectRoot 2>&1 | Tee-Object -LiteralPath (Join-Path $runRoot 'skill-icons.log')
    if($LASTEXITCODE -ne 0){throw ('Skill icon audit failed; inspect '+$runRoot)}
    & python (Join-Path $projectRoot 'tests/release-performance.test.py') 2>&1 | Tee-Object -LiteralPath (Join-Path $runRoot 'release-performance.log')
    if($LASTEXITCODE -ne 0){throw ('Release/performance tools failed; inspect '+$runRoot)}
    & python -B (Join-Path $projectRoot 'tests/beta-account-batch.test.py') 2>&1 | Tee-Object -LiteralPath (Join-Path $runRoot 'beta-account-batch.log')
    if($LASTEXITCODE -ne 0){throw ('Beta account batch tests failed; inspect '+$runRoot)}
    & python (Join-Path $projectRoot 'tests/full-skins-orchestration.test.py') 2>&1 | Tee-Object -LiteralPath (Join-Path $runRoot 'full-skins-orchestration.log')
    if($LASTEXITCODE -ne 0){throw ('Skin orchestration failed; inspect '+$runRoot)}
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests/native-survival.test.mjs') $projectRoot 2>&1 | Tee-Object -LiteralPath (Join-Path $runRoot 'native-survival.log')
    if($LASTEXITCODE -ne 0){throw ('Survival reducer failed; inspect '+$runRoot)}
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests\client-adapter.test.mjs') $projectRoot $url 2>&1 | Tee-Object -LiteralPath (Join-Path $runRoot 'client-adapter.log')
    if($LASTEXITCODE -ne 0){throw ('Client adapter failed; inspect '+$runRoot)}
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests\garage-portraits.test.mjs') $projectRoot 2>&1 | Tee-Object -LiteralPath (Join-Path $runRoot 'garage-portraits.log')
    if($LASTEXITCODE -ne 0){throw ('Garage portrait audit failed; inspect '+$runRoot)}
    # Keep the production15/IP/minute auth limiter intact. A fresh isolated test
    # process prevents earlier suites' synthetic logins exhausting this suite's budget.
    if(!$serverProcess.HasExited){Stop-Process -Id $serverProcess.Id; $serverProcess.WaitForExit()}
    $serverProcess=Start-Process -FilePath $dotnet -ArgumentList $arguments -WorkingDirectory $projectRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $runRoot 'native-server.out') -RedirectStandardError (Join-Path $runRoot 'native-server.err')
    $ready=$false
    for($i=0;$i -lt 50;$i++) {
        if($serverProcess.HasExited){throw ('Native test server exited; inspect '+$runRoot)}
        try { $health=Invoke-RestMethod -Uri ($url+'/health') -TimeoutSec 1; if($health.ok){$ready=$true;break} } catch {}
        Start-Sleep -Milliseconds 200
    }
    if(!$ready){throw 'Native test server did not become healthy'}
    # Exercise a real process restart with the same isolated DB and DataProtection keys.
    $persistFile=Join-Path $runRoot 'persistence-state.json'
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests/persistence-restart.test.mjs') $projectRoot $url prepare $persistFile 2>&1 | Tee-Object -FilePath (Join-Path $runRoot 'persistence-prepare.log')
    if($LASTEXITCODE -ne 0){throw ('Persistence preparation failed; inspect '+$runRoot)}
    $fixtureUser=(Get-Content -Raw -LiteralPath $persistFile | ConvertFrom-Json).username
    & $dotnet $testDll $projectRoot --persistence-fixture (Join-Path $runRoot 'data') $fixtureUser
    if($LASTEXITCODE -ne 0){throw 'Persistence fixture failed'}
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests/persistence-restart.test.mjs') $projectRoot $url write $persistFile 2>&1 | Tee-Object -FilePath (Join-Path $runRoot 'persistence-write.log')
    if($LASTEXITCODE -ne 0){throw ('Persistence write failed; inspect '+$runRoot)}
    if(!$serverProcess.HasExited){Stop-Process -Id $serverProcess.Id; $serverProcess.WaitForExit()}
    $serverProcess=Start-Process -FilePath $dotnet -ArgumentList $arguments -WorkingDirectory $projectRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $runRoot 'restart-server.out') -RedirectStandardError (Join-Path $runRoot 'restart-server.err')
    $ready=$false
    for($i=0;$i -lt 50;$i++){
        if($serverProcess.HasExited){throw ('Restart server exited; inspect '+$runRoot)}
        try{if((Invoke-RestMethod -Uri ($url+'/health') -TimeoutSec 1).ok){$ready=$true;break}}catch{}
        Start-Sleep -Milliseconds 200
    }
    if(!$ready){throw 'Restart server did not become healthy'}
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests/persistence-restart.test.mjs') $projectRoot $url read $persistFile 2>&1 | Tee-Object -FilePath (Join-Path $runRoot 'persistence-read.log')
    if($LASTEXITCODE -ne 0){throw ('Persistence after restart failed; inspect '+$runRoot)}
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests\native-client-match.test.mjs') $projectRoot $url 2>&1 | Tee-Object -LiteralPath (Join-Path $runRoot 'native-client-match.log')
    if($LASTEXITCODE -ne 0){throw ('Native client match failed; inspect '+$runRoot)}
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests/result-return.test.mjs') $projectRoot $url 2>&1 | Tee-Object -FilePath (Join-Path $runRoot 'result-return.log')
    if($LASTEXITCODE -ne 0){throw ('Result return routing failed; inspect '+$runRoot)}
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests/session-lifecycle.test.mjs') $projectRoot $url 2>&1 | Tee-Object -FilePath (Join-Path $runRoot 'session-lifecycle.log')
    if($LASTEXITCODE -ne 0){throw ('Session lifecycle failed; inspect '+$runRoot)}
    & node --no-warnings --experimental-vm-modules (Join-Path $projectRoot 'tests/native-map.test.mjs') $projectRoot $url 2>&1 | Tee-Object -FilePath (Join-Path $runRoot 'native-maps.log')
    if($LASTEXITCODE -ne 0){throw ('Native maps failed; inspect '+$runRoot)}
    @{url=$url;exitCode=$testExit;result= $(if($testExit -eq 0){'PASS'}else{'FAIL'});storage=$(if($Postgres){'Postgres'}else{'Sqlite'});dataIsolated=$true;pythonRuntime=$false;clientAdapter='PASS';persistenceRestart='PASS';sessionLifecycle='PASS';nativeMaps='PASS'} |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $runRoot 'result.json') -Encoding utf8
    Write-Host ('PASS. Logs: '+$runRoot)
} finally {
    if(!$serverProcess.HasExited){Stop-Process -Id $serverProcess.Id}
}

}finally{
 foreach($name in $storageEnvironment){[Environment]::SetEnvironmentVariable($name,$priorStorageEnvironment[$name],'Process')}
}
