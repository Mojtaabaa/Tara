#Requires -Version 5.1
$ErrorActionPreference = "Stop"
$Root = Split-Path $PSScriptRoot -Parent

Write-Host "Building PoC (Release)..."
dotnet build "$Root\TARA.slnx" -c Release | Out-Null

$mock1 = Start-Process dotnet -ArgumentList @(
    "run", "--project", "$Root\poc\TARA.Poc.MockBackend",
    "--launch-profile", "mock-1", "--no-build", "-c", "Release"
) -PassThru -WindowStyle Hidden
$mock2 = Start-Process dotnet -ArgumentList @(
    "run", "--project", "$Root\poc\TARA.Poc.MockBackend",
    "--launch-profile", "mock-2", "--no-build", "-c", "Release"
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 5
$proxy = Start-Process dotnet -ArgumentList @(
    "run", "--project", "$Root\poc\TARA.Poc.Proxy",
    "--no-build", "-c", "Release"
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 6

function Assert-Status([string]$Name, [scriptblock]$Request, [int]$Expected) {
    $code = & $Request
    if ($code -ne $Expected) {
        throw "$Name expected HTTP $Expected but got $code"
    }
    Write-Host "[PASS] $Name -> $code"
}

try {
    Assert-Status "path-route" { (curl.exe -s -o NUL -w "%{http_code}" http://127.0.0.1:5080/service-b/api/ping) } 200
    Assert-Status "host-route" { (curl.exe -s -o NUL -w "%{http_code}" -H "Host: api-a.local" http://127.0.0.1:5080/api/ping) } 200
    Assert-Status "proxy-live" { (curl.exe -s -o NUL -w "%{http_code}" http://127.0.0.1:5080/health/live) } 200

    Stop-Process -Id $mock1.Id, $mock2.Id -Force
    Start-Sleep -Seconds 15
    $code = curl.exe -s -o NUL -w "%{http_code}" http://127.0.0.1:5080/lb/rr/api/ping
  Write-Host "no-backends response: $code (expect 502 or 503)"
}
finally {
    Stop-Process -Id $proxy.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Poc.MockBackend, TARA.Poc.Proxy -ErrorAction SilentlyContinue | Stop-Process -Force
}

Write-Host "P0 smoke finished."