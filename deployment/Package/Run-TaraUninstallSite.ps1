#Requires -Version 5.1
<#
.SYNOPSIS
    Removes TARA Windows services (and optionally IIS, binaries, sandbox).
.DESCRIPTION
    Default: stops and deletes TARA.Management.API and TARA.Proxy only; sandbox and files remain.
    Use -Force with -RemoveBinaries, -RemoveConsole, or -RemoveSandbox for destructive steps.
.PARAMETER PackageRoot
    Folder containing deployment\WindowsService (extracted install package or C:\inetpub\Tara after install).
.EXAMPLE
    .\Run-TaraUninstallSite.ps1 -InstallRoot C:\inetpub\Tara
.EXAMPLE
    .\Run-TaraUninstallSite.ps1 -InstallRoot C:\inetpub\Tara -RemoveIis -Force -RemoveBinaries -RemoveConsole
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [string] $PackageRoot,
    [switch] $RemoveIis,
    [switch] $RemoveBinaries,
    [switch] $RemoveConsole,
    [switch] $RemoveSandbox,
    [switch] $SkipSandboxBackup,
    [string] $BackupRoot,
    [string] $IisSiteName,
    [switch] $Force
)

$ErrorActionPreference = 'Stop'
if (-not $PackageRoot) { $PackageRoot = $PSScriptRoot }

function Resolve-TaraInstallerDirectory {
    param([string] $Root)
    $candidates = @(
        (Join-Path $Root 'deployment\WindowsService')
        (Join-Path $PSScriptRoot 'deployment\WindowsService')
        (Join-Path $PSScriptRoot '..\WindowsService')
    )
    foreach ($dir in $candidates) {
        $common = Join-Path $dir 'TaraWindowsService.Common.ps1'
        if (Test-Path -LiteralPath $common) {
            return (Get-Item -LiteralPath $dir).FullName
        }
    }
    throw '[TARA-UNINST-001] Installer scripts not found. Run from extracted package or install root (deployment\WindowsService).'
}

function Resolve-TaraPackageScriptRoot {
    param([string] $Root)
    $candidates = @(
        $Root
        $PSScriptRoot
        (Join-Path $PSScriptRoot '..')
    )
    foreach ($dir in $candidates) {
        $iis = Join-Path $dir 'Uninstall-TaraIisConsole.ps1'
        if (Test-Path -LiteralPath $iis) {
            return (Get-Item -LiteralPath $dir).FullName
        }
    }
    return $PSScriptRoot
}

$installerDir = Resolve-TaraInstallerDirectory -Root $PackageRoot
$settingsPath = Join-Path $installerDir 'tara.install.settings.psd1'
$settings = Import-PowerShellDataFile -Path $settingsPath
if (-not $InstallRoot) { $InstallRoot = $settings.DefaultInstallRoot }

. (Join-Path $installerDir 'TaraWindowsService.Common.ps1')
Assert-TaraAdministrator

$destructive = $RemoveBinaries -or $RemoveConsole -or $RemoveSandbox
if ($destructive -and -not $Force) {
    throw '[TARA-UNINST-002] File removal requires -Force. Services-only uninstall needs no -Force.'
}

Write-Host '=== TARA uninstall ==='
Write-Host "  InstallRoot: $InstallRoot"
Write-Host "  Services:    remove TARA.Management.API, TARA.Proxy"
if ($RemoveIis) { Write-Host '  IIS:         remove console site' }
if ($RemoveBinaries) { Write-Host '  Binaries:    remove published host folders' }
if ($RemoveConsole) { Write-Host '  Console:     remove TARA.Console' }
if ($RemoveSandbox) { Write-Host '  Sandbox:     remove (backup unless -SkipSandboxBackup)' }

Ensure-TaraInstallRootAccessible -InstallRoot $InstallRoot

if ($RemoveIis) {
    $scriptRoot = Resolve-TaraPackageScriptRoot -Root $PackageRoot
    $iisArgs = @{ PackageRoot = $scriptRoot }
    if ($IisSiteName) { $iisArgs['SiteName'] = $IisSiteName }
    & (Join-Path $scriptRoot 'Uninstall-TaraIisConsole.ps1') @iisArgs
}

$mgmtArgs = @{ InstallRoot = $InstallRoot }
if ($RemoveBinaries) { $mgmtArgs['RemoveBinaries'] = $true }
& (Join-Path $installerDir 'Uninstall-TaraManagementApiService.ps1') @mgmtArgs

$proxyArgs = @{ InstallRoot = $InstallRoot }
if ($RemoveBinaries) { $proxyArgs['RemoveBinaries'] = $true }
if ($RemoveSandbox) {
    $proxyArgs['RemoveSandbox'] = $true
    if ($SkipSandboxBackup) { $proxyArgs['SkipSandboxBackup'] = $true }
    elseif ($BackupRoot) { $proxyArgs['BackupRoot'] = $BackupRoot }
}
& (Join-Path $installerDir 'Uninstall-TaraProxyService.ps1') @proxyArgs

if ($RemoveConsole -and $Force) {
    $consolePath = Join-Path $InstallRoot 'TARA.Console'
    if (Test-Path -LiteralPath $consolePath) {
        Remove-Item -LiteralPath $consolePath -Recurse -Force
        Write-Host "Removed console at '$consolePath'."
    }
}

Write-Host @'

=== Uninstall finished ===
Services should be gone: Get-Service TARA.Proxy, TARA.Management.API (error expected)
Reinstall: extract site-install package and run Run-TaraCleanInstall.ps1 or Install-TaraSite.ps1 -Force

'@