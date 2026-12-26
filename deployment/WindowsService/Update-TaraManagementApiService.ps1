#Requires -Version 5.1
<#
.SYNOPSIS
    Upgrades TARA.Management.API binaries without touching sandbox configuration.
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [string] $RepoRoot,
    [switch] $SkipPublish
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\TaraWindowsService.Common.ps1"

Assert-TaraAdministrator
$settings = Get-TaraInstallSettings
if (-not $InstallRoot) { $InstallRoot = $settings.DefaultInstallRoot }
if (-not $RepoRoot) { $RepoRoot = Get-TaraInstallSourceRoot -StartPath $PSScriptRoot }

$serviceName = $settings.ManagementServiceName
$apiDest = Join-Path $InstallRoot $settings.ManagementFolderName
$projectPath = Join-Path $RepoRoot "src\ControlPlane\$($settings.ManagementFolderName)\$($settings.ManagementFolderName).csproj"
$staging = Join-Path $env:TEMP "tara-api-publish-$(Get-Date -Format 'yyyyMMddHHmmss')"

if (-not (Get-Service -Name $serviceName -ErrorAction SilentlyContinue)) {
    throw "Service '$serviceName' is not installed. Run Install-TaraManagementApiService.ps1 first."
}

Write-Host "Stopping '$serviceName'..."
Stop-Service -Name $serviceName -Force -ErrorAction Stop

$packageRoot = Test-Path -LiteralPath (Join-Path $RepoRoot 'tara.package.manifest.json')

try {
    if ($SkipPublish -and -not $packageRoot) {
        if (-not (Test-Path -LiteralPath (Join-Path $apiDest "$($settings.ManagementFolderName).exe"))) {
            throw "No published binary at '$apiDest'."
        }
        Write-Host "SkipPublish set — leaving binaries in place."
    }
    elseif ($packageRoot) {
        $source = Join-Path $RepoRoot $settings.ManagementFolderName
        if (-not (Test-Path -LiteralPath (Join-Path $source "$($settings.ManagementFolderName).exe"))) {
            throw "Package Management API binaries not found at '$source'."
        }
        Write-Host "Upgrading from package folder '$source' (sandbox untouched)..."
        robocopy $source $apiDest /MIR /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "robocopy failed with exit code $LASTEXITCODE."
        }
        Assert-TaraPublishedHostLayout -HostDirectory $apiDest -HostBaseName $settings.ManagementFolderName -InstallRoot $InstallRoot
    }
    else {
        Publish-TaraProject -ProjectPath $projectPath -OutputPath $staging
        Write-Host "Replacing binaries under '$apiDest' (sandbox untouched)..."
        robocopy $staging $apiDest /MIR /XF appsettings*.json /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "robocopy failed with exit code $LASTEXITCODE."
        }
    }
}
finally {
    if (Test-Path -LiteralPath $staging) {
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    }

    $exePath = Join-Path $apiDest "$($settings.ManagementFolderName).exe"
    $sandboxRoot = Join-Path $InstallRoot $settings.SandboxFolderName
    Write-Host "Starting '$serviceName'..."
    Start-TaraWindowsService -ServiceName $serviceName -InstallRoot $InstallRoot -ExePath $exePath -SandboxRoot $sandboxRoot
}

Write-Host '[OK] Management API upgrade complete. Sandbox configuration was not modified.'