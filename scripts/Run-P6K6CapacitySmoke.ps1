#Requires -Version 5.1
<#
.SYNOPSIS
    P6-06 — minimal k6 capacity check against proxy /health/live (skipped if k6 not installed).
#>
[CmdletBinding()]
param(
    [string] $ProxyBase = 'http://127.0.0.1:5081',
    [int] $Vus = 5,
    [string] $Duration = '30s',
    [int] $P95ThresholdMs = 500
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$k6Script = Join-Path $PSScriptRoot 'k6\pilot-proxy-health.js'
$artifacts = Join-Path $Root 'artifacts'
if (-not (Test-Path $artifacts)) { New-Item -ItemType Directory -Path $artifacts | Out-Null }

if (-not (Get-Command k6 -ErrorAction SilentlyContinue)) {
    Write-Host '[SKIP] k6 not on PATH — install from https://grafana.com/docs/k6/latest/set-up/install-k6/'
    exit 0
}

$summaryPath = Join-Path $artifacts "k6-pilot-$(Get-Date -Format 'yyyyMMdd-HHmmss').json"
$sandbox = Join-Path $Root 'sandbox'
$proxyProc = $null

function Test-ProxyLive {
    try {
        return [int](curl.exe -s -o NUL -w '%{http_code}' "$ProxyBase/health/live") -eq 200
    }
    catch { return $false }
}

if (-not (Test-ProxyLive)) {
    dotnet build "$Root\TARA.slnx" -c Release | Out-Null
    $env:TARA_SANDBOX_ROOT = $sandbox
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $proxyProc = Start-Process dotnet -ArgumentList @(
        'run', '--project', (Join-Path $Root 'src\DataPlane\TARA.Proxy.Host'),
        '--launch-profile', 'proxy-dev', '--no-build', '-c', 'Release'
    ) -PassThru -WindowStyle Hidden -WorkingDirectory $Root
    for ($i = 0; $i -lt 45; $i++) {
        Start-Sleep 1
        if (Test-ProxyLive) { break }
    }
    if (-not (Test-ProxyLive)) { throw 'Proxy did not become healthy for k6 smoke' }
}

try {
    $env:TARA_PROXY_BASE = $ProxyBase
    $env:K6_VUS = "$Vus"
    $env:K6_DURATION = $Duration
    $env:K6_P95_MS = "$P95ThresholdMs"
    & k6 run --summary-export $summaryPath $k6Script
    if ($LASTEXITCODE -ne 0) { throw "k6 thresholds failed (exit $LASTEXITCODE)" }
    Write-Host "[PASS] k6 capacity smoke summary: $summaryPath"
}
finally {
    if ($proxyProc) {
        Stop-Process -Id $proxyProc.Id -Force -ErrorAction SilentlyContinue
        Get-Process TARA.Proxy.Host -ErrorAction SilentlyContinue | Stop-Process -Force
    }
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
}