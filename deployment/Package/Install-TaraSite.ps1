#Requires -Version 5.1
<#
.SYNOPSIS
    Installs TARA from an offline site package (no SDK required on the server).
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [string] $PackageRoot,
    [switch] $IncludeManagementApi,
    [switch] $ConfigureIis,
    [int] $IisHttpPort,
    [int] $IisHttpsPort,
    [string] $IisHostName,
    [switch] $IisEnableHttps,
    [string] $IisSslThumbprint,
    [switch] $IisHttpsOnly,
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

Write-Host "TARA site install -> $InstallRoot"
New-Item -ItemType Directory -Path $InstallRoot -Force | Out-Null

$payloadItems = @(
    $settings.ProxyFolderName
    $settings.ManagementFolderName
    'TARA.Console'
    'sandbox'
    'deployment'
    'docs'
    'tara.package.manifest.json'
    'SHA256SUMS.json'
    'README-INSTALL.md'
    'Install-TaraSite.ps1'
    'Install-TaraIisConsole.ps1'
)

foreach ($item in $payloadItems) {
    $source = Join-Path $PackageRoot $item
    if (-not (Test-Path -LiteralPath $source)) {
        continue
    }

    $target = Join-Path $InstallRoot $item
    if ($item -eq 'sandbox' -and (Test-Path -LiteralPath (Join-Path $target 'TARA.Proxy.Host\appsettings.json'))) {
        Write-Host "Preserving existing sandbox at '$target'."
        continue
    }

    if (Test-Path -LiteralPath $target) {
        Remove-Item -LiteralPath $target -Recurse -Force -ErrorAction SilentlyContinue
    }

    Copy-Item -Path $source -Destination $target -Recurse -Force
}

$installerDir = Join-Path $InstallRoot 'deployment\WindowsService'
$commonArgs = @{
    InstallRoot = $InstallRoot
    RepoRoot      = $InstallRoot
    SkipPublish   = $true
}
if ($Force) { $commonArgs['Force'] = $true }

& (Join-Path $installerDir 'Install-TaraProxyService.ps1') @commonArgs

if ($IncludeManagementApi) {
    & (Join-Path $installerDir 'Install-TaraManagementApiService.ps1') @commonArgs
}

if ($ConfigureIis) {
    $iisArgs = @{
        InstallRoot = $InstallRoot
        PackageRoot = $PackageRoot
    }
    if ($IisHttpPort) { $iisArgs['HttpPort'] = $IisHttpPort }
    if ($IisHttpsPort) { $iisArgs['HttpsPort'] = $IisHttpsPort }
    if ($IisHostName) { $iisArgs['HostName'] = $IisHostName }
    if ($IisEnableHttps) { $iisArgs['EnableHttps'] = $true }
    if ($IisSslThumbprint) { $iisArgs['SslThumbprint'] = $IisSslThumbprint }
    if ($IisHttpsOnly) {
        $iisArgs['HttpEnabled'] = $false
        $iisArgs['EnableHttps'] = $true
    }
    & (Join-Path $PackageRoot 'Install-TaraIisConsole.ps1') @iisArgs
}

Write-Host @"

Site installation complete.
  Install root: $InstallRoot
  Console static files: $(Join-Path $InstallRoot 'TARA.Console')
  Edit SQL connection: $(Join-Path $InstallRoot 'sandbox\TARA.Management.API\appsettings.Production.json')
  Proxy / API URLs: sandbox\TARA.Proxy.Host and sandbox\TARA.Management.API (appsettings.Production.json)

"@