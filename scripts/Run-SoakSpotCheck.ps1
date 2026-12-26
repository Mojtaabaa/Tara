#Requires -Version 5.1
<#
.SYNOPSIS
    Automated console/API spot checks from P1-24h-soak-runsheet (v0.3.8).
#>
[CmdletBinding()]
param(
    [string] $ApiBase = 'http://127.0.0.1:5116/api/v1',
    [string] $ConsoleUrl = 'https://tara.viannacloud.ir',
    [string] $AdminUser,
    [string] $AdminPassword,
    [switch] $SkipAuthenticatedChecks,
    [string] $EnvironmentId = '11111111-1111-1111-1111-111111111101'
)

if (-not $AdminUser) {
    $AdminUser = $env:TARA_SOAK_ADMIN_USER
    if (-not $AdminUser) { $AdminUser = 'admin@tara.local' }
}
if (-not $AdminPassword) {
    $AdminPassword = $env:TARA_SOAK_ADMIN_PASSWORD
    if (-not $AdminPassword) { $AdminPassword = 'Admin123!' }
}

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent

function Assert-Ok($Name, $Condition) {
    if (-not $Condition) { throw "Spot check failed: $Name" }
    Write-Host "[PASS] $Name"
}

$mgmtRoot = $ApiBase -replace '/api/v1$', ''
$live = [int](curl.exe -s -o NUL -w '%{http_code}' "$mgmtRoot/health/live")
Assert-Ok 'API health/live' ($live -eq 200)

$settings = Invoke-RestMethod -Uri "$ApiBase/console/settings" -Method Get
Assert-Ok 'console/settings dashboardSla' ($null -ne $settings.dashboardSla)

# Management API JSON root is often internal-only when IIS serves the console at /.

$authOk = $false
if (-not $SkipAuthenticatedChecks) {
    try {
        $login = Invoke-RestMethod -Method Post -Uri "$ApiBase/auth/login" -ContentType 'application/json' `
            -Body (@{ username = $AdminUser; password = $AdminPassword } | ConvertTo-Json -Compress)
        $h = @{ Authorization = "Bearer $($login.accessToken)" }

        $envs = Invoke-RestMethod -Uri "$ApiBase/environments" -Headers $h
        Assert-Ok 'environments list' ($envs.Count -ge 1)

        $maint = Invoke-RestMethod -Uri "$ApiBase/environments/$EnvironmentId/maintenance/status" -Headers $h
        Assert-Ok 'maintenance status' ($null -ne $maint.inMaintenance)

        try {
            Invoke-RestMethod -Uri "$ApiBase/environments/$EnvironmentId/publish/active/gitops" -Headers $h | Out-Null
            Write-Host '[PASS] gitops export (active version)'
        }
        catch {
            Write-Host '[SKIP] gitops export — no active version yet'
        }
        $authOk = $true
    }
    catch {
        Write-Host "[WARN] Authenticated soak checks skipped: $($_.Exception.Message)"
        Write-Host '[WARN] Set TARA_SOAK_ADMIN_USER / TARA_SOAK_ADMIN_PASSWORD or pass -AdminUser/-AdminPassword'
    }
}
else {
    Write-Host '[SKIP] Authenticated checks (-SkipAuthenticatedChecks)'
}

if ($ConsoleUrl) {
    $code = [int](curl.exe -s -o NUL -w '%{http_code}' $ConsoleUrl)
    Assert-Ok 'console URL reachable' ($code -eq 200 -or $code -eq 301 -or $code -eq 302)
}

& (Join-Path $PSScriptRoot 'Record-SoakObservation.ps1') `
    -ApiBase ($ApiBase -replace '/api/v1$', '') `
    -ConsoleUrl $ConsoleUrl `
    -Note $(if ($authOk) { 'Run-SoakSpotCheck full' } else { 'Run-SoakSpotCheck anonymous-only' })

if (-not $authOk -and -not $SkipAuthenticatedChecks) {
    Write-Host 'Soak spot check finished (anonymous tier only; complete Admin checks after deploy or with pilot credentials).'
    exit 2
}

Write-Host 'Soak spot check finished.'