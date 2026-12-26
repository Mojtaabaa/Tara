#Requires -Version 5.1
<#
.SYNOPSIS
    Stops and removes the TARA.Proxy Windows Service. Optionally backs up sandbox and deletes install files.
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [switch] $RemoveBinaries,
    [switch] $RemoveSandbox,
    [switch] $SkipSandboxBackup,
    [string] $BackupRoot
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\TaraWindowsService.Common.ps1"

Assert-TaraAdministrator
$settings = Get-TaraInstallSettings
if (-not $InstallRoot) { $InstallRoot = $settings.DefaultInstallRoot }

$serviceName = $settings.ProxyServiceName
$sandboxRoot = Join-Path $InstallRoot $settings.SandboxFolderName
$proxyDest = Join-Path $InstallRoot $settings.ProxyFolderName

if (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) {
    Write-Host "Stopping and deleting service '$serviceName'..."
    Stop-Service -Name $serviceName -Force -ErrorAction SilentlyContinue
    sc.exe delete $serviceName | Out-Null
    if ($LASTEXITCODE -ne 0) {
        throw "sc.exe delete failed with exit code $LASTEXITCODE."
    }
}
else {
    Write-Host "Service '$serviceName' is not registered."
}

if (-not $SkipSandboxBackup -and ($BackupRoot -or $RemoveSandbox)) {
    $backupParent = $BackupRoot
    if (-not $backupParent) { $backupParent = Join-Path $InstallRoot 'backup' }
    $backupPath = Backup-TaraSandbox -SandboxRoot $sandboxRoot -BackupRoot $backupParent
    if ($backupPath) {
        Write-Host "Sandbox backed up to '$backupPath'."
    }
}

if ($RemoveSandbox -and (Test-Path -LiteralPath $sandboxRoot)) {
    Remove-Item -LiteralPath $sandboxRoot -Recurse -Force
    Write-Host "Removed sandbox at '$sandboxRoot'."
}
elseif (-not $RemoveSandbox) {
    Write-Host "Sandbox left in place at '$sandboxRoot'."
}

if ($RemoveBinaries -and (Test-Path -LiteralPath $proxyDest)) {
    Remove-Item -LiteralPath $proxyDest -Recurse -Force
    Write-Host "Removed binaries at '$proxyDest'."
}

Write-Host '[OK] Uninstall finished.'