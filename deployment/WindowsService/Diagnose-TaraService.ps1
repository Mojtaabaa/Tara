#Requires -Version 5.1
<#
.SYNOPSIS
    Prints English diagnostics when a TARA Windows Service fails to start.
.EXAMPLE
    .\Diagnose-TaraService.ps1 -ServiceName TARA.Proxy -InstallRoot C:\inetpub\Tara
#>
[CmdletBinding()]
param(
    [string] $ServiceName = 'TARA.Proxy',
    [string] $InstallRoot = 'C:\inetpub\Tara'
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\TaraWindowsService.Common.ps1"

$settings = Get-TaraInstallSettings
$binaryFolder = if ($ServiceName -eq $settings.ProxyServiceName) {
    Join-Path $InstallRoot $settings.ProxyFolderName
}
else {
    Join-Path $InstallRoot $settings.ManagementFolderName
}

$exeName = if ($ServiceName -eq $settings.ProxyServiceName) {
    "$($settings.ProxyFolderName).exe"
}
else {
    "$($settings.ManagementFolderName).exe"
}

$exePath = Join-Path $binaryFolder $exeName
$sandboxRoot = Join-Path $InstallRoot 'sandbox'

$report = Get-TaraServiceStartDiagnostics -ServiceName $ServiceName -InstallRoot $InstallRoot `
    -ExePath $exePath -SandboxRoot $sandboxRoot

Write-Host $report
Write-TaraInstallGuidance -Topic ServiceStartFailed -InstallRoot $InstallRoot -ServiceName $ServiceName -Detail $report