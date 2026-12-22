#Requires -Version 5.1
<#
.SYNOPSIS
    P2-08 extended chaos — multi-node N-1 with API down; SQL unavailable while proxy stays live.
#>
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent

dotnet build "$Root\TARA.slnx" -c Release | Out-Null

$mock2 = Start-Process dotnet -ArgumentList @(
    'run', '--project', "$Root\poc\TARA.Poc.MockBackend",
    '--launch-profile', 'mock-2', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 5

$env:TARA_SANDBOX_ROOT = Join-Path $Root 'sandbox'
$proxyA = Start-Process dotnet -ArgumentList @(
    'run', '--project', "$Root\src\DataPlane\TARA.Proxy.Host",
    '--launch-profile', 'proxy-dev', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden
$proxyB = Start-Process dotnet -ArgumentList @(
    'run', '--project', "$Root\src\DataPlane\TARA.Proxy.Host",
    '--launch-profile', 'proxy-dev-b', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden
$api = Start-Process dotnet -ArgumentList @(
    'run', '--project', "$Root\src\ControlPlane\TARA.Management.API",
    '--launch-profile', 'http', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden

function Get-HttpCode([string]$Url) {
    return [int](curl.exe -s -o NUL -w '%{http_code}' $Url)
}

function Wait-Live([string]$Url, [int]$Seconds) {
    for ($i = 0; $i -lt $Seconds; $i++) {
        Start-Sleep 1
        if ((Get-HttpCode $Url) -eq 200) { return $true }
    }
    return $false
}

try {
    if (-not (Wait-Live 'http://127.0.0.1:5081/health/live' 30)) { throw 'proxy A live' }
    if (-not (Wait-Live 'http://127.0.0.1:5082/health/live' 30)) { throw 'proxy B live' }
    if (-not (Wait-Live 'http://127.0.0.1:5116/health/live' 40)) { throw 'API live' }
    Write-Host '[PASS] proxy A/B + API live'

    Stop-Process -Id $api.Id -Force
    $api = $null
    Start-Sleep 2

    $bPing = Get-HttpCode 'http://127.0.0.1:5082/service-b/api/ping'
    if ($bPing -ne 200) { throw "proxy B should serve with API down, got $bPing" }
    Write-Host '[PASS] proxy B serves traffic while API down'

    Stop-Process -Id $proxyA.Id -Force -ErrorAction SilentlyContinue
    Start-Sleep 2
    $bAfter = Get-HttpCode 'http://127.0.0.1:5082/service-b/api/ping'
    if ($bAfter -ne 200) { throw "N-1 failed after proxy A stop, got $bAfter" }
    Write-Host '[PASS] N-1: proxy B after proxy A + API down'

    sqllocaldb stop mssqllocaldb 2>$null
    Start-Sleep 2
    $proxyLive = Get-HttpCode 'http://127.0.0.1:5082/health/live'
    if ($proxyLive -ne 200) { throw "proxy should stay live when SQL stopped, got $proxyLive" }
    Write-Host '[PASS] proxy live while LocalDB stopped'

    sqllocaldb start mssqllocaldb 2>$null
    Start-Sleep 3

    $api = Start-Process dotnet -ArgumentList @(
        'run', '--project', "$Root\src\ControlPlane\TARA.Management.API",
        '--launch-profile', 'http', '--no-build', '-c', 'Release'
    ) -PassThru -WindowStyle Hidden
    if (-not (Wait-Live 'http://127.0.0.1:5116/health/live' 60)) { throw 'API did not recover after SQL start' }
    Write-Host '[PASS] API recovered after SQL restart'
}
finally {
    sqllocaldb start mssqllocaldb 2>$null | Out-Null
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    foreach ($p in @($proxyA, $proxyB, $api, $mock2)) {
        if ($p) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    }
    Get-Process TARA.Proxy.Host, TARA.Management.API, TARA.Poc.MockBackend -ErrorAction SilentlyContinue | Stop-Process -Force
}

Write-Host 'P2 extended chaos smoke finished.'