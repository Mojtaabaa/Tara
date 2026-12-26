#Requires -Version 5.1
<#
.SYNOPSIS
    Upgrades TARA from an offline site-update package (binaries + console; sandbox preserved).
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [string] $PackageRoot,
    [switch] $IncludeManagementApi,
    [switch] $UpdateConsole,
    [switch] $UpdateDocs,
    [switch] $RollingProxyUpgrade,
    [string] $ProxyHealthBaseUrl = 'http://127.0.0.1:5080',
    [switch] $ConsoleOnly,
    [switch] $RecycleIisAppPool,
    [switch] $Force
)

$ErrorActionPreference = 'Stop'

if (-not $PackageRoot) {
    $PackageRoot = $PSScriptRoot
}

$manifestPath = Join-Path $PackageRoot 'tara.package.manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) {
    throw "Package manifest not found at '$manifestPath'."
}

$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
if ($manifest.packageKind -and $manifest.packageKind -notin @('site-update', 'site-install')) {
    Write-Warning "Unexpected packageKind '$($manifest.packageKind)'."
}

$settingsPath = Join-Path $PackageRoot 'deployment\WindowsService\tara.install.settings.psd1'
if (-not (Test-Path -LiteralPath $settingsPath)) {
    throw "Installer settings missing under package."
}
$settings = Import-PowerShellDataFile -Path $settingsPath

if (-not $InstallRoot) {
    $InstallRoot = $settings.DefaultInstallRoot
}

. (Join-Path $PackageRoot 'deployment\WindowsService\TaraWindowsService.Common.ps1')
Assert-TaraAdministrator

$proxyExe = Join-Path $PackageRoot "$($settings.ProxyFolderName)\$($settings.ProxyFolderName).exe"
if (-not (Test-Path -LiteralPath $proxyExe)) {
    throw "Update package is missing proxy binaries at '$proxyExe'. Use Build-TaraSiteUpdatePackage.ps1."
}

if ($IncludeManagementApi) {
    $apiExe = Join-Path $PackageRoot "$($settings.ManagementFolderName)\$($settings.ManagementFolderName).exe"
    if (-not (Test-Path -LiteralPath $apiExe)) {
        throw "Management API upgrade requested but binaries not found at '$apiExe'."
    }
}

if (-not $UpdateConsole) {
    $UpdateConsole = Test-Path -LiteralPath (Join-Path $PackageRoot 'TARA.Console')
}

Write-Host "TARA site update"
Write-Host "  Package:  $(Resolve-Path -LiteralPath $PackageRoot)"
Write-Host "  Install:  $InstallRoot"
Write-Host "  Version:  $($manifest.version)"
Write-Host "  sandbox:  preserved (not overwritten)"
if ($ConsoleOnly) {
    Write-Host "  mode:     console-only (Windows services not touched)"
}

$installerDir = Join-Path $InstallRoot 'deployment\WindowsService'
if (-not (Test-Path -LiteralPath $installerDir)) {
    New-Item -ItemType Directory -Path $installerDir -Force | Out-Null
}

$scriptPayload = Join-Path $PackageRoot 'deployment\WindowsService'
robocopy $scriptPayload $installerDir /E /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
if ($LASTEXITCODE -ge 8) {
    throw "Failed to refresh deployment scripts (robocopy exit $LASTEXITCODE)."
}

$commonArgs = @{
    InstallRoot = $InstallRoot
    RepoRoot    = $PackageRoot
    SkipPublish = $true
}
# -Force on this script is accepted for backward CLI compatibility but is not used during site-update
# (child Update-*Service.ps1 scripts do not define -Force; install scripts do).
if ($Force.IsPresent) {
    Write-Host 'Note: -Force is ignored for site-update (use Install-* -Force for service repair).'
}

if ($ConsoleOnly) {
    if ($UpdateConsole) {
        $consoleSource = Join-Path $PackageRoot 'TARA.Console'
        $consoleDest = Join-Path $InstallRoot 'TARA.Console'
        if (-not (Test-Path -LiteralPath $consoleSource)) {
            throw "Console payload missing under package."
        }
        Write-Host "Updating console static files -> $consoleDest"
        New-Item -ItemType Directory -Path $consoleDest -Force | Out-Null
        robocopy $consoleSource $consoleDest /MIR /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "Console robocopy failed with exit code $LASTEXITCODE."
        }
    }
    if ($UpdateDocs) {
        $docsSource = Join-Path $PackageRoot 'docs'
        $docsDest = Join-Path $InstallRoot 'docs'
        if (Test-Path -LiteralPath $docsSource) {
            New-Item -ItemType Directory -Path $docsDest -Force | Out-Null
            robocopy $docsSource $docsDest /E /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
            if ($LASTEXITCODE -ge 8) {
                throw "Docs robocopy failed with exit code $LASTEXITCODE."
            }
        }
    }
    if ($RecycleIisAppPool -or $UpdateConsole) {
        Restart-TaraConsoleIisAppPool
    }
    Write-Host @"

Console-only update complete (services unchanged).
Hard-refresh the browser (Ctrl+F5) to load new JS/CSS/images.

"@
    exit 0
}

if ($RollingProxyUpgrade) {
    & (Join-Path $installerDir 'Invoke-TaraRollingProxyUpgrade.ps1') `
        -InstallRoot $InstallRoot -RepoRoot $PackageRoot -ProxyHealthBaseUrl $ProxyHealthBaseUrl
}
else {
    & (Join-Path $installerDir 'Update-TaraProxyService.ps1') @commonArgs
}

if ($IncludeManagementApi) {
    & (Join-Path $installerDir 'Update-TaraManagementApiService.ps1') @commonArgs
}

if ($UpdateConsole) {
    $consoleSource = Join-Path $PackageRoot 'TARA.Console'
    $consoleDest = Join-Path $InstallRoot 'TARA.Console'
    if (Test-Path -LiteralPath $consoleSource) {
        Write-Host "Updating console static files -> $consoleDest"
        New-Item -ItemType Directory -Path $consoleDest -Force | Out-Null
        robocopy $consoleSource $consoleDest /MIR /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "Console robocopy failed with exit code $LASTEXITCODE."
        }
        if ($RecycleIisAppPool) {
            Restart-TaraConsoleIisAppPool
        }
    }
}

if ($UpdateDocs) {
    $docsSource = Join-Path $PackageRoot 'docs'
    $docsDest = Join-Path $InstallRoot 'docs'
    if (Test-Path -LiteralPath $docsSource) {
        New-Item -ItemType Directory -Path $docsDest -Force | Out-Null
        robocopy $docsSource $docsDest /E /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "Docs robocopy failed with exit code $LASTEXITCODE."
        }
    }
}

Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $InstallRoot 'tara.package.manifest.json') -Force
if (Test-Path -LiteralPath (Join-Path $PackageRoot 'SHA256SUMS.json')) {
    Copy-Item -LiteralPath (Join-Path $PackageRoot 'SHA256SUMS.json') -Destination (Join-Path $InstallRoot 'SHA256SUMS.json') -Force
}

Write-Host @"

Site update complete.
  Install root: $InstallRoot
  sandbox: unchanged — review release notes for new config keys
  Optional: run smoke tests from docs or scripts\ on a dev machine

"@