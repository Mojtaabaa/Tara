#Requires -Version 5.1
<#
.SYNOPSIS
    P2-04 rolling proxy upgrade — drain, update binaries, restart (single Windows service).
#>
[CmdletBinding()]
param(
    [string] $InstallRoot = 'C:\inetpub\Tara',
    [string] $RepoRoot,
    [string] $ProxyHealthBaseUrl = 'http://127.0.0.1:5080',
    [int] $DrainTimeoutSeconds = 60,
    [int] $ReadyTimeoutSeconds = 120
)

$ErrorActionPreference = 'Stop'
if (-not $RepoRoot) {
    throw 'RepoRoot (update package root) is required.'
}

. (Join-Path $InstallRoot 'deployment\WindowsService\TaraWindowsService.Common.ps1')
Assert-TaraAdministrator

$base = $ProxyHealthBaseUrl.TrimEnd('/')
$liveUrl = "$base/health/live"
$readyUrl = "$base/health/ready"
$drainUrl = "$base/ops/drain"

function Test-HttpStatus {
    param([string]$Url, [int]$Expected)
    try {
        $code = [int](curl.exe -s -o NUL -w '%{http_code}' $Url)
        return $code -eq $Expected
    }
    catch {
        return $false
    }
}

function Wait-ForStatus {
    param([string]$Url, [int]$Expected, [int]$TimeoutSeconds)
    for ($i = 0; $i -lt $TimeoutSeconds; $i++) {
        if (Test-HttpStatus -Url $Url -Expected $Expected) {
            return $true
        }
        Start-Sleep -Seconds 1
    }
    return $false
}

Write-Host "[1/5] Preconditions — proxy ready on $readyUrl"
if (-not (Wait-ForStatus -Url $readyUrl -Expected 200 -TimeoutSeconds 30)) {
    throw 'Proxy is not ready before upgrade.'
}

Write-Host "[2/5] Begin drain (loopback POST $drainUrl)"
$drainCode = [int](curl.exe -s -o NUL -w '%{http_code}' -X POST $drainUrl)
if ($drainCode -notin 204, 200) {
    throw "Drain request failed with HTTP $drainCode"
}

Write-Host "[3/5] Wait for readiness unhealthy (draining)"
if (-not (Wait-ForStatus -Url $readyUrl -Expected 503 -TimeoutSeconds $DrainTimeoutSeconds)) {
    Write-Warning 'Readiness did not report unhealthy within timeout; continuing with stop.'
}

Write-Host "[4/5] Update proxy binaries"
& (Join-Path $InstallRoot 'deployment\WindowsService\Update-TaraProxyService.ps1') `
    -InstallRoot $InstallRoot -RepoRoot $RepoRoot -SkipPublish

Write-Host "[5/5] Wait for proxy ready after restart"
if (-not (Wait-ForStatus -Url $readyUrl -Expected 200 -TimeoutSeconds $ReadyTimeoutSeconds)) {
    throw 'Proxy did not become ready after upgrade.'
}

Write-Host 'Rolling proxy upgrade finished successfully.'