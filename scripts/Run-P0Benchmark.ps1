#Requires -Version 5.1
<#
.SYNOPSIS
  P0-04 latency baseline: direct mock backend vs YARP proxy (same route).
.NOTES
  Not a formal NBomber/k6 soak — engineering PoC sample for NFR-02 comparison.
#>
param(
    [int]$Iterations = 500,
    [int]$Warmup = 50
)

$ErrorActionPreference = "Stop"
$Root = Split-Path $PSScriptRoot -Parent
$ReportDir = Join-Path $Root "docs\Development"
$ReportPath = Join-Path $ReportDir "P0-04-performance-baseline.md"

function Get-Percentile([double[]]$sorted, [double]$p) {
    if ($sorted.Count -eq 0) { return 0 }
    $k = [math]::Ceiling(($p / 100.0) * $sorted.Count) - 1
    if ($k -lt 0) { $k = 0 }
    if ($k -ge $sorted.Count) { $k = $sorted.Count - 1 }
    return $sorted[$k]
}

function Measure-Endpoint {
    param([string]$Name, [string]$Url, [hashtable]$Headers, [int]$Count, [int]$WarmupCount)
    $swTotal = [System.Diagnostics.Stopwatch]::new()
    $samples = New-Object System.Collections.Generic.List[double]

    for ($i = 0; $i -lt $WarmupCount + $Count; $i++) {
        $sw = [System.Diagnostics.Stopwatch]::StartNew()
        $args = @("-s", "-o", "NUL", "-w", "%{http_code}", $Url)
        if ($Headers) {
            foreach ($k in $Headers.Keys) { $args += @("-H", "$k`:$($Headers[$k])") }
        }
        $code = & curl.exe @args
        $sw.Stop()
        if ($code -ne "200") { throw "$Name warmup/request failed HTTP $code" }
        if ($i -ge $WarmupCount) { [void]$samples.Add($sw.Elapsed.TotalMilliseconds) }
    }

    $arr = $samples | Sort-Object
    [pscustomobject]@{
        Name     = $Name
        Count    = $Count
        MinMs    = ($arr | Measure-Object -Minimum).Minimum
        MeanMs   = ($arr | Measure-Object -Average).Average
        P50Ms    = Get-Percentile $arr 50
        P95Ms    = Get-Percentile $arr 95
        P99Ms    = Get-Percentile $arr 99
        MaxMs    = ($arr | Measure-Object -Maximum).Maximum
    }
}

function Stop-TaraPocProcesses {
    Get-Process TARA.Poc.MockBackend, TARA.Poc.Proxy -ErrorAction SilentlyContinue | Stop-Process -Force
    Get-Process dotnet -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "*TARA*" } | Stop-Process -Force -ErrorAction SilentlyContinue
}

Write-Host "Building Release..."
dotnet build "$Root\TARA.slnx" -c Release | Out-Null
Stop-TaraPocProcesses
Start-Sleep -Seconds 2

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
Start-Sleep -Seconds 8

function Wait-Http200([string]$Url, [int]$MaxSeconds = 30) {
    $deadline = (Get-Date).AddSeconds($MaxSeconds)
    while ((Get-Date) -lt $deadline) {
        $code = curl.exe -s -o NUL -w "%{http_code}" $Url
        if ($code -eq "200") { return }
        Start-Sleep -Milliseconds 500
    }
    throw "Timeout waiting for 200: $Url"
}

