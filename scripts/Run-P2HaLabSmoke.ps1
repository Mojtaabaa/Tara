#Requires -Version 5.1
<#
.SYNOPSIS
    P2-01 lab smoke (TC-P2-01): two independent proxy nodes; stop one; traffic survives on the other (N-1).
    Simulates VIP/L4 by client-side failover between ports 5081 and 5082.
#>
$ErrorActionPreference = "Stop"
$Root = Split-Path $PSScriptRoot -Parent

Write-Host "Building solution (Release)..."
dotnet build "$Root\TARA.slnx" -c Release | Out-Null

$mock2 = Start-Process dotnet -ArgumentList @(
    "run", "--project", "$Root\poc\TARA.Poc.MockBackend",
    "--launch-profile", "mock-2", "--no-build", "-c", "Release"
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 5

$env:TARA_SANDBOX_ROOT = Join-Path $Root "sandbox"
$proxyA = Start-Process dotnet -ArgumentList @(
    "run", "--project", "$Root\src\DataPlane\TARA.Proxy.Host",
    "--launch-profile", "proxy-dev", "--no-build", "-c", "Release"
) -PassThru -WindowStyle Hidden
$proxyB = Start-Process dotnet -ArgumentList @(
    "run", "--project", "$Root\src\DataPlane\TARA.Proxy.Host",
    "--launch-profile", "proxy-dev-b", "--no-build", "-c", "Release"
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 12

function Get-HttpCode([string]$Url) {
    return [int](curl.exe -s -o NUL -w "%{http_code}" $Url)
}

function Assert-Status([string]$Name, [string]$Url, [int]$Expected) {
    $code = Get-HttpCode $Url
    if ($code -ne $Expected) {
        throw "$Name expected HTTP $Expected but got $code ($Url)"
    }
    Write-Host "[PASS] $Name -> $code"
}

$pingUrlA = "http://127.0.0.1:5081/service-b/api/ping"
$pingUrlB = "http://127.0.0.1:5082/service-b/api/ping"
$liveUrlB = "http://127.0.0.1:5082/health/live"

try {
    Assert-Status "node-a-ping" $pingUrlA 200
    Assert-Status "node-b-ping" $pingUrlB 200

    Write-Host "Stopping proxy node A (5081) to simulate single-node loss..."
    Stop-Process -Id $proxyA.Id -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 2

    $codeAfterFail = Get-HttpCode $pingUrlA
    if ($codeAfterFail -eq 200) {
        throw "node-a still returned 200 after stop (expected unreachable)"
    }
    Write-Host "[PASS] node-a unreachable after stop ($codeAfterFail)"

    Assert-Status "node-b-still-serves" $pingUrlB 200
    Assert-Status "node-b-live" $liveUrlB 200
}
finally {
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Stop-Process -Id $proxyA.Id, $proxyB.Id, $mock2.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Poc.MockBackend, TARA.Proxy.Host -ErrorAction SilentlyContinue | Stop-Process -Force
}

Write-Host "P2-01 HA lab smoke (N-1) finished."