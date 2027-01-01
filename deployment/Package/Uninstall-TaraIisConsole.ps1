#Requires -Version 5.1
<#
.SYNOPSIS
    Stops and removes the TARA.Console IIS site and its application pool.
#>
[CmdletBinding()]
param(
    [string] $PackageRoot,
    [string] $SiteName
)

$ErrorActionPreference = 'Stop'
if (-not $PackageRoot) { $PackageRoot = $PSScriptRoot }

$settingsPath = Join-Path $PackageRoot 'deployment\WindowsService\tara.install.settings.psd1'
if (-not (Test-Path -LiteralPath $settingsPath)) {
    $settingsPath = Join-Path $PSScriptRoot 'deployment\WindowsService\tara.install.settings.psd1'
}
if (-not (Test-Path -LiteralPath $settingsPath)) {
    $settingsPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'WindowsService\tara.install.settings.psd1'
}
if (-not (Test-Path -LiteralPath $settingsPath)) {
    throw "tara.install.settings.psd1 not found under '$PackageRoot' or '$PSScriptRoot'."
}
$settings = Import-PowerShellDataFile -Path $settingsPath
if (-not $SiteName) { $SiteName = $settings.DefaultIisSiteName }

. (Join-Path (Split-Path $settingsPath -Parent) 'TaraWindowsService.Common.ps1')
Assert-TaraAdministrator

Import-Module WebAdministration -ErrorAction Stop

$poolName = "$SiteName-AppPool"
$site = Get-Website -Name $SiteName -ErrorAction SilentlyContinue
if ($site) {
    Write-Host "Removing IIS site '$SiteName'..."
    Remove-Website -Name $SiteName
}
else {
    Write-Host "IIS site '$SiteName' is not registered."
}

if (Test-Path -LiteralPath "IIS:\AppPools\$poolName") {
    Write-Host "Removing application pool '$poolName'..."
    Remove-WebAppPool -Name $poolName
}
else {
    Write-Host "Application pool '$poolName' is not registered."
}

Write-Host "[OK] IIS console uninstall finished."