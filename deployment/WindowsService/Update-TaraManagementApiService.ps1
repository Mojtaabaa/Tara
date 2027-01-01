#Requires -Version 5.1
<#
.SYNOPSIS
    Upgrades TARA.Management.API binaries without touching sandbox configuration, with failure rollback.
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

$serviceName = $settings.ManagementServiceName
$apiDest = Join-Path $InstallRoot $settings.ManagementFolderName
$projectPath = Join-Path $RepoRoot "src\ControlPlane\$($settings.ManagementFolderName)\$($settings.ManagementFolderName).csproj"
$staging = Join-Path $env:TEMP "tara-api-publish-$(Get-Date -Format 'yyyyMMddHHmmss')"
$backupDir = Join-Path $env:TEMP "tara-api-rollback-$(Get-Date -Format 'yyyyMMddHHmmss')"

$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if (-not $service) {
    throw "Service '$serviceName' is not installed. Run Install-TaraManagementApiService.ps1 first."
}

$hadExistingBinaries = Test-Path -LiteralPath $apiDest
if ($hadExistingBinaries) {
    [void](Backup-TaraDirectory -Source $apiDest -BackupPath $backupDir)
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
        if (-not (Test-Path -LiteralPath (Join-Path $apiDest "$($settings.ManagementFolderName).exe"))) {
            throw "No published binary at '$apiDest'."
        }
        Write-Host 'SkipPublish set - leaving binaries in place.'
    }
    elseif ($packageRoot) {
        $source = Join-Path $RepoRoot $settings.ManagementFolderName
        if (-not (Test-Path -LiteralPath (Join-Path $source "$($settings.ManagementFolderName).exe"))) {
            throw "Package Management API binaries not found at '$source'."
        }
        Write-Host "Upgrading from package folder '$source' (sandbox untouched)..."
        robocopy $source $apiDest /MIR /XF appsettings*.json /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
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
        Assert-TaraPublishedHostLayout -HostDirectory $apiDest -HostBaseName $settings.ManagementFolderName -InstallRoot $InstallRoot
    }

    $exePath = Join-Path $apiDest "$($settings.ManagementFolderName).exe"
    $sandboxRoot = Join-Path $InstallRoot $settings.SandboxFolderName
    Write-Host "Starting '$serviceName'..."
    Start-TaraWindowsService -ServiceName $serviceName -InstallRoot $InstallRoot -ExePath $exePath -SandboxRoot $sandboxRoot
    $stopped = $false

    if (-not $SkipHealthCheck) {
        $healthBase = Get-TaraKestrelHealthBaseUrl -HostDirectory $apiDest -DefaultPort 5116
        $liveUrl = "$healthBase/health/live"
        Write-Host "Waiting for health endpoint ($liveUrl)..."
        if (-not (Wait-TaraHttpHealth -Url $liveUrl -TimeoutSeconds $HealthCheckTimeoutSeconds)) {
            throw "[TARA-HEALTH-002] Management API health check failed at $liveUrl after upgrade."
        }
    }

    $updated = $true
    Write-Host '[OK] Management API upgrade complete. Sandbox configuration was not modified (sandbox untouched).'
}
catch {
    $originalError = $_
    Write-Warning "[TARA-UPD-001] Management API update failed: $($originalError.Exception.Message)"
    if ($hadExistingBinaries -and (Test-Path -LiteralPath $backupDir)) {
        try {
            if (-not $stopped) {
                Stop-Service -Name $serviceName -Force -ErrorAction SilentlyContinue
                Wait-TaraServiceStopped -ServiceName $serviceName -TimeoutSeconds 30
            }
            [void](Restore-TaraDirectoryBackup -BackupPath $backupDir -TargetPath $apiDest)
            Write-Warning 'Previous TARA.Management.API binaries restored. Restarting previous version...'
            $exePath = Join-Path $apiDest "$($settings.ManagementFolderName).exe"
            $sandboxRoot = Join-Path $InstallRoot $settings.SandboxFolderName
            Start-TaraWindowsService -ServiceName $serviceName -InstallRoot $InstallRoot -ExePath $exePath -SandboxRoot $sandboxRoot
            Write-Warning 'Rollback to previous TARA.Management.API binaries completed.'
        }
        catch {
            Write-Warning "[TARA-UPD-002] Automatic rollback encountered an error: $($_.Exception.Message). Restore '$backupDir' to '$apiDest' manually and start '$serviceName'."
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
