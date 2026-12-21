#Requires -Version 5.1
$ErrorActionPreference = "Stop"
$Root = Split-Path $PSScriptRoot -Parent

Write-Host "Building solution (Release)..."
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

$sandboxRoot = Join-Path $Root "sandbox"
$previousSandbox = $env:TARA_SANDBOX_ROOT
$env:TARA_SANDBOX_ROOT = $sandboxRoot

$proxy = Start-Process dotnet -ArgumentList @(
    "run", "--project", "$Root\src\DataPlane\TARA.Proxy.Host",
    "--launch-profile", "proxy-dev", "--no-build", "-c", "Release"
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
    Assert-Status "path-route" { (curl.exe -s -o NUL -w "%{http_code}" http://127.0.0.1:5081/service-b/api/ping) } 200
    Assert-Status "host-route" { (curl.exe -s -o NUL -w "%{http_code}" -H "Host: api-a.local" http://127.0.0.1:5081/api/ping) } 200
    Assert-Status "unmatched-404" { (curl.exe -s -o NUL -w "%{http_code}" http://127.0.0.1:5081/unknown) } 404
    Assert-Status "proxy-live" { (curl.exe -s -o NUL -w "%{http_code}" http://127.0.0.1:5081/health/live) } 200
}
finally {
    if ($null -ne $previousSandbox) { $env:TARA_SANDBOX_ROOT = $previousSandbox } else { Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue }
    Stop-Process -Id $proxy.Id -Force -ErrorAction SilentlyContinue
    Stop-Process -Id $mock1.Id, $mock2.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Poc.MockBackend, TARA.Proxy.Host -ErrorAction SilentlyContinue | Stop-Process -Force
}

Write-Host "P1-02 routing smoke finished."