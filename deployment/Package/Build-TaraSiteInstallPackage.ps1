#Requires -Version 5.1
<#
.SYNOPSIS
    Builds the TARA initial site install package (published hosts, console, sanitized sandbox seed, installers).
#>
[CmdletBinding()]
param(
    [string] $Version = '',
    [string] $OutputDirectory,
    [switch] $SkipConsoleBuild,
    [switch] $NoZip
)

$ErrorActionPreference = 'Stop'
$RepoRoot = (Get-Item -LiteralPath (Join-Path $PSScriptRoot '..\..')).FullName

function Get-GitCommit {
    try {
        return (git -C $RepoRoot rev-parse --short HEAD 2>$null).Trim()
    }
    catch {
        return 'unknown'
    }
}

function Get-TaraMetadataVersion {
    $metadataPath = Join-Path $RepoRoot 'src\Shared\TARA.Common\TaraMetadata.cs'
    if (-not (Test-Path -LiteralPath $metadataPath)) {
        throw "Version metadata not found at '$metadataPath'. Pass -Version explicitly."
    }
    $match = [regex]::Match(
        (Get-Content -LiteralPath $metadataPath -Raw -Encoding UTF8),
        'ApiContractVersion\s*=\s*"(?<version>[^"]+)"')
    if (-not $match.Success) {
        throw "ApiContractVersion was not found in '$metadataPath'. Pass -Version explicitly."
    }
    return $match.Groups['version'].Value
}

function Invoke-TaraNpm {
    param([Parameter(Mandatory)][string[]] $Arguments)
    $npmCommand = if ($env:OS -eq 'Windows_NT') {
        Get-Command 'npm.cmd' -ErrorAction SilentlyContinue
    }
    else {
        Get-Command 'npm' -ErrorAction SilentlyContinue
    }
    if (-not $npmCommand) {
        throw "npm was not found on PATH. Install Node.js or pass -SkipConsoleBuild with an existing dist."
    }
    & $npmCommand.Source @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "npm $($Arguments -join ' ') failed with exit code $LASTEXITCODE."
    }
}

function Copy-TaraSanitizedSandboxSeed {
    param(
        [Parameter(Mandatory)][string] $RepoRoot,
        [Parameter(Mandatory)][string] $Destination
    )
    $source = Join-Path $RepoRoot 'sandbox'
    $items = @(
        @{ Rel = 'TARA.Proxy.Host\appsettings.json'; Required = $true }
        @{ Rel = 'TARA.Proxy.Host\appsettings.Production.json'; Required = $true }
        @{ Rel = 'TARA.Management.API\appsettings.json'; Required = $true }
        @{ Rel = 'TARA.Management.API\appsettings.Production.json'; Required = $true }
        @{ Rel = 'README.md'; Required = $false }
        @{ Rel = 'files\console-settings.json'; Required = $false }
        @{ Rel = 'files\.gitkeep'; Required = $false }
    )
    foreach ($item in $items) {
        $src = Join-Path $source $item.Rel
        if (-not (Test-Path -LiteralPath $src -PathType Leaf)) {
            if ($item.Required) {
                throw "Sandbox seed is missing required file '$($item.Rel)' under '$source'."
            }
            continue
        }
        $dst = Join-Path $Destination $item.Rel
        $parent = Split-Path -Path $dst -Parent
        if (-not (Test-Path -LiteralPath $parent)) {
            New-Item -ItemType Directory -Path $parent -Force | Out-Null
        }
        Copy-Item -LiteralPath $src -Destination $dst -Force
    }
    # Runtime directories may be empty in the repo/package ZIP; Install-TaraSite recreates them too.
    New-Item -ItemType Directory -Path (Join-Path $Destination 'files') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $Destination 'TARA.Proxy.Host\lkg') -Force | Out-Null
}

if (-not $Version) {
    $Version = Get-TaraMetadataVersion
}

$artifactsRoot = Join-Path $RepoRoot 'artifacts'
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$packageName = "TARA-Site-Install-v$Version-$stamp"
if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $artifactsRoot $packageName
}

$settingsPath = Join-Path $RepoRoot 'deployment\WindowsService\tara.install.settings.psd1'
$settings = Import-PowerShellDataFile -Path $settingsPath

$proxyProject = Join-Path $RepoRoot "src\DataPlane\$($settings.ProxyFolderName)\$($settings.ProxyFolderName).csproj"
$apiProject = Join-Path $RepoRoot "src\ControlPlane\$($settings.ManagementFolderName)\$($settings.ManagementFolderName).csproj"
$consoleDir = Join-Path $RepoRoot 'src\TARA.Console'

