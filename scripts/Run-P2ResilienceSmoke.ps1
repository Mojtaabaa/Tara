#Requires -Version 5.1
$ErrorActionPreference = "Stop"
$Root = Split-Path $PSScriptRoot -Parent

Write-Host "Building solution (Release)..."
dotnet build "$Root\TARA.slnx" -c Release | Out-Null

$env:TARA_FLAKY_FAILS = "1"
$mock1 = Start-Process dotnet -ArgumentList @(
    "run", "--project", "$Root\poc\TARA.Poc.MockBackend",
    "--launch-profile", "mock-1", "--no-build", "-c", "Release"
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 5

$env:TARA_SANDBOX_ROOT = Join-Path $Root "sandbox"
$proxy = Start-Process dotnet -ArgumentList @(
    "run", "--project", "$Root\src\DataPlane\TARA.Proxy.Host",
    "--launch-profile", "proxy-dev", "--no-build", "-c", "Release"
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 10

function Assert-Status([string]$Name, [string]$Url, [int]$Expected) {
    $code = curl.exe -s -o NUL -w "%{http_code}" $Url
    if ([int]$code -ne $Expected) {
        throw "$Name expected HTTP $Expected but got $code"
    }
    Write-Host "[PASS] $Name -> $code"
}

function Restart-Proxy {
    param([System.Diagnostics.Process]$Existing)
    if ($Existing -and -not $Existing.HasExited) {
        Stop-Process -Id $Existing.Id -Force -ErrorAction SilentlyContinue
    }
    Get-Process TARA.Proxy.Host -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    return Start-Process dotnet -ArgumentList @(
        "run", "--project", "$Root\src\DataPlane\TARA.Proxy.Host",
        "--launch-profile", "proxy-dev", "--no-build", "-c", "Release"
    ) -PassThru -WindowStyle Hidden
}

function Restart-Mock1 {
    param([System.Diagnostics.Process]$Existing)
    if ($Existing -and -not $Existing.HasExited) {
        Stop-Process -Id $Existing.Id -Force -ErrorAction SilentlyContinue
    }
    Get-Process TARA.Poc.MockBackend -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Seconds 2
    $env:TARA_FLAKY_FAILS = "1"
    return Start-Process dotnet -ArgumentList @(
        "run", "--project", "$Root\poc\TARA.Poc.MockBackend",
        "--launch-profile", "mock-1", "--no-build", "-c", "Release"
    ) -PassThru -WindowStyle Hidden
}

try {
    # P2-06 — POST without idempotency first (mock still has one flaky failure).
    $postFail = curl.exe -s -o NUL -w "%{http_code}" -X POST "http://127.0.0.1:5081/p2/flaky/api/flaky"
    if ([int]$postFail -ne 503) {
        throw "POST without idempotency expected single 503 but got $postFail"
    }
    Write-Host "[PASS] POST without idempotency-key -> $postFail (no retry)"

    $mock1 = Restart-Mock1 $mock1
    Start-Sleep -Seconds 5
    Assert-Status "safe-retry-flaky" "http://127.0.0.1:5081/p2/flaky/api/flaky" 200

    $mock1 = Restart-Mock1 $mock1
    Start-Sleep -Seconds 5
    $postOk = curl.exe -s -o NUL -w "%{http_code}" -X POST "http://127.0.0.1:5081/p2/flaky/api/flaky" -H "Idempotency-Key: smoke-1"
    if ([int]$postOk -ne 200) {
        throw "POST with Idempotency-Key expected 200 after retry but got $postOk"
    }
    Write-Host "[PASS] POST with Idempotency-Key -> $postOk"

    # Outlier detection — sandbox JSON overrides env; use TARA_CONFIG_OVERRIDE to disable circuit.
    $outlierOverride = Join-Path $env:TEMP "tara-smoke-outlier-$PID.json"
    @'
{
  "Tara": {
    "CircuitBreaker": { "Enabled": false }
  }
}
'@ | Set-Content -LiteralPath $outlierOverride -Encoding UTF8
    $env:TARA_CONFIG_OVERRIDE = $outlierOverride
    $proxy = Restart-Proxy $proxy
    Start-Sleep -Seconds 8
    for ($i = 1; $i -le 5; $i++) {
        Assert-Status "outlier-fail-$i" "http://127.0.0.1:5081/p2/circuit/api/circuit-fail" 500
    }

    $debug = curl.exe -s "http://127.0.0.1:5081/_debug/outlier/mock-1"
    if ($debug -notmatch '"ejected"\s*:\s*true') {
        throw "outlier debug expected ejected:true but got: $debug"
    }
    Write-Host "[PASS] outlier ejected mock-1"

    Assert-Status "outlier-no-dest" "http://127.0.0.1:5081/p2/circuit/api/circuit-fail" 503

    Remove-Item Env:\TARA_CONFIG_OVERRIDE -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath $outlierOverride -ErrorAction SilentlyContinue
    $proxy = Restart-Proxy $proxy
    Start-Sleep -Seconds 8

    # P2-05: trip destination circuit on mock-1 (single-destination cluster-api-a).
    for ($i = 1; $i -le 3; $i++) {
        Assert-Status "circuit-fail-attempt-$i" "http://127.0.0.1:5081/p2/circuit/api/circuit-fail" 500
    }

    Assert-Status "circuit-open-no-dest" "http://127.0.0.1:5081/p2/circuit/api/circuit-fail" 503
}
finally {
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Remove-Item Env:\TARA_FLAKY_FAILS -ErrorAction SilentlyContinue
    Remove-Item Env:\TARA_CONFIG_OVERRIDE -ErrorAction SilentlyContinue
    Stop-Process -Id $proxy.Id, $mock1.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Poc.MockBackend, TARA.Proxy.Host -ErrorAction SilentlyContinue | Stop-Process -Force
}

Write-Host "P2-05/P2-06/outlier resilience smoke finished."