try {
    Wait-Http200 "http://127.0.0.1:5101/health"
    Wait-Http200 "http://127.0.0.1:5102/health"
    Wait-Http200 "http://127.0.0.1:5080/health/live"
    Wait-Http200 "http://127.0.0.1:5080/service-b/api/ping"

    $directUrl = "http://127.0.0.1:5101/api/ping"
    $proxyUrl = "http://127.0.0.1:5080/service-b/api/ping"

    Write-Host "Warmup $Warmup + measure $Iterations per path..."
    $direct = Measure-Endpoint -Name "direct-mock" -Url $directUrl -Headers $null -Count $Iterations -WarmupCount $Warmup
    $proxied = Measure-Endpoint -Name "via-yarp" -Url $proxyUrl -Headers $null -Count $Iterations -WarmupCount $Warmup

    $overheadP50 = $proxied.P50Ms - $direct.P50Ms
    $overheadP95 = $proxied.P95Ms - $direct.P95Ms
    $overheadP99 = $proxied.P99Ms - $direct.P99Ms

    $cpu = (Get-CimInstance Win32_Processor | Select-Object -First 1).Name
    $ramGb = [math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB, 1)
    $os = (Get-CimInstance Win32_OperatingSystem).Caption
    $utc = (Get-Date).ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss")

    $md = @"
# P0-04 — Performance baseline (PoC)

| Field | Value |
|-------|--------|
| Backlog | P0-04 |
| Test case | TC-P0-04 |
| Generated (UTC) | $utc |
| Tool | ``scripts/Run-P0Benchmark.ps1`` |

## Environment

| Item | Value |
|------|--------|
| OS | $os |
| CPU | $cpu |
| RAM | ${ramGb} GB |
| .NET SDK | $(dotnet --version) |
| Workload | GET ``/api/ping`` JSON, no TLS, loopback |
| Iterations | $Iterations (warmup $Warmup) |
| Proxy | YARP 2.3.0, path ``/service-b`` → mock |

## Latency (ms) — client-side (curl)

| Path | Min | Mean | P50 | P95 | P99 | Max |
|------|-----|------|-----|-----|-----|-----|
| Direct mock | $($direct.MinMs.ToString('F2')) | $($direct.MeanMs.ToString('F2')) | $($direct.P50Ms.ToString('F2')) | $($direct.P95Ms.ToString('F2')) | $($direct.P99Ms.ToString('F2')) | $($direct.MaxMs.ToString('F2')) |
| Via YARP | $($proxied.MinMs.ToString('F2')) | $($proxied.MeanMs.ToString('F2')) | $($proxied.P50Ms.ToString('F2')) | $($proxied.P95Ms.ToString('F2')) | $($proxied.P99Ms.ToString('F2')) | $($proxied.MaxMs.ToString('F2')) |
| **Overhead (proxy − direct)** | — | — | $($overheadP50.ToString('F2')) | $($overheadP95.ToString('F2')) | $($overheadP99.ToString('F2')) | — |

## NFR-02 engineering targets (not contractual SLA)

| Metric | Target (SRS) | This run |
|--------|----------------|----------|
| Proxy overhead P95 | ≤ 5 ms | $($overheadP95.ToString('F2')) ms |
| Proxy overhead P99 | ≤ 10 ms | $($overheadP99.ToString('F2')) ms |

**Interpretation:** Loopback, tiny payload, single client, **curl process spawn** per request — high jitter. Overhead = difference of percentiles (not percentile of differences); negative tail values can occur when direct path is noisier. **Do not treat this run as NFR-02 pass/fail.** Production baseline needs Windows Server 2022, TLS, agreed payload, and k6/NBomber per ``06_Test_Plan.md``.

## Not measured in this script

- HTTP/2 explicit ALPN matrix (TC-P0-02 partial)
- 10k RPS / 20k connections (NFR-03)
- 24h soak (P1-20)

## Reproduce

```powershell
C:\Projects\Tara\scripts\Run-P0Benchmark.ps1 -Iterations 500 -Warmup 50
```
"@

    Set-Content -Path $ReportPath -Value $md -Encoding UTF8
    Write-Host "Report written: $ReportPath"
    Write-Host "Overhead P95=$($overheadP95.ToString('F2'))ms P99=$($overheadP99.ToString('F2'))ms"
}
finally {
    Stop-Process -Id $mock1.Id, $mock2.Id, $proxy.Id -Force -ErrorAction SilentlyContinue
    Stop-TaraPocProcesses
}