Write-Host "Building TARA site install package v$Version ..."
Write-Host "Publishing $($settings.ProxyFolderName)..."
$proxyOut = Join-Path $env:TEMP "tara-pkg-proxy-$stamp"
dotnet publish $proxyProject -c Release -o $proxyOut --no-self-contained
if ($LASTEXITCODE -ne 0) { throw 'Proxy publish failed.' }

Write-Host "Publishing $($settings.ManagementFolderName)..."
$apiOut = Join-Path $env:TEMP "tara-pkg-api-$stamp"
dotnet publish $apiProject -c Release -o $apiOut --no-self-contained
if ($LASTEXITCODE -ne 0) { throw 'Management API publish failed.' }

if ($SkipConsoleBuild) {
    if (-not (Test-Path -LiteralPath (Join-Path $consoleDir 'dist\index.html'))) {
        throw 'SkipConsoleBuild was set but src\TARA.Console\dist\index.html does not exist. Build the console first or omit -SkipConsoleBuild.'
    }
    Write-Host 'Reusing existing TARA.Console dist (-SkipConsoleBuild).'
}
else {
    Write-Host 'Building TARA.Console...'
    Push-Location $consoleDir
    try {
        Invoke-TaraNpm -Arguments @('ci', '--silent')
        Invoke-TaraNpm -Arguments @('run', 'build')
    }
    finally {
        Pop-Location
    }
}

