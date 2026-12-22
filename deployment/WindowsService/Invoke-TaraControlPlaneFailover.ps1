#Requires -Version 5.1
<#
.SYNOPSIS
    P2-03 — controlled Active-Passive promotion/demotion with operations audit (TC-P2-03).
.DESCRIPTION
    Run **DemoteActive** on the current active host before DNS/VIP cutover.
    Run **PromoteStandby** on the standby host after VIP points here.
    Audit JSONL: {InstallRoot}\ops-audit\operations-YYYYMMDD.jsonl
#>
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)]
    [ValidateSet('Status', 'DemoteActive', 'PromoteStandby')]
    [string] $Action,
    [string] $InstallRoot = 'C:\inetpub\Tara',
    [string] $ProxyHealthBaseUrl = 'http://127.0.0.1:5080',
    [string] $ManagementReadyUrl = 'http://127.0.0.1:5116/health/ready',
    [switch] $IncludeIisConsole,
    [string] $IisSiteName = 'TARA.Console'
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'TaraWindowsService.Common.ps1')
. (Join-Path $PSScriptRoot 'TaraOperationsAudit.ps1')

Assert-TaraAdministrator
$settings = Get-TaraInstallSettings
$proxySvc = $settings.ProxyServiceName
$apiSvc = $settings.ManagementServiceName

function Get-ServiceRunning([string] $Name) {
    $s = Get-Service -Name $Name -ErrorAction SilentlyContinue
    if (-not $s) { return $null }
    return $s.Status -eq 'Running'
}

function Test-HttpStatus {
    param([string] $Url, [int] $Expected)
    try {
        $code = [int](curl.exe -s -o NUL -w '%{http_code}' $Url)
        return $code -eq $Expected
    }
    catch {
        return $false
    }
}

function Wait-HttpStatus {
    param([string] $Url, [int] $Expected, [int] $TimeoutSeconds)
    for ($i = 0; $i -lt $TimeoutSeconds; $i++) {
        if (Test-HttpStatus -Url $Url -Expected $Expected) { return $true }
        Start-Sleep -Seconds 1
    }
    return $false
}

function Invoke-DrainProxy {
    $base = $ProxyHealthBaseUrl.TrimEnd('/')
    $drainUrl = "$base/ops/drain"
    $readyUrl = "$base/health/ready"
    Write-Host "Draining proxy via POST $drainUrl ..."
    $drainCode = [int](curl.exe -s -o NUL -w '%{http_code}' -X POST $drainUrl)
    if ($drainCode -notin 204, 200) {
        throw "Drain failed with HTTP $drainCode"
    }
    if (-not (Wait-HttpStatus -Url $readyUrl -Expected 503 -TimeoutSeconds 60)) {
        Write-Warning 'Readiness did not report 503 within 60s; continuing.'
    }
}

if ($Action -eq 'Status') {
    Write-Host "InstallRoot: $InstallRoot"
    Write-Host "Proxy service ($proxySvc): $(if (Get-ServiceRunning $proxySvc) { 'Running' } else { 'Stopped' })"
    Write-Host "API service ($apiSvc): $(if (Get-ServiceRunning $apiSvc) { 'Running' } else { 'Stopped' })"
    if ($IncludeIisConsole) {
        Import-Module WebAdministration -ErrorAction SilentlyContinue
        $state = (Get-Website -Name $IisSiteName -ErrorAction SilentlyContinue).State
        Write-Host "IIS site ($IisSiteName): $state"
    }
    $ready = "$($ProxyHealthBaseUrl.TrimEnd('/'))/health/ready"
    Write-Host "Proxy ready ($ready): $(Test-HttpStatus -Url $ready -Expected 200)"
    Write-Host "API ready ($ManagementReadyUrl): $(Test-HttpStatus -Url $ManagementReadyUrl -Expected 200)"
    exit 0
}

if ($Action -eq 'DemoteActive') {
    if (-not $PSCmdlet.ShouldProcess($env:COMPUTERNAME, 'DemoteActive (drain + stop TARA services)')) {
        exit 0
    }

    try {
        if (Get-ServiceRunning $proxySvc) {
            Invoke-DrainProxy
        }
        Stop-Service -Name $proxySvc -Force -ErrorAction SilentlyContinue
        Stop-Service -Name $apiSvc -Force -ErrorAction SilentlyContinue
        if ($IncludeIisConsole) {
            Import-Module WebAdministration -ErrorAction Stop
            if (Get-Website -Name $IisSiteName -ErrorAction SilentlyContinue) {
                Stop-Website -Name $IisSiteName
            }
        }
        $log = Write-TaraOperationsAuditEntry -InstallRoot $InstallRoot -Action 'P2-03.DemoteActive' -Outcome 'Success' `
            -Detail 'Services stopped after proxy drain'
        Write-Host "Demote complete. Audit: $log"
    }
    catch {
        Write-TaraOperationsAuditEntry -InstallRoot $InstallRoot -Action 'P2-03.DemoteActive' -Outcome 'Failed' -Detail $_.Exception.Message | Out-Null
        throw
    }
    exit 0
}

if ($Action -eq 'PromoteStandby') {
    if (-not $PSCmdlet.ShouldProcess($env:COMPUTERNAME, 'PromoteStandby (start TARA services + verify ready)')) {
        exit 0
    }

    try {
        Start-Service -Name $apiSvc
        if (-not (Wait-HttpStatus -Url $ManagementReadyUrl -Expected 200 -TimeoutSeconds 120)) {
            throw 'Management API did not become ready within 120s.'
        }
        Start-Service -Name $proxySvc
        $proxyReady = "$($ProxyHealthBaseUrl.TrimEnd('/'))/health/ready"
        if (-not (Wait-HttpStatus -Url $proxyReady -Expected 200 -TimeoutSeconds 120)) {
            throw 'Proxy did not become ready within 120s.'
        }
        if ($IncludeIisConsole) {
            Import-Module WebAdministration -ErrorAction Stop
            if (Get-Website -Name $IisSiteName -ErrorAction SilentlyContinue) {
                Start-Website -Name $IisSiteName
            }
        }
        $log = Write-TaraOperationsAuditEntry -InstallRoot $InstallRoot -Action 'P2-03.PromoteStandby' -Outcome 'Success' `
            -Detail 'Services started; health/ready OK'
        Write-Host "Promote complete. Audit: $log"
        Write-Host 'Update VIP/DNS to this host if not already done.'
    }
    catch {
        Write-TaraOperationsAuditEntry -InstallRoot $InstallRoot -Action 'P2-03.PromoteStandby' -Outcome 'Failed' -Detail $_.Exception.Message | Out-Null
        throw
    }
    exit 0
}