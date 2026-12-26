#Requires -Version 5.1
<#
.SYNOPSIS
    Builds an offline site UPDATE package (binaries + console + scripts; no sandbox overwrite).
#>
[CmdletBinding()]
param(
    [string] $Version = '0.1.1',
    [string] $OutputDirectory,
    [switch] $SkipConsoleBuild,
    [switch] $NoZip
)

$ErrorActionPreference = 'Stop'
$RepoRoot = (Get-Item -LiteralPath (Join-Path $PSScriptRoot '..\..')).FullName
$artifactsRoot = Join-Path $RepoRoot 'artifacts'
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$packageName = "TARA-Site-Update-v$Version-$stamp"
if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $artifactsRoot $packageName
}

$settingsPath = Join-Path $RepoRoot 'deployment\WindowsService\tara.install.settings.psd1'
$settings = Import-PowerShellDataFile -Path $settingsPath

$proxyProject = Join-Path $RepoRoot "src\DataPlane\$($settings.ProxyFolderName)\$($settings.ProxyFolderName).csproj"
$apiProject = Join-Path $RepoRoot "src\ControlPlane\$($settings.ManagementFolderName)\$($settings.ManagementFolderName).csproj"
$consoleDir = Join-Path $RepoRoot 'src\TARA.Console'

function Get-GitCommit {
    try {
        return (git -C $RepoRoot rev-parse --short HEAD 2>$null).Trim()
    }
    catch {
        return 'unknown'
    }
}

Write-Host "Building Release (tests)..."
dotnet build (Join-Path $RepoRoot 'TARA.slnx') -c Release | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'Solution build failed.' }

Write-Host "Publishing $($settings.ProxyFolderName)..."
$proxyOut = Join-Path $env:TEMP "tara-update-proxy-$stamp"
dotnet publish $proxyProject -c Release -o $proxyOut --no-self-contained
if ($LASTEXITCODE -ne 0) { throw 'Proxy publish failed.' }

Write-Host "Publishing $($settings.ManagementFolderName)..."
$apiOut = Join-Path $env:TEMP "tara-update-api-$stamp"
dotnet publish $apiProject -c Release -o $apiOut --no-self-contained
if ($LASTEXITCODE -ne 0) { throw 'Management API publish failed.' }

if (-not $SkipConsoleBuild) {
    Write-Host 'Building TARA.Console...'
    Push-Location $consoleDir
    npm ci --silent
    if ($LASTEXITCODE -ne 0) { throw 'npm ci failed.' }
    npm run build
    if ($LASTEXITCODE -ne 0) { throw 'npm run build failed.' }
    Pop-Location
}

if (Test-Path -LiteralPath $OutputDirectory) {
    Remove-Item -LiteralPath $OutputDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

Write-Host "Staging to $OutputDirectory ..."
Copy-Item -Path $proxyOut -Destination (Join-Path $OutputDirectory $settings.ProxyFolderName) -Recurse
Copy-Item -Path $apiOut -Destination (Join-Path $OutputDirectory $settings.ManagementFolderName) -Recurse
Copy-Item -Path (Join-Path $RepoRoot 'deployment\WindowsService') -Destination (Join-Path $OutputDirectory 'deployment\WindowsService') -Recurse
Copy-Item -Path (Join-Path $PSScriptRoot 'Update-TaraSite.ps1') -Destination (Join-Path $OutputDirectory 'Update-TaraSite.ps1')
Copy-Item -Path (Join-Path $PSScriptRoot 'README-UPDATE.md') -Destination (Join-Path $OutputDirectory 'README-UPDATE.md')
Copy-Item -Path (Join-Path $PSScriptRoot 'Apply-OrderedUpdate.ps1') -Destination (Join-Path $OutputDirectory 'Apply-OrderedUpdate.ps1')
Copy-Item -Path (Join-Path $PSScriptRoot 'START-HERE-FA.txt') -Destination (Join-Path $OutputDirectory 'START-HERE-FA.txt')

$docsDest = Join-Path $OutputDirectory 'docs'
New-Item -ItemType Directory -Path $docsDest -Force | Out-Null
Copy-Item -Path (Join-Path $RepoRoot 'src\TARA.Console\public\guide\tara-technical-guide.html') -Destination $docsDest
Copy-Item -Path (Join-Path $RepoRoot 'src\TARA.Console\public\guide\tara-architecture.html') -Destination $docsDest
Copy-Item -Path (Join-Path $RepoRoot 'src\TARA.Console\public\guide\tara-user-guide.html') -Destination $docsDest
Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\sandbox-configuration.md') -Destination $docsDest
foreach ($noteName in @('Site-Update-v0.3.4.md', 'Site-Update-v0.3.6.md', 'Site-Update-v0.3.7.md', 'Site-Update-v0.3.8.md', 'Site-Update-v0.3.9.md', 'Site-Update-v0.3.9.1.md')) {
    $releaseNotes = Join-Path $RepoRoot "docs\Development\$noteName"
    if (Test-Path -LiteralPath $releaseNotes) {
        Copy-Item -Path $releaseNotes -Destination (Join-Path $docsDest $noteName)
    }
}
Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-node-mtls.md') -Destination $docsDest
Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-04-rolling-upgrade.md') -Destination $docsDest
Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-07-balancing.md') -Destination $docsDest
Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-01-vip-production-runbook.md') -Destination $docsDest
Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-03-active-passive.md') -Destination $docsDest
Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-08-backup-chaos.md') -Destination $docsDest
Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-phase-complete.md') -Destination $docsDest
Copy-Item -Path (Join-Path $RepoRoot 'docs\Contracts\openapi.yaml') -Destination $docsDest
$openApiJson = Join-Path $RepoRoot 'docs\API\management-openapi.v1.json'
if (Test-Path -LiteralPath $openApiJson) {
    Copy-Item -Path $openApiJson -Destination $docsDest
}
Copy-Item -Path (Join-Path $RepoRoot 'docs\API\README.md') -Destination $docsDest
$smokeDoc = Join-Path $RepoRoot 'docs\Development\smoke-scripts.md'
if (Test-Path -LiteralPath $smokeDoc) {
    Copy-Item -Path $smokeDoc -Destination $docsDest
}

$consoleDest = Join-Path $OutputDirectory 'TARA.Console'
New-Item -ItemType Directory -Path $consoleDest -Force | Out-Null
Get-ChildItem -LiteralPath (Join-Path $consoleDir 'dist') | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination $consoleDest -Recurse -Force
}

