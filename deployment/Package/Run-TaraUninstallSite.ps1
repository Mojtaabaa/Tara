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
    [switch] $SkipProxy,
    [switch] $SkipManagementApi,
    [string] $BackupRoot,
    [string] $IisSiteName,
    [switch] $Force,
    [switch] $Preview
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
if (-not $Preview) {
    Assert-TaraAdministrator
}

$destructive = $RemoveBinaries -or $RemoveConsole -or $RemoveSandbox
if ($destructive -and -not $Force -and -not $Preview) {
    throw '[TARA-UNINST-002] File removal requires -Force. Services-only uninstall needs no -Force.'
}

Write-Host '=== TARA uninstall ==='
Write-Host "  InstallRoot: $InstallRoot"
$removedServices = @()
if (-not $SkipManagementApi) { $removedServices += $settings.ManagementServiceName }
if (-not $SkipProxy) { $removedServices += $settings.ProxyServiceName }
Write-Host "  Services:    $(if ($removedServices.Count -gt 0) { 'remove ' + ($removedServices -join ', ') } else { 'none' })"
if ($RemoveIis) { Write-Host '  IIS:         remove console site' }
if ($RemoveBinaries) { Write-Host '  Binaries:    remove published host folders' }
if ($RemoveConsole) { Write-Host '  Console:     remove TARA.Console' }
if ($RemoveSandbox) { Write-Host '  Sandbox:     remove (backup unless -SkipSandboxBackup)' }
if ($Preview) {
    Write-Host '  Mode:        PREVIEW (no changes will be made)'
    Write-Host 'Preview complete. No changes were made.'
    return
}

Ensure-TaraInstallRootAccessible -InstallRoot $InstallRoot

if ($RemoveIis) {
    $scriptRoot = Resolve-TaraPackageScriptRoot -Root $PackageRoot
    $iisArgs = @{ PackageRoot = $scriptRoot }
    if ($IisSiteName) { $iisArgs['SiteName'] = $IisSiteName }
    & (Join-Path $scriptRoot 'Uninstall-TaraIisConsole.ps1') @iisArgs
}

if (-not $SkipManagementApi) {
    $mgmtArgs = @{ InstallRoot = $InstallRoot }
    if ($RemoveBinaries) { $mgmtArgs['RemoveBinaries'] = $true }
    & (Join-Path $installerDir 'Uninstall-TaraManagementApiService.ps1') @mgmtArgs
}
else {
    Write-Host "Skipping $($settings.ManagementServiceName) (-SkipManagementApi)."
}

if (-not $SkipProxy) {
    $proxyArgs = @{ InstallRoot = $InstallRoot }
    if ($RemoveBinaries) { $proxyArgs['RemoveBinaries'] = $true }
    if ($RemoveSandbox) {
        $proxyArgs['RemoveSandbox'] = $true
        if ($SkipSandboxBackup) { $proxyArgs['SkipSandboxBackup'] = $true }
        elseif ($BackupRoot) { $proxyArgs['BackupRoot'] = $BackupRoot }
    }
    & (Join-Path $installerDir 'Uninstall-TaraProxyService.ps1') @proxyArgs
}
else {
    Write-Host "Skipping $($settings.ProxyServiceName) (-SkipProxy)."
    if ($RemoveSandbox) {
        $sandboxRoot = Join-Path $InstallRoot $settings.SandboxFolderName
        if (-not $SkipSandboxBackup -and (Test-Path -LiteralPath $sandboxRoot)) {
            $backupParent = if ($BackupRoot) { $BackupRoot } else { Join-Path $InstallRoot 'backup' }
            $backupPath = Backup-TaraSandbox -SandboxRoot $sandboxRoot -BackupRoot $backupParent
            if ($backupPath) { Write-Host "Sandbox backed up to '$backupPath'." }
        }
        if (Test-Path -LiteralPath $sandboxRoot) {
            Remove-Item -LiteralPath $sandboxRoot -Recurse -Force
            Write-Host "Removed sandbox at '$sandboxRoot'."
        }
    }
}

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