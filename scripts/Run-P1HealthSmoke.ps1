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

$env:TARA_SANDBOX_ROOT = Join-Path $Root "sandbox"
$proxy = Start-Process dotnet -ArgumentList @(
    "run", "--project", "$Root\src\DataPlane\TARA.Proxy.Host",
    "--launch-profile", "proxy-dev", "--no-build", "-c", "Release"
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 12

function Assert-Status([string]$Name, [string]$Url, [int]$Expected) {
    $code = curl.exe -s -o NUL -w "%{http_code}" $Url
    if ([int]$code -ne $Expected) {
        throw "$Name expected HTTP $Expected but got $code"
    }
    Write-Host "[PASS] $Name -> $code"
}

try {
    Assert-Status "lb-health-healthy" "http://127.0.0.1:5081/lb/health/api/ping" 200

    Stop-Process -Id $mock1.Id, $mock2.Id -Force
    Start-Sleep -Seconds 12
    Assert-Status "lb-health-all-down" "http://127.0.0.1:5081/lb/health/api/ping" 503
}
finally {
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Stop-Process -Id $proxy.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Poc.MockBackend, TARA.Proxy.Host -ErrorAction SilentlyContinue | Stop-Process -Force
}

Write-Host "P1-06 health strict smoke finished."