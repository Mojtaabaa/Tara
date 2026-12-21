#Requires -Version 5.1
<#
.SYNOPSIS
    Upgrades TARA.Proxy binaries without touching sandbox configuration.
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
if (-not $RepoRoot) { $RepoRoot = Get-TaraRepoRoot -StartPath $PSScriptRoot }

$serviceName = $settings.ProxyServiceName
$proxyDest = Join-Path $InstallRoot $settings.ProxyFolderName
$projectPath = Join-Path $RepoRoot "src\DataPlane\$($settings.ProxyFolderName)\$($settings.ProxyFolderName).csproj"
$staging = Join-Path $env:TEMP "tara-proxy-publish-$(Get-Date -Format 'yyyyMMddHHmmss')"

if (-not (Get-Service -Name $serviceName -ErrorAction SilentlyContinue)) {
    throw "Service '$serviceName' is not installed. Run Install-TaraProxyService.ps1 first."
}

Write-Host "Stopping '$serviceName'..."
Stop-Service -Name $serviceName -Force -ErrorAction Stop

try {
    if ($SkipPublish) {
        if (-not (Test-Path -LiteralPath (Join-Path $proxyDest "$($settings.ProxyFolderName).exe"))) {
            throw "No published binary at '$proxyDest'."
        }
        Write-Host "SkipPublish set — leaving binaries in place."
    }
    else {
        Publish-TaraProject -ProjectPath $projectPath -OutputPath $staging
        Write-Host "Replacing binaries under '$proxyDest' (sandbox untouched)..."
        robocopy $staging $proxyDest /MIR /XF appsettings*.json /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "robocopy failed with exit code $LASTEXITCODE."
        }
    }
}
finally {
    if (Test-Path -LiteralPath $staging) {
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    }

    Write-Host "Starting '$serviceName'..."
    Start-Service -Name $serviceName
}

Write-Host '[OK] Upgrade complete. Sandbox configuration was not modified.'