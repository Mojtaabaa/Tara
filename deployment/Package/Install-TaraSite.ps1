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

function Test-TaraPathsEqual {
    param([string] $Left, [string] $Right)
    if ([string]::IsNullOrWhiteSpace($Left) -or [string]::IsNullOrWhiteSpace($Right)) {
        return $false
    }

    try {
        $leftPath = (Resolve-Path -LiteralPath $Left).Path.TrimEnd('\')
        $rightPath = (Resolve-Path -LiteralPath $Right).Path.TrimEnd('\')
        return [string]::Equals($leftPath, $rightPath, [StringComparison]::OrdinalIgnoreCase)
    }
    catch {
        return [string]::Equals(
            $Left.TrimEnd('\'),
            $Right.TrimEnd('\'),
            [StringComparison]::OrdinalIgnoreCase)
    }
}

function Assert-TaraSitePackagePayload {
    param(
        [string] $Root,
        [object] $Settings,
        [bool] $NeedManagementApi
    )

    $required = @(
        $Settings.ProxyFolderName
        'sandbox'
        'deployment\WindowsService'
        'tara.package.manifest.json'
    )
    if ($NeedManagementApi) {
        $required += $Settings.ManagementFolderName
    }

    $missing = @()
    foreach ($name in $required) {
        $path = Join-Path $Root $name
        if (-not (Test-Path -LiteralPath $path)) {
            $missing += $name
        }
    }

    if ((@($missing).Length) -eq 0) {
        return
    }

    throw @"
Site package under '$Root' is incomplete.
Missing: $($missing -join ', ')

Build the offline package on a dev machine (with .NET 10 SDK):
  deployment\Package\Build-TaraSiteInstallPackage.ps1 -Version 0.1.1

Copy the ZIP to the server, expand to a folder such as C:\TaraSetup\TARA-Site-Install-v...,
run Install-TaraSite.ps1 from THAT folder (not from an empty C:\inetpub\Tara).

Example:
  cd C:\TaraSetup\TARA-Site-Install-v0.1.1-*
  .\Install-TaraSite.ps1 -InstallRoot 'C:\inetpub\Tara' -IncludeManagementApi -ConfigureIis -IisHostName 'tara.viannacloud.ir'

If binaries are already under the install root, use Update-TaraProxyService.ps1 instead of re-running a full site install.
"@
}

$installInPlace = Test-TaraPathsEqual -Left $PackageRoot -Right $InstallRoot
if ($installInPlace) {
    Write-Warning @"
PackageRoot and InstallRoot are the same directory ('$InstallRoot').
Full payload copy is skipped (deleting the folder would remove the source).

Use a separate extracted package folder as PackageRoot, or run deployment\WindowsService\Update-TaraProxyService.ps1 for in-place upgrades.
"@
    Assert-TaraSitePackagePayload -Root $InstallRoot -Settings $settings -NeedManagementApi:([bool]$IncludeManagementApi)
}
else {
    Assert-TaraSitePackagePayload -Root $PackageRoot -Settings $settings -NeedManagementApi:([bool]$IncludeManagementApi)
}

Write-Host "TARA site install"
Write-Host "  Package: $($PackageRoot | Resolve-Path)"
Write-Host "  Target:  $InstallRoot"

$proxyServiceName = $settings.ProxyServiceName
$apiServiceName = $settings.ManagementServiceName
$proxyInstalled = Get-Service -Name $proxyServiceName -ErrorAction SilentlyContinue
$apiInstalled = Get-Service -Name $apiServiceName -ErrorAction SilentlyContinue

if (($proxyInstalled -or $apiInstalled) -and -not $Force) {
    $detail = @(
        if ($proxyInstalled) { "$proxyServiceName is registered." }
        if ($apiInstalled) { "$apiServiceName is registered." }
    ) -join ' '
    Write-TaraInstallGuidance -Topic PartialInstallResume -InstallRoot $InstallRoot -Detail $detail
    throw '[TARA-RESUME-001] Existing Windows service(s) detected. Re-run with -Force to repair ACLs and complete install.'
}

New-Item -ItemType Directory -Path $InstallRoot -Force | Out-Null
Ensure-TaraInstallRootAccessible -InstallRoot $InstallRoot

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
    'Run-TaraCleanInstall.ps1'
    'Run-TaraUninstallSite.ps1'
    'Uninstall-TaraIisConsole.ps1'
)

foreach ($item in $payloadItems) {
    $source = Join-Path $PackageRoot $item
    $target = Join-Path $InstallRoot $item

    if ($installInPlace) {
        if (Test-Path -LiteralPath $target) {
            Write-Host "In-place: keeping '$item'."
        }
        else {
            Write-Warning "In-place: '$item' is missing under install root."
        }

        continue
    }

    if (-not (Test-Path -LiteralPath $source)) {
        Write-Warning "Skipping '$item' — not present in package at '$source'."
        continue
    }
    if ($item -eq 'sandbox' -and (Test-Path -LiteralPath (Join-Path $target 'TARA.Proxy.Host\appsettings.json'))) {
        Write-Host "Preserving existing sandbox at '$target'."
        continue
    }

    if (Test-Path -LiteralPath $target) {
        Remove-Item -LiteralPath $target -Recurse -Force -ErrorAction SilentlyContinue
    }

    Copy-Item -Path $source -Destination $target -Recurse -Force
}

foreach ($hostItem in @(
        @{ Folder = $settings.ProxyFolderName; Name = $settings.ProxyFolderName }
        @{ Folder = $settings.ManagementFolderName; Name = $settings.ManagementFolderName }
    )) {
    $hostDir = Join-Path $InstallRoot $hostItem.Folder
    if (-not (Test-Path -LiteralPath $hostDir)) { continue }
    $missing = Get-TaraPublishedHostMissingFiles -HostDirectory $hostDir -HostBaseName $hostItem.Name
    if ((@($missing).Length) -gt 0 -and -not $installInPlace) {
        $pkgHost = Join-Path $PackageRoot $hostItem.Folder
        if (Test-Path -LiteralPath $pkgHost) {
            Write-Warning "[TARA-PUB-001] Repairing incomplete '$($hostItem.Folder)' from package (missing: $($missing -join ', '))."
            Copy-Item -Path (Join-Path $pkgHost '*') -Destination $hostDir -Recurse -Force
        }
    }
}

$installerDir = Join-Path $InstallRoot 'deployment\WindowsService'
$commonArgs = @{
    InstallRoot = $InstallRoot
    RepoRoot      = $InstallRoot
    SkipPublish   = $true
}
if ($Force) { $commonArgs['Force'] = $true }

try {
    & (Join-Path $installerDir 'Install-TaraProxyService.ps1') @commonArgs
    Ensure-TaraInstallRootAccessible -InstallRoot $InstallRoot

    if ($IncludeManagementApi) {
        & (Join-Path $installerDir 'Install-TaraManagementApiService.ps1') @commonArgs
    }
}
catch {
    $msg = $_.Exception.Message
    if ($msg -match '\[TARA-ACL-001\]') {
        Write-TaraInstallGuidance -Topic LegacyAclLockout -InstallRoot $InstallRoot -Detail $msg
    }
    elseif ($msg -notmatch '^\[TARA-') {
        Write-TaraInstallGuidance -Topic Generic -InstallRoot $InstallRoot -Detail $msg
    }
    throw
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