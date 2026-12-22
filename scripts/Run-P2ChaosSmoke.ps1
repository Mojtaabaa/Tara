#Requires -Version 5.1
<#
.SYNOPSIS
    P2-08 chaos smoke — proxy stays live when Management API is stopped; API recovers after restart.
#>
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent

dotnet build "$Root\src\DataPlane\TARA.Proxy.Host\TARA.Proxy.Host.csproj" -c Release | Out-Null
dotnet build "$Root\src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj" -c Release | Out-Null

$env:TARA_SANDBOX_ROOT = Join-Path $Root 'sandbox'

$proxy = Start-Process dotnet -ArgumentList @(
    'run', '--project', (Join-Path $Root 'src\DataPlane\TARA.Proxy.Host'),
    '--launch-profile', 'proxy-dev', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden -WorkingDirectory $Root

$api = Start-Process dotnet -ArgumentList @(
    'run', '--project', (Join-Path $Root 'src\ControlPlane\TARA.Management.API'),
    '--launch-profile', 'http', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden -WorkingDirectory $Root

function Wait-Live([string]$Url, [int]$Seconds) {
    for ($i = 0; $i -lt $Seconds; $i++) {
        Start-Sleep 1
        $c = curl.exe -s -o NUL -w '%{http_code}' $Url
        if ($c -eq '200') { return $true }
    }
    return $false
}

try {
    if (-not (Wait-Live 'http://127.0.0.1:5081/health/live' 30)) { throw 'Proxy live failed' }
    if (-not (Wait-Live 'http://127.0.0.1:5116/health/live' 40)) { throw 'API live failed' }
    Write-Host '[PASS] proxy + API live'

    Stop-Process -Id $api.Id -Force
    $api = $null
    Start-Sleep 2
    $proxyLive = curl.exe -s -o NUL -w '%{http_code}' 'http://127.0.0.1:5081/health/live'
    if ([int]$proxyLive -ne 200) { throw "Proxy should stay live without API, got $proxyLive" }
    Write-Host '[PASS] proxy live while API down'

    $api = Start-Process dotnet -ArgumentList @(
        'run', '--project', (Join-Path $Root 'src\ControlPlane\TARA.Management.API'),
        '--launch-profile', 'http', '--no-build', '-c', 'Release'
    ) -PassThru -WindowStyle Hidden -WorkingDirectory $Root
    if (-not (Wait-Live 'http://127.0.0.1:5116/health/live' 40)) { throw 'API did not recover' }
    Write-Host '[PASS] API recovered after restart'
}
finally {
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    if ($proxy) { Stop-Process -Id $proxy.Id -Force -ErrorAction SilentlyContinue }
    if ($api) { Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue }
    Get-Process TARA.Proxy.Host, TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
}

Write-Host 'P2 chaos smoke finished.'