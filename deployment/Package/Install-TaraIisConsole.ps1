#Requires -Version 5.1
<#
.SYNOPSIS
    Creates or updates an IIS site for the TARA console static files under the install root.
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [string] $SiteName,
    [int] $HttpPort,
    [string] $PackageRoot
)

$ErrorActionPreference = 'Stop'

if (-not $PackageRoot) {
    $PackageRoot = $PSScriptRoot
}

$settingsPath = Join-Path $PackageRoot 'deployment\WindowsService\tara.install.settings.psd1'
if (-not (Test-Path -LiteralPath $settingsPath)) {
    $settingsPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'WindowsService\tara.install.settings.psd1'
}
$settings = Import-PowerShellDataFile -Path $settingsPath

if (-not $InstallRoot) { $InstallRoot = $settings.DefaultInstallRoot }
if (-not $SiteName) { $SiteName = $settings.DefaultIisSiteName }
if (-not $PSBoundParameters.ContainsKey('HttpPort')) { $HttpPort = [int]$settings.DefaultIisHttpPort }

. (Join-Path (Split-Path $settingsPath -Parent) 'TaraWindowsService.Common.ps1')
Assert-TaraAdministrator

Import-Module WebAdministration -ErrorAction Stop

$consolePath = Join-Path $InstallRoot 'TARA.Console'
if (-not (Test-Path -LiteralPath $consolePath)) {
    throw "Console files not found at '$consolePath'. Run Install-TaraSite.ps1 first."
}

$poolName = "$SiteName-AppPool"
if (-not (Test-Path -LiteralPath "IIS:\AppPools\$poolName")) {
    New-WebAppPool -Name $poolName | Out-Null
    Set-ItemProperty -LiteralPath "IIS:\AppPools\$poolName" -Name managedRuntimeVersion -Value ''
}

if (Get-Website -Name $SiteName -ErrorAction SilentlyContinue) {
    Set-ItemProperty -LiteralPath "IIS:\Sites\$SiteName" -Name physicalPath -Value $consolePath
    Set-ItemProperty -LiteralPath "IIS:\Sites\$SiteName" -Name applicationPool -Value $poolName
}
else {
    New-Website -Name $SiteName `
        -Port $HttpPort `
        -PhysicalPath $consolePath `
        -ApplicationPool $poolName | Out-Null
}

Write-Host "[OK] IIS site '$SiteName' -> $consolePath (http://*:$HttpPort/)"