if (Test-Path -LiteralPath $OutputDirectory) {
    Remove-Item -LiteralPath $OutputDirectory -Recurse -Force
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

try {
    Write-Host "Staging to $OutputDirectory ..."
    Copy-Item -Path $proxyOut -Destination (Join-Path $OutputDirectory $settings.ProxyFolderName) -Recurse
    Copy-Item -Path $apiOut -Destination (Join-Path $OutputDirectory $settings.ManagementFolderName) -Recurse
    Copy-TaraSanitizedSandboxSeed -RepoRoot $RepoRoot -Destination (Join-Path $OutputDirectory 'sandbox')
    Copy-Item -Path (Join-Path $RepoRoot 'deployment\WindowsService') -Destination (Join-Path $OutputDirectory 'deployment\WindowsService') -Recurse
    Copy-Item -Path (Join-Path $RepoRoot 'deployment\Package\Install-TaraSite.ps1') -Destination (Join-Path $OutputDirectory 'Install-TaraSite.ps1')
    Copy-Item -Path (Join-Path $RepoRoot 'deployment\Package\Install-TaraIisConsole.ps1') -Destination (Join-Path $OutputDirectory 'Install-TaraIisConsole.ps1')

    # Hosts read authoritative config from sandbox\; do not ship duplicate appsettings in bin folders.
    foreach ($hostName in @($settings.ProxyFolderName, $settings.ManagementFolderName)) {
        Get-ChildItem -LiteralPath (Join-Path $OutputDirectory $hostName) -Filter 'appsettings*.json' -File -ErrorAction SilentlyContinue |
            Remove-Item -Force
    }

    $docsDest = Join-Path $OutputDirectory 'docs'
    New-Item -ItemType Directory -Path $docsDest -Force | Out-Null
    Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P1-18-installer.md') -Destination $docsDest
    Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\sandbox-configuration.md') -Destination $docsDest
    foreach ($noteName in @('Site-Update-v0.3.4.md', 'Site-Update-v0.3.6.md', 'Site-Update-v0.3.7.md', 'Site-Update-v0.3.8.md', 'Site-Update-v0.3.9.md', 'Site-Update-v0.3.9.1.md')) {
        $releaseNotes = Join-Path $RepoRoot "docs\Development\$noteName"
        if (Test-Path -LiteralPath $releaseNotes) {
            Copy-Item -Path $releaseNotes -Destination $docsDest
        }
    }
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
    Copy-Item -Path (Join-Path $RepoRoot 'src\TARA.Console\public\guide\tara-technical-guide.html') -Destination $docsDest
    Copy-Item -Path (Join-Path $RepoRoot 'src\TARA.Console\public\guide\tara-architecture.html') -Destination $docsDest
    Copy-Item -Path (Join-Path $RepoRoot 'src\TARA.Console\public\guide\tara-user-guide.html') -Destination $docsDest
    Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-node-mtls.md') -Destination $docsDest
    Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-04-rolling-upgrade.md') -Destination $docsDest
    Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-phase-complete.md') -Destination $docsDest
    Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-01-vip-production-runbook.md') -Destination $docsDest
    Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-03-active-passive.md') -Destination $docsDest
    Copy-Item -Path (Join-Path $RepoRoot 'docs\Development\P2-08-backup-chaos.md') -Destination $docsDest

    $consoleDest = Join-Path $OutputDirectory 'TARA.Console'
    New-Item -ItemType Directory -Path $consoleDest -Force | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $consoleDir 'dist') | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination $consoleDest -Recurse -Force
    }

    Copy-Item -Path (Join-Path $PSScriptRoot 'README-INSTALL.md') -Destination (Join-Path $OutputDirectory 'README-INSTALL.md')
    Copy-Item -Path (Join-Path $PSScriptRoot 'START-HERE-FA.txt') -Destination (Join-Path $OutputDirectory 'START-HERE-FA.txt')
    Copy-Item -Path (Join-Path $PSScriptRoot 'Run-TaraCleanInstall.ps1') -Destination (Join-Path $OutputDirectory 'Run-TaraCleanInstall.ps1')
    Copy-Item -Path (Join-Path $PSScriptRoot 'Run-TaraUninstallSite.ps1') -Destination (Join-Path $OutputDirectory 'Run-TaraUninstallSite.ps1')
    Copy-Item -Path (Join-Path $PSScriptRoot 'Uninstall-TaraIisConsole.ps1') -Destination (Join-Path $OutputDirectory 'Uninstall-TaraIisConsole.ps1')

    . (Join-Path $RepoRoot 'deployment\WindowsService\TaraWindowsService.Common.ps1')
    foreach ($hostName in @($settings.ProxyFolderName, $settings.ManagementFolderName)) {
        $hostDir = Join-Path $OutputDirectory $hostName
        $missing = Get-TaraPublishedHostMissingFiles -HostDirectory $hostDir -HostBaseName $hostName
        if ((@($missing).Length) -gt 0) {
            throw "Package publish incomplete for '$hostName': missing $($missing -join ', ')"
        }
    }

    # Guard against accidentally shipping development sandbox artifacts.
    $leakedSandboxFiles = Get-ChildItem -LiteralPath (Join-Path $OutputDirectory 'sandbox') -Recurse -File -Force |
        Where-Object { $_.Name -eq 'appsettings.Development.json' -or $_.FullName -match '\\lkg\\' }
    if ($leakedSandboxFiles) {
        throw "Sanitized sandbox seed unexpectedly contains development/LKG files: $(($leakedSandboxFiles | ForEach-Object { $_.FullName }) -join ', ')"
    }

    $manifest = [ordered]@{
        product         = 'TARA'
        packageKind     = 'site-install'
        version         = $Version
        builtUtc        = (Get-Date).ToUniversalTime().ToString('o')
        gitCommit       = Get-GitCommit
        targetFramework = 'net10.0'
        prerequisites   = @(
            'Windows Server 2022 or Windows 10/11 (x64)'
            'ASP.NET Core Runtime 10.0 (Hosting Bundle) on the server'
            'SQL Server 2022 or LocalDB for Management API'
            'PowerShell 5.1+ (Administrator for service install)'
            'IIS 10 + URL Rewrite 2.x + ARR only when using -ConfigureIis'
        )
        defaultInstallRoot = $settings.DefaultInstallRoot
        sandboxSeed     = 'sanitized Production config seed (no Development config or LKG runtime files)'
        layout          = [ordered]@{
            proxy             = $settings.ProxyFolderName
            managementApi     = $settings.ManagementFolderName
            console           = 'TARA.Console'
            sandbox           = 'sandbox'
            installScript     = 'Install-TaraSite.ps1'
            iisScript         = 'Install-TaraIisConsole.ps1'
            cleanInstallScript = 'Run-TaraCleanInstall.ps1'
            uninstallScript   = 'Run-TaraUninstallSite.ps1'
            startHere         = 'START-HERE-FA.txt'
            readme            = 'README-INSTALL.md'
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
}
finally {
    Remove-Item -LiteralPath $proxyOut, $apiOut -Recurse -Force -ErrorAction SilentlyContinue
}

$zipPath = Join-Path $artifactsRoot "$packageName.zip"
if (-not $NoZip) {
    Write-Host "Creating archive $zipPath ..."
    . (Join-Path $PSScriptRoot 'TaraPackageArchive.ps1')
    New-TaraVersionedPackageZip -SourceDirectory $OutputDirectory -ZipFilePath $zipPath
}

Write-Host @"

Package ready:
  Version: $Version
  Folder:  $($OutputDirectory)
  Zip:     $(if ($NoZip) { '(skipped)' } else { $zipPath })
  Install (on target server, elevated):
    Expand-Archive ... ; cd ... ; .\Install-TaraSite.ps1 -Preview
    .\Install-TaraSite.ps1 -IncludeManagementApi -ConfigureIis

"@
