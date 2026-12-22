#Requires -Version 5.1
<#
.SYNOPSIS
    P2-04 smoke — POST /ops/drain marks /health/ready unhealthy on loopback.
#>
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$base = 'http://127.0.0.1:5081'

Write-Host "Building proxy (Release)..."
dotnet build "$Root\src\DataPlane\TARA.Proxy.Host\TARA.Proxy.Host.csproj" -c Release | Out-Null

$env:TARA_SANDBOX_ROOT = Join-Path $Root 'sandbox'
$proxy = Start-Process dotnet -ArgumentList @(
    'run', '--project', (Join-Path $Root 'src\DataPlane\TARA.Proxy.Host\TARA.Proxy.Host.csproj'),
    '--launch-profile', 'proxy-dev', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden -WorkingDirectory $Root

try {
    for ($i = 0; $i -lt 30; $i++) {
        Start-Sleep -Seconds 1
        if ((curl.exe -s -o NUL -w '%{http_code}' "$base/health/ready") -eq '200') { break }
    }

    $readyBefore = [int](curl.exe -s -o NUL -w '%{http_code}' "$base/health/ready")
    if ($readyBefore -ne 200) { throw "Expected ready=200 before drain, got $readyBefore" }

    $drain = [int](curl.exe -s -o NUL -w '%{http_code}' -X POST "$base/ops/drain")
    if ($drain -notin 200, 204) { throw "Drain failed with HTTP $drain" }

  $readyAfter = 0
    for ($j = 0; $j -lt 10; $j++) {
        Start-Sleep -Seconds 1
        $readyAfter = [int](curl.exe -s -o NUL -w '%{http_code}' "$base/health/ready")
        if ($readyAfter -eq 503) { break }
    }
    if ($readyAfter -ne 503) { throw "Expected ready=503 after drain, got $readyAfter" }

    Write-Host '[PASS] P2 ops drain smoke'
}
finally {
    Stop-Process -Id $proxy.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Proxy.Host -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
}