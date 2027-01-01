#Requires -Version 5.1
<#
.SYNOPSIS
    Applies a TARA site-update package safely: detects installed components, backs up, updates and verifies health.
.DESCRIPTION
    Run from the extracted update package folder (contains Update-TaraSite.ps1 and tara.package.manifest.json).
    Automatically updates installed TARA.Proxy, TARA.Management.API (if installed) and TARA.Console; preserves sandbox\.
    Supports -Preview (no changes), -RollingProxyUpgrade, skip switches, and automatic rollback on failure.
.EXAMPLE
    Expand-Archive .\TARA-Site-Update-v0.3.9.1-*.zip -DestinationPath C:\TaraSetup
    cd C:\TaraSetup\TARA-Site-Update-v0.3.9.1-*
    .\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara
.EXAMPLE
    .\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara -Preview
#>
[CmdletBinding()]
param(
    [string] $InstallRoot = 'C:\inetpub\Tara',
    [switch] $IncludeManagementApi,
    [switch] $SkipProxy,
    [switch] $SkipManagementApi,
    [switch] $SkipConsole,
    [switch] $SkipDocs,
    [switch] $RollingProxyUpgrade,
    [string] $ProxyHealthBaseUrl = '',
    [string] $IisSiteName,
    [switch] $SkipIisRecycle,
    [switch] $NoBackup,
    [switch] $NoRollbackOnFailure,
    [switch] $SkipPackageChecksum,
    [switch] $SkipHealthCheck,
    [int] $HealthCheckTimeoutSeconds = 60,
    [switch] $Preview
)

$ErrorActionPreference = 'Stop'
$PackageRoot = $PSScriptRoot
$update = Join-Path $PackageRoot 'Update-TaraSite.ps1'
if (-not (Test-Path -LiteralPath $update)) {
    throw "Run this script from the extracted update package (missing Update-TaraSite.ps1). See README-UPDATE.md."
}

$manifestPath = Join-Path $PackageRoot 'tara.package.manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) {
    throw "Update package manifest missing at '$manifestPath'. Re-extract the ZIP and run from its folder."
}

Write-Host '=== TARA update (automatic component detection) ==='
if ($Preview) { Write-Host 'Mode: PREVIEW (no changes will be made)' }

$updateArgs = @{
    PackageRoot = $PackageRoot
    InstallRoot = $InstallRoot
}
if ($PSBoundParameters.ContainsKey('IncludeManagementApi')) { $updateArgs['IncludeManagementApi'] = $IncludeManagementApi }
if ($SkipProxy) { $updateArgs['SkipProxy'] = $true }
if ($SkipManagementApi) { $updateArgs['SkipManagementApi'] = $true }
if ($SkipConsole) { $updateArgs['SkipConsole'] = $true } else { $updateArgs['UpdateConsole'] = $true }
if (-not $SkipDocs -and (Test-Path -LiteralPath (Join-Path $PackageRoot 'docs'))) { $updateArgs['UpdateDocs'] = $true }
if ($SkipDocs) { $updateArgs['SkipDocs'] = $true }
if ($RollingProxyUpgrade) { $updateArgs['RollingProxyUpgrade'] = $true }
if ($ProxyHealthBaseUrl) { $updateArgs['ProxyHealthBaseUrl'] = $ProxyHealthBaseUrl }
if ($IisSiteName) { $updateArgs['IisSiteName'] = $IisSiteName }
if ($SkipIisRecycle) { $updateArgs['SkipIisRecycle'] = $true }
if ($NoBackup) { $updateArgs['NoBackup'] = $true }
if ($NoRollbackOnFailure) { $updateArgs['NoRollbackOnFailure'] = $true }
if ($SkipPackageChecksum) { $updateArgs['SkipPackageChecksum'] = $true }
if ($SkipHealthCheck) { $updateArgs['SkipHealthCheck'] = $true }
if ($HealthCheckTimeoutSeconds -gt 0) { $updateArgs['HealthCheckTimeoutSeconds'] = $HealthCheckTimeoutSeconds }
if ($Preview) { $updateArgs['Preview'] = $true }

& $update @updateArgs

if (-not $Preview) {
    $filesDir = Join-Path $InstallRoot 'sandbox\files'
    if (-not (Test-Path -LiteralPath $filesDir)) {
        New-Item -ItemType Directory -Path $filesDir -Force | Out-Null
        Write-Host "Created $filesDir (profile uploads persist across updates)."
    }
    Write-Host 'Update finished. Hard-refresh the browser (Ctrl+F5) to load the new Console assets.' -ForegroundColor Green
}
