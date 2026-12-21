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

try {
    # P2-06 first — circuit test below opens mock-1 and would block the same cluster.
    Assert-Status "safe-retry-flaky" "http://127.0.0.1:5081/p2/flaky/api/flaky" 200

    # P2-05: trip destination circuit on mock-1 (single-destination cluster-api-a).
    for ($i = 1; $i -le 3; $i++) {
        Assert-Status "circuit-fail-attempt-$i" "http://127.0.0.1:5081/p2/circuit/api/circuit-fail" 500
    }

    Assert-Status "circuit-open-no-dest" "http://127.0.0.1:5081/p2/circuit/api/circuit-fail" 503
}
finally {
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Remove-Item Env:\TARA_FLAKY_FAILS -ErrorAction SilentlyContinue
    Stop-Process -Id $proxy.Id, $mock1.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Poc.MockBackend, TARA.Proxy.Host -ErrorAction SilentlyContinue | Stop-Process -Force
}

Write-Host "P2-05/P2-06 resilience smoke finished."