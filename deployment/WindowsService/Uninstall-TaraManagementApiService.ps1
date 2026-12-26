#Requires -Version 5.1
<#
.SYNOPSIS
    Stops and removes the TARA.Management.API Windows Service.
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [switch] $RemoveBinaries
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\TaraWindowsService.Common.ps1"

Assert-TaraAdministrator
$settings = Get-TaraInstallSettings
if (-not $InstallRoot) { $InstallRoot = $settings.DefaultInstallRoot }

$serviceName = $settings.ManagementServiceName
$apiDest = Join-Path $InstallRoot $settings.ManagementFolderName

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

if ($RemoveBinaries -and (Test-Path -LiteralPath $apiDest)) {
    Remove-Item -LiteralPath $apiDest -Recurse -Force
    Write-Host "Removed '$apiDest'."
}