param()
$ErrorActionPreference='Stop'
$projectRoot=Split-Path -Parent $PSScriptRoot
$runRoot=Join-Path $projectRoot ('.run/performance-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $runRoot | Out-Null
$priorKey=[Environment]::GetEnvironmentVariable('BangBang__AdminKey')
$priorTestKey=[Environment]::GetEnvironmentVariable('BANGBANG_METRICS_TEST_KEY')
$server=$null
$fixture=$null
try {
    $env:DOTNET_CLI_HOME=Join-Path $projectRoot '.dotnet'
    dotnet build (Join-Path $projectRoot 'src/BangBang.Server/BangBang.Server.csproj') --no-restore -m:1 --output (Join-Path $runRoot 'server-bin')
    if($LASTEXITCODE -ne 0){throw 'Isolated metrics server build failed'}
    $listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
    $listener.Start(); $port=$listener.LocalEndpoint.Port; $listener.Stop()
    $url='http://127.0.0.1:'+$port
    $env:BangBang__AdminKey=[guid]::NewGuid().ToString('N')+[guid]::NewGuid().ToString('N')
    $env:BANGBANG_METRICS_TEST_KEY=$env:BangBang__AdminKey
    $arguments=@('"'+(Join-Path $runRoot 'server-bin/BangBang.Server.dll')+'"','--urls',$url,
        '--contentRoot','"'+(Join-Path $projectRoot 'src/BangBang.Server')+'"',
        '--BangBang:DataRoot','"'+(Join-Path $runRoot 'data')+'"',
        '--BangBang:Storage:Provider','Sqlite','--BangBang:Storage:RequirePostgres','false',
        '--BangBang:Beta:AllowRegistration','true','--BangBang:Beta:MaxActiveMatches','2',
        '--BangBang:Beta:MaxWaitingRooms','1','--BangBang:Beta:MaxConnectedPlayers','10',
        '--BangBang:Beta:MaxHumansPerRoom','5','--environment','Development')
    $server=Start-Process (Get-Command dotnet).Source -ArgumentList $arguments -WorkingDirectory $projectRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $runRoot 'server.out') -RedirectStandardError (Join-Path $runRoot 'server.err')
    $ready=$false
    for($i=0;$i -lt 60;$i++){
        try{$h=Invoke-RestMethod ($url+'/health') -TimeoutSec 1;if($h.ok){$ready=$true;break}}catch{}
        Start-Sleep -Milliseconds 200
    }
    if(!$ready){throw 'Isolated metrics server not healthy'}
    $readyFile=Join-Path $runRoot 'rooms-ready.json'
    $arguments=@('--no-warnings','--experimental-vm-modules',('"'+(Join-Path $projectRoot 'tests/performance-live.test.mjs')+'"'),('"'+$projectRoot+'"'),$url,('"'+$readyFile+'"'))
    $fixture=Start-Process (Get-Command node).Source -ArgumentList $arguments -WorkingDirectory $projectRoot -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $runRoot 'fixture.out') -RedirectStandardError (Join-Path $runRoot 'fixture.err')
    for($i=0;$i -lt 120 -and !(Test-Path -LiteralPath $readyFile);$i++){
        if($fixture.HasExited){throw ('Native fixture failed; inspect '+$runRoot)}
        Start-Sleep -Milliseconds 200
    }
    if(!(Test-Path -LiteralPath $readyFile)){throw 'Native rooms fixture did not become ready'}
    $report=Join-Path $runRoot 'report'
    & python (Join-Path $projectRoot 'deploy/collect-performance.py') --local-url $url --duration-seconds 10 --interval-seconds 2 --output $report
    if($LASTEXITCODE -ne 0){throw 'Live collector failed'}
    $summary=Get-Content (Join-Path $report 'summary.json') -Raw|ConvertFrom-Json
    if($summary.successfulSamples -lt 5 -or $summary.failedSamples -ne 0 -or
       $summary.observedPeaks.'rooms.activeMatches' -ne 2 -or
       $summary.observedPeaks.'rooms.connectedHumans' -ne 2 -or
       $summary.observedPeaks.'rooms.activeBots' -ne 2 -or
       $summary.observedCounterDeltas.totalTicks -le 0 -or
       $summary.maxObservedWindowStatisticsMs.tickTotal.observationsWithSamples -lt 1){throw 'Live report lost native room/tick measurements'}
    if(!$fixture.WaitForExit(30000) -or $fixture.ExitCode -ne 0){throw 'Live fixture cleanup failed'}
    Write-Output ('PASS real metric collection, two rooms/two humans/two bots. Evidence: '+$runRoot)
} finally {
    if($fixture -and !$fixture.HasExited){Stop-Process -Id $fixture.Id}
    if($server -and !$server.HasExited){Stop-Process -Id $server.Id}
    [Environment]::SetEnvironmentVariable('BangBang__AdminKey',$priorKey)
    [Environment]::SetEnvironmentVariable('BANGBANG_METRICS_TEST_KEY',$priorTestKey)
}
