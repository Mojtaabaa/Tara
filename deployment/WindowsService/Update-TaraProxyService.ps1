#Requires -Version 5.1
<#
.SYNOPSIS
    Upgrades TARA.Proxy binaries without touching sandbox configuration, with failure rollback.
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [string] $RepoRoot,
    [switch] $SkipPublish,
    [switch] $SkipHealthCheck,
    [int] $HealthCheckTimeoutSeconds = 60
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\TaraWindowsService.Common.ps1"

Assert-TaraAdministrator
$settings = Get-TaraInstallSettings
if (-not $InstallRoot) { $InstallRoot = $settings.DefaultInstallRoot }
if (-not $RepoRoot) { $RepoRoot = Get-TaraInstallSourceRoot -StartPath $PSScriptRoot }

$serviceName = $settings.ProxyServiceName
$proxyDest = Join-Path $InstallRoot $settings.ProxyFolderName
$projectPath = Join-Path $RepoRoot "src\DataPlane\$($settings.ProxyFolderName)\$($settings.ProxyFolderName).csproj"
$staging = Join-Path $env:TEMP "tara-proxy-publish-$(Get-Date -Format 'yyyyMMddHHmmss')"
$backupDir = Join-Path $env:TEMP "tara-proxy-rollback-$(Get-Date -Format 'yyyyMMddHHmmss')"

$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if (-not $service) {
    throw "Service '$serviceName' is not installed. Run Install-TaraProxyService.ps1 first."
}

$hadExistingBinaries = Test-Path -LiteralPath $proxyDest
if ($hadExistingBinaries) {
    [void](Backup-TaraDirectory -Source $proxyDest -BackupPath $backupDir)
}

$updated = $false
$stopped = $false
try {
    $current = Get-Service -Name $serviceName -ErrorAction Stop
    if ($current.Status -ne 'Stopped') {
        Write-Host "Stopping '$serviceName'..."
        Stop-Service -Name $serviceName -Force -ErrorAction Stop
    }
    Wait-TaraServiceStopped -ServiceName $serviceName
    $stopped = $true

    $packageRoot = Test-Path -LiteralPath (Join-Path $RepoRoot 'tara.package.manifest.json')

    if ($SkipPublish -and -not $packageRoot) {
        if (-not (Test-Path -LiteralPath (Join-Path $proxyDest "$($settings.ProxyFolderName).exe"))) {
            throw "No published binary at '$proxyDest'."
        }
        Write-Host 'SkipPublish set - leaving binaries in place.'
    }
    elseif ($packageRoot) {
        $source = Join-Path $RepoRoot $settings.ProxyFolderName
        if (-not (Test-Path -LiteralPath (Join-Path $source "$($settings.ProxyFolderName).exe"))) {
            throw "Package proxy binaries not found at '$source'."
        }
        Write-Host "Upgrading from package folder '$source' (sandbox untouched)..."
        robocopy $source $proxyDest /MIR /XF appsettings*.json /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "robocopy failed with exit code $LASTEXITCODE."
        }
        Assert-TaraPublishedHostLayout -HostDirectory $proxyDest -HostBaseName $settings.ProxyFolderName -InstallRoot $InstallRoot
    }
    else {
        Publish-TaraProject -ProjectPath $projectPath -OutputPath $staging
        Write-Host "Replacing binaries under '$proxyDest' (sandbox untouched)..."
        robocopy $staging $proxyDest /MIR /XF appsettings*.json /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "robocopy failed with exit code $LASTEXITCODE."
        }
        Assert-TaraPublishedHostLayout -HostDirectory $proxyDest -HostBaseName $settings.ProxyFolderName -InstallRoot $InstallRoot
    }

    $exePath = Join-Path $proxyDest "$($settings.ProxyFolderName).exe"
    $sandboxRoot = Join-Path $InstallRoot $settings.SandboxFolderName
    Write-Host "Starting '$serviceName'..."
    Start-TaraWindowsService -ServiceName $serviceName -InstallRoot $InstallRoot -ExePath $exePath -SandboxRoot $sandboxRoot
    $stopped = $false

    if (-not $SkipHealthCheck) {
        $healthBase = Get-TaraKestrelHealthBaseUrl -HostDirectory $proxyDest -DefaultPort 5080
        $liveUrl = "$healthBase/health/live"
        Write-Host "Waiting for health endpoint ($liveUrl)..."
        if (-not (Wait-TaraHttpHealth -Url $liveUrl -TimeoutSeconds $HealthCheckTimeoutSeconds)) {
            throw "[TARA-HEALTH-001] Proxy health check failed at $liveUrl after upgrade."
        }
    }

    $updated = $true
    Write-Host '[OK] Upgrade complete. Sandbox configuration was not modified (sandbox untouched).'
}
catch {
    $originalError = $_
    Write-Warning "[TARA-UPD-001] Proxy update failed: $($originalError.Exception.Message)"
    if ($hadExistingBinaries -and (Test-Path -LiteralPath $backupDir)) {
        try {
            if (-not $stopped) {
                Stop-Service -Name $serviceName -Force -ErrorAction SilentlyContinue
                Wait-TaraServiceStopped -ServiceName $serviceName -TimeoutSeconds 30
            }
            [void](Restore-TaraDirectoryBackup -BackupPath $backupDir -TargetPath $proxyDest)
            Write-Warning 'Previous TARA.Proxy binaries restored. Restarting previous version...'
            $exePath = Join-Path $proxyDest "$($settings.ProxyFolderName).exe"
            $sandboxRoot = Join-Path $InstallRoot $settings.SandboxFolderName
            Start-TaraWindowsService -ServiceName $serviceName -InstallRoot $InstallRoot -ExePath $exePath -SandboxRoot $sandboxRoot
            Write-Warning 'Rollback to previous TARA.Proxy binaries completed.'
        }
        catch {
            Write-Warning "[TARA-UPD-002] Automatic rollback encountered an error: $($_.Exception.Message). Restore '$backupDir' to '$proxyDest' manually and start '$serviceName'."
        }
    }
    throw
}
finally {
    if ($updated -and (Test-Path -LiteralPath $backupDir)) {
        Remove-Item -LiteralPath $backupDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    if (Test-Path -LiteralPath $staging) {
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
    }
    if (-not $updated -and (Test-Path -LiteralPath $backupDir)) {
        Write-Host "Failure backup retained at: $backupDir"
    }
}
