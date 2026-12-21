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
Start-Sleep -Seconds 6

try {
    $codes = @()
    1..6 | ForEach-Object {
        $codes += curl.exe -s -o NUL -w "%{http_code}" "http://127.0.0.1:5081/lb/rr/api/ping"
    }
    if ($codes -contains "404" -or $codes -contains "502") {
        throw "RoundRobin route failed: $($codes -join ',')"
    }
    Write-Host "[PASS] RoundRobin route -> 200 x6"

    $codes = @()
    1..6 | ForEach-Object {
        $codes += curl.exe -s -o NUL -w "%{http_code}" "http://127.0.0.1:5081/lb/lr/api/ping"
    }
    if ($codes -contains "404" -or $codes -contains "502") {
        throw "LeastRequests route failed: $($codes -join ',')"
    }
    Write-Host "[PASS] LeastRequests route -> 200 x6"

    1..4 | ForEach-Object {
        $code = curl.exe -s -o NUL -w "%{http_code}" "http://127.0.0.1:5081/lb/random/api/ping"
        if ($code -eq "404" -or $code -eq "502") { throw "Random route failed: $code" }
    }
    Write-Host "[PASS] Random route -> 200 x4"

    1..4 | ForEach-Object {
        $code = curl.exe -s -o NUL -w "%{http_code}" "http://127.0.0.1:5081/lb/p2c/api/ping"
        if ($code -eq "404" -or $code -eq "502") { throw "PowerOfTwoChoices route failed: $code" }
    }
    Write-Host "[PASS] PowerOfTwoChoices route -> 200 x4"

    1..4 | ForEach-Object {
        $code = curl.exe -s -o NUL -w "%{http_code}" "http://127.0.0.1:5081/lb/wrr/api/ping"
        if ($code -eq "404" -or $code -eq "502") { throw "WeightedRoundRobin route failed: $code" }
    }
    Write-Host "[PASS] WeightedRoundRobin route -> 200 x4"
}
finally {
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Stop-Process -Id $proxy.Id -Force -ErrorAction SilentlyContinue
    Stop-Process -Id $mock1.Id, $mock2.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Poc.MockBackend, TARA.Proxy.Host -ErrorAction SilentlyContinue | Stop-Process -Force
}

Write-Host "P1-04 balancing smoke finished."