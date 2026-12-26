#Requires -RunAsAdministrator
<#
.SYNOPSIS
    Applies a site-update package in order: (1) Management API + docs, (2) console + IIS recycle.
.DESCRIPTION
    Run from the folder that contains Update-TaraSite.ps1 and tara.package.manifest.json
    (after expanding TARA-Site-Update-v*.zip). Does not modify sandbox\.
.EXAMPLE
    Expand-Archive .\TARA-Site-Update-v0.3.2-*.zip -DestinationPath C:\TaraSetup
    cd C:\TaraSetup\TARA-Site-Update-v0.3.2-*
    .\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara
#>
[CmdletBinding()]
param(
    [string] $InstallRoot = 'C:\inetpub\Tara'
)

$PackageRoot = $PSScriptRoot
$update = Join-Path $PackageRoot 'Update-TaraSite.ps1'
if (-not (Test-Path -LiteralPath $update)) {
    throw "Run this script from the extracted update package (missing Update-TaraSite.ps1). See README-UPDATE.md."
}

Write-Host '=== Step 1/2: Management API (+ docs); console unchanged ===' -ForegroundColor Cyan
& $update -PackageRoot $PackageRoot -InstallRoot $InstallRoot `
    -IncludeManagementApi -UpdateConsole:$false -UpdateDocs

Write-Host '=== Step 2/2: Console static files + IIS app pool recycle ===' -ForegroundColor Cyan
& $update -PackageRoot $PackageRoot -InstallRoot $InstallRoot `
    -ConsoleOnly -RecycleIisAppPool

$filesDir = Join-Path $InstallRoot 'sandbox\files'
if (-not (Test-Path -LiteralPath $filesDir)) {
    New-Item -ItemType Directory -Path $filesDir -Force | Out-Null
    Write-Host "Created $filesDir (profile uploads persist across updates)."
}

Write-Host 'Done. Hard-refresh the browser (Ctrl+F5).' -ForegroundColor Green