$manifest = [ordered]@{
    product            = 'TARA'
    packageKind        = 'site-update'
    version            = $Version
    builtUtc           = (Get-Date).ToUniversalTime().ToString('o')
    gitCommit          = Get-GitCommit
    targetFramework    = 'net10.0'
    defaultInstallRoot = $settings.DefaultInstallRoot
    notes              = @(
        'Does not replace sandbox/ — preserve appsettings and LKG on the server.'
        'v0.3.4+: apply EF migrations P8_RouteMatchFields and P9_AnalyticsRollups — see docs/Site-Update-v0.3.4.md.'
    )
    layout             = [ordered]@{
        proxy         = $settings.ProxyFolderName
        managementApi = $settings.ManagementFolderName
        console       = 'TARA.Console'
        updateScript  = 'Update-TaraSite.ps1'
    }
}
. (Join-Path $RepoRoot 'deployment\WindowsService\TaraWindowsService.Common.ps1')
foreach ($hostName in @($settings.ProxyFolderName, $settings.ManagementFolderName)) {
    $hostDir = Join-Path $OutputDirectory $hostName
    $missing = Get-TaraPublishedHostMissingFiles -HostDirectory $hostDir -HostBaseName $hostName
    if ((@($missing).Length) -gt 0) {
        throw "Update package publish incomplete for '$hostName': missing $($missing -join ', ')"
    }
}

$manifestPath = Join-Path $OutputDirectory 'tara.package.manifest.json'
$manifest | ConvertTo-Json -Depth 5 | Set-Content -Path $manifestPath -Encoding UTF8

$checksums = @{}
Get-ChildItem -LiteralPath $OutputDirectory -Recurse -File | ForEach-Object {
    $rel = $_.FullName.Substring($OutputDirectory.Length).TrimStart('\')
    $hash = Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256
    $checksums[$rel] = $hash.Hash.ToLowerInvariant()
}
$checksums | ConvertTo-Json -Depth 3 | Set-Content -Path (Join-Path $OutputDirectory 'SHA256SUMS.json') -Encoding UTF8

Remove-Item -LiteralPath $proxyOut, $apiOut -Recurse -Force -ErrorAction SilentlyContinue

$zipPath = Join-Path $artifactsRoot "$packageName.zip"
if (-not $NoZip) {
    Write-Host "Creating archive $zipPath ..."
    . (Join-Path $PSScriptRoot 'TaraPackageArchive.ps1')
    New-TaraVersionedPackageZip -SourceDirectory $OutputDirectory -ZipFilePath $zipPath
}

Write-Host @"

Update package ready:
  Folder: $($OutputDirectory)
  Zip:    $(if ($NoZip) { '(skipped)' } else { $zipPath })
  On server (elevated):
    Expand-Archive -Path $($zipPath) -DestinationPath C:\TaraSetup
    cd (Join-Path C:\TaraSetup $packageName)
    .\START-HERE-FA.txt   # layout notes
    .\Apply-OrderedUpdate.ps1 -InstallRoot C:\inetpub\Tara

  Note: ZIP contains one folder '$packageName' — not the repo 'artifacts' path.

"@