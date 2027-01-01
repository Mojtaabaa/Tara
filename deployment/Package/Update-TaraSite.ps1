#Requires -Version 5.1
<#
.SYNOPSIS
    Upgrades TARA from an offline site-update package (binaries + console + docs; sandbox preserved).
.DESCRIPTION
    Auto-detects installed Windows services/components, backs up replaced files, verifies health and
    rolls back automatically on failure. Supports preview (-Preview), custom scopes and console-only mode.
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [string] $PackageRoot,
    [switch] $IncludeManagementApi,
    [switch] $UpdateConsole,
    [switch] $UpdateDocs,
    [switch] $RollingProxyUpgrade,
    [string] $ProxyHealthBaseUrl = '',
    [switch] $ConsoleOnly,
    [switch] $RecycleIisAppPool,
    [switch] $SkipIisRecycle,
    [string] $IisSiteName,
    [switch] $Force,
    [switch] $SkipProxy,
    [switch] $SkipManagementApi,
    [switch] $SkipConsole,
    [switch] $SkipDocs,
    [switch] $NoBackup,
    [switch] $NoRollbackOnFailure,
    [switch] $SkipPackageChecksum,
    [switch] $SkipHealthCheck,
    [int] $HealthCheckTimeoutSeconds = 60,
    [switch] $Preview
)

$ErrorActionPreference = 'Stop'

if (-not $PackageRoot) {
    $PackageRoot = $PSScriptRoot
}

$manifestPath = Join-Path $PackageRoot 'tara.package.manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) {
    throw "Package manifest not found at '$manifestPath'."
}

$manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($manifest.product -and $manifest.product -ne 'TARA') {
    throw "Package manifest product '$($manifest.product)' is not TARA. Refusing to update."
}
if ($manifest.packageKind -and $manifest.packageKind -notin @('site-update', 'site-install')) {
    throw "Unsupported packageKind '$($manifest.packageKind)'. Use a TARA site-update or site-install package."
}
if ($manifest.targetFramework -and $manifest.targetFramework -ne 'net10.0') {
    Write-Warning "Package targets '$($manifest.targetFramework)' but this installer expects net10.0."
}

$settingsPath = Join-Path $PackageRoot 'deployment\WindowsService\tara.install.settings.psd1'
if (-not (Test-Path -LiteralPath $settingsPath)) {
    throw 'Installer settings missing under package.'
}
$settings = Import-PowerShellDataFile -Path $settingsPath

if (-not $InstallRoot) {
    $InstallRoot = $settings.DefaultInstallRoot
}

. (Join-Path $PackageRoot 'deployment\WindowsService\TaraWindowsService.Common.ps1')
if (-not $Preview) {
    Assert-TaraAdministrator
}

if ($IncludeManagementApi -and $SkipManagementApi) {
    throw 'Specify either -IncludeManagementApi or -SkipManagementApi, not both.'
}
if ($ConsoleOnly -and ($IncludeManagementApi -or $RollingProxyUpgrade)) {
    throw '-ConsoleOnly cannot be combined with -IncludeManagementApi or -RollingProxyUpgrade.'
}
if ($Force) {
    Write-Host 'Note: -Force is retained for backward compatibility and ignored by site update.'
}

if (-not $SkipPackageChecksum) {
    Test-TaraPackageChecksums -PackageRoot $PackageRoot
}
elseif (-not $Preview) {
    Write-Warning 'Package checksum verification skipped (-SkipPackageChecksum).'
}

$proxyExe = Join-Path $PackageRoot "$($settings.ProxyFolderName)\$($settings.ProxyFolderName).exe"
$apiExe = Join-Path $PackageRoot "$($settings.ManagementFolderName)\$($settings.ManagementFolderName).exe"
$consoleSource = Join-Path $PackageRoot 'TARA.Console'
$docsSource = Join-Path $PackageRoot 'docs'
$packageHasProxy = Test-Path -LiteralPath $proxyExe
$packageHasApi = Test-Path -LiteralPath $apiExe
$packageHasConsole = Test-Path -LiteralPath (Join-Path $consoleSource 'index.html')
$packageHasDocs = Test-Path -LiteralPath $docsSource
$configDefaultsRoot = Join-Path $PackageRoot 'config-defaults\sandbox'
if (-not (Test-Path -LiteralPath $configDefaultsRoot)) {
    $legacySandboxSeed = Join-Path $PackageRoot 'sandbox'
    if (Test-Path -LiteralPath $legacySandboxSeed) { $configDefaultsRoot = $legacySandboxSeed }
}

$proxyService = Get-Service -Name $settings.ProxyServiceName -ErrorAction SilentlyContinue
$apiService = Get-Service -Name $settings.ManagementServiceName -ErrorAction SilentlyContinue
$proxyExisted = $null -ne $proxyService
$apiExisted = $null -ne $apiService

if (-not (Test-Path -LiteralPath $InstallRoot)) {
    throw "Install root '$InstallRoot' does not exist. Use a site-install package first."
}

# Determine scope. Default: update every installed service/component present in the package.
$doProxy = $false
$doApi = $false
$doConsole = $false
$doDocs = $false

if ($ConsoleOnly) {
    if (-not $packageHasConsole) { throw 'Update package does not contain TARA.Console (use a full update package).' }
    if ($PSBoundParameters.ContainsKey('UpdateConsole')) {
        $doConsole = [bool]$UpdateConsole -and -not $SkipConsole
    }
    else {
        $doConsole = -not $SkipConsole
    }
    $doDocs = ($UpdateDocs -and -not $SkipDocs)
    if (-not $doConsole -and -not $doDocs) { throw 'Nothing to update: both console and docs are skipped.' }
}
else {
    if ($null -eq $proxyService -and $null -eq $apiService) {
        Write-Warning "No TARA Windows services are installed under '$InstallRoot'. Only console/docs components can be updated."
    }

    if (-not $SkipProxy -and $null -ne $proxyService) {
        if (-not $packageHasProxy) { throw "Update package is missing proxy binaries at '$proxyExe'. Use Build-TaraSiteUpdatePackage.ps1." }
        $doProxy = $true
    }
    elseif (-not $SkipProxy -and $null -eq $proxyService) {
        Write-Host "Service '$($settings.ProxyServiceName)' is not installed - proxy update skipped."
    }

    if ($SkipManagementApi) {
        $doApi = $false
    }
    elseif ($IncludeManagementApi) {
        if ($null -eq $apiService) {
            Write-Warning "Management API service '$($settings.ManagementServiceName)' is not installed - Management API update skipped. Use the site-install package to install it."
        }
        elseif (-not $packageHasApi) { throw "Management API upgrade requested but binaries were not found at '$apiExe'." }
        else { $doApi = $true }
    }
    elseif ($null -ne $apiService) {
        if (-not $packageHasApi) { throw "Management API service is installed but update package is missing '$apiExe'." }
        $doApi = $true
    }
    else {
        Write-Host "Service '$($settings.ManagementServiceName)' is not installed - Management API update skipped."
    }

    if ($RollingProxyUpgrade -and -not $doProxy) {
        throw '-RollingProxyUpgrade requires an installed and selected TARA.Proxy service.'
    }

    if ($PSBoundParameters.ContainsKey('UpdateConsole')) {
        $doConsole = [bool]$UpdateConsole
    }
    else {
        $doConsole = $packageHasConsole
    }
    if ($SkipConsole) { $doConsole = $false }
    if ($doConsole -and -not $packageHasConsole) { throw "Console payload missing under '$consoleSource'." }

    $doDocs = $UpdateDocs -and -not $SkipDocs
    if ($SkipDocs) { $doDocs = $false }

    if (-not $doProxy -and -not $doApi -and -not $doConsole -and -not $doDocs) {
        throw 'Nothing to update: all components are skipped or not applicable.'
    }
}

Write-Host 'TARA site update'
Write-Host "  Package:  $(Resolve-Path -LiteralPath $PackageRoot)"
Write-Host "  Install:  $InstallRoot"
Write-Host "  Version:  $($manifest.version)"
Write-Host '  sandbox:  preserved (not overwritten)'
if ($Preview) { Write-Host '  Mode:     PREVIEW (no files or services will be changed)' }
Write-Host ("  Scope:    proxy={0}, managementApi={1}, console={2}, docs={3}" -f $doProxy, $doApi, $doConsole, $doDocs)

if ($Preview) {
    if (-not $NoBackup) {
        Write-Host '  Backup:   will be created under <InstallRoot>\backup\pre-update-*'
    }
    if (Test-Path -LiteralPath $configDefaultsRoot) {
        Write-Host '  Config:   new sandbox config keys will be merged (existing values preserved)'
    }
    Write-Host 'Preview complete. No changes were made.'
    return
}

Ensure-TaraInstallRootAccessible -InstallRoot $InstallRoot

$installerDir = Join-Path $InstallRoot 'deployment\WindowsService'
$backupRoot = Join-Path $InstallRoot 'backup'
$safeVersion = ($manifest.version -replace '[^A-Za-z0-9._-]', '_')
$backupPath = Join-Path $backupRoot ("pre-update-{0}-{1}" -f $safeVersion, (Get-Date -Format 'yyyyMMdd-HHmmss'))

$backupTargets = [ordered]@{}
if ($doProxy -or $doApi -or $doConsole -or $doDocs) {
    $backupTargets['deployment'] = @{ Source = Join-Path $InstallRoot 'deployment'; Target = Join-Path $InstallRoot 'deployment' }
}
if ($doProxy) { $backupTargets['proxy'] = @{ Source = Join-Path $InstallRoot $settings.ProxyFolderName; Target = Join-Path $InstallRoot $settings.ProxyFolderName } }
if ($doApi) { $backupTargets['api'] = @{ Source = Join-Path $InstallRoot $settings.ManagementFolderName; Target = Join-Path $InstallRoot $settings.ManagementFolderName } }
if ($doConsole) { $backupTargets['console'] = @{ Source = Join-Path $InstallRoot 'TARA.Console'; Target = Join-Path $InstallRoot 'TARA.Console' } }
if ($doDocs) { $backupTargets['docs'] = @{ Source = Join-Path $InstallRoot 'docs'; Target = Join-Path $InstallRoot 'docs' } }

$backupCreated = $false
if (-not $NoBackup) {
    try {
        New-Item -ItemType Directory -Path $backupPath -Force | Out-Null
        foreach ($key in $backupTargets.Keys) {
            $entry = $backupTargets[$key]
            if (Test-Path -LiteralPath $entry.Source) {
                [void](Backup-TaraDirectory -Source $entry.Source -BackupPath (Join-Path $backupPath $key))
            }
        }
        foreach ($rootFile in @('tara.package.manifest.json', 'SHA256SUMS.json')) {
            $sourceFile = Join-Path $InstallRoot $rootFile
            if (Test-Path -LiteralPath $sourceFile) {
                Copy-Item -LiteralPath $sourceFile -Destination (Join-Path $backupPath $rootFile) -Force
            }
        }
        $backupInfo = [ordered]@{
            createdUtc = (Get-Date).ToUniversalTime().ToString('o')
            version = $manifest.version
            components = @($backupTargets.Keys)
        }
        $backupInfo | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $backupPath 'backup-info.json') -Encoding UTF8
        $backupCreated = $true
        Write-Host "[OK] Backup created: $backupPath"
    }
    catch {
        throw "[TARA-UPD-BACKUP-001] Could not create pre-update backup: $($_.Exception.Message). Update aborted before changes."
    }
}

$healthTimeout = if ($HealthCheckTimeoutSeconds -gt 0) { $HealthCheckTimeoutSeconds } else { 60 }
$packageIsInstallRoot = Test-TaraPathsEqual -Left $PackageRoot -Right $InstallRoot
$configMergeResults = @()
$configChangesCount = 0

try {
    Write-Host "[1/5] Refreshing deployment scripts -> $installerDir"
    $scriptPayload = Join-Path $PackageRoot 'deployment\WindowsService'
    if ($packageIsInstallRoot) {
        Write-Host 'In-place update package: deployment scripts already located under install root.'
    }
    else {
        if (-not (Test-Path -LiteralPath $installerDir)) {
            New-Item -ItemType Directory -Path $installerDir -Force | Out-Null
        }
        robocopy $scriptPayload $installerDir /E /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "Failed to refresh deployment scripts (robocopy exit $LASTEXITCODE)."
        }
    }

    if (Test-Path -LiteralPath $configDefaultsRoot) {
        Write-Host '[config] Merging new sandbox config keys (existing values preserved)...'
        $configBackup = if ($backupCreated) { Join-Path $backupPath 'config' } else { '' }
        $configMergeResults = @(Merge-TaraSandboxConfigDefaults -InstallRoot $InstallRoot -DefaultsRoot $configDefaultsRoot -BackupDirectory $configBackup)
        $configChangesCount = @($configMergeResults).Count
        if ($configChangesCount -eq 0) {
            Write-Host '[OK] Sandbox config already contains all template keys.'
        }
        foreach ($mergeResult in @($configMergeResults)) {
            $addedList = if ($mergeResult.AddedPaths -and @($mergeResult.AddedPaths).Count -gt 0) {
                (@($mergeResult.AddedPaths) -join ', ')
            }
            else { '(none)' }
            if ($mergeResult.Action -eq 'created') {
                Write-Host "[OK] $($mergeResult.RelativePath): created from template"
            }
            else {
                Write-Host "[OK] $($mergeResult.RelativePath): added $addedList"
            }
        }
    }
    else {
        Write-Host '[config] Package has no config defaults; sandbox config unchanged.'
    }

    $commonArgs = @{
        InstallRoot  = $InstallRoot
        RepoRoot     = $PackageRoot
        SkipPublish  = $true
    }
    if ($SkipHealthCheck) { $commonArgs['SkipHealthCheck'] = $true }
    if ($healthTimeout -gt 0) { $commonArgs['HealthCheckTimeoutSeconds'] = $healthTimeout }

    if ($doProxy) {
        Write-Host '[2/5] Updating TARA.Proxy (sandbox untouched)'
        if ($RollingProxyUpgrade) {
            $defaultProxyHealth = Get-TaraKestrelHealthBaseUrl -HostDirectory (Join-Path $InstallRoot 'sandbox\TARA.Proxy.Host') -DefaultPort 5080
            $rollingArgs = @{
                InstallRoot        = $InstallRoot
                RepoRoot           = $PackageRoot
                ProxyHealthBaseUrl = if ($ProxyHealthBaseUrl) { $ProxyHealthBaseUrl } else { $defaultProxyHealth }
            }
            & (Join-Path $installerDir 'Invoke-TaraRollingProxyUpgrade.ps1') @rollingArgs
        }
        else {
            & (Join-Path $installerDir 'Update-TaraProxyService.ps1') @commonArgs
        }
    }
    else {
        Write-Host '[2/5] Proxy update skipped'
    }

    if ($doApi) {
        Write-Host '[3/5] Updating TARA.Management.API (sandbox untouched)'
        & (Join-Path $installerDir 'Update-TaraManagementApiService.ps1') @commonArgs
    }
    else {
        Write-Host '[3/5] Management API update skipped'
    }

    if ($doConsole) {
        Write-Host "[4/5] Updating console static files -> $(Join-Path $InstallRoot 'TARA.Console')"
        New-Item -ItemType Directory -Path (Join-Path $InstallRoot 'TARA.Console') -Force | Out-Null
        robocopy $consoleSource (Join-Path $InstallRoot 'TARA.Console') /MIR /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "Console robocopy failed with exit code $LASTEXITCODE."
        }
    }
    else {
        Write-Host '[4/5] Console update skipped'
    }

    if ($doDocs) {
        Write-Host '[5/5] Updating docs'
        if (-not $packageHasDocs) { throw "Docs payload missing under '$docsSource'." }
        New-Item -ItemType Directory -Path (Join-Path $InstallRoot 'docs') -Force | Out-Null
        robocopy $docsSource (Join-Path $InstallRoot 'docs') /E /NFL /NDL /NJH /NJS /nc /ns /np | Out-Null
        if ($LASTEXITCODE -ge 8) {
            throw "Docs robocopy failed with exit code $LASTEXITCODE."
        }
    }
    else {
        Write-Host '[5/5] Docs update skipped'
    }

    $filesDir = Join-Path $InstallRoot 'sandbox\files'
    if (-not (Test-Path -LiteralPath $filesDir)) {
        New-Item -ItemType Directory -Path $filesDir -Force | Out-Null
        Write-Host "Created $filesDir (profile uploads persist across updates)."
    }

    if (-not $packageIsInstallRoot) {
        Copy-Item -LiteralPath $manifestPath -Destination (Join-Path $InstallRoot 'tara.package.manifest.json') -Force
        if (Test-Path -LiteralPath (Join-Path $PackageRoot 'SHA256SUMS.json')) {
            Copy-Item -LiteralPath (Join-Path $PackageRoot 'SHA256SUMS.json') -Destination (Join-Path $InstallRoot 'SHA256SUMS.json') -Force
        }
    }

    if ($doConsole -and -not $SkipIisRecycle) {
        try {
            if ($IisSiteName) {
                Restart-TaraConsoleIisAppPool -SiteName $IisSiteName
            }
            else {
                Restart-TaraConsoleIisAppPool
            }
        }
        catch {
            Write-Warning "IIS app pool recycle skipped: $($_.Exception.Message)"
        }
    }

    if (-not $SkipHealthCheck) {
        if ($doProxy) {
            $proxyHealthBase = Get-TaraKestrelHealthBaseUrl -HostDirectory (Join-Path $InstallRoot $settings.ProxyFolderName) -DefaultPort 5080
            if (-not (Wait-TaraHttpHealth -Url "$proxyHealthBase/health/live" -TimeoutSeconds $healthTimeout)) {
                throw "[TARA-UPD-HEALTH-001] TARA.Proxy health check failed at $proxyHealthBase/health/live after update."
            }
        }
        if ($doApi) {
            $apiHealthBase = Get-TaraKestrelHealthBaseUrl -HostDirectory (Join-Path $InstallRoot $settings.ManagementFolderName) -DefaultPort 5116
            if (-not (Wait-TaraHttpHealth -Url "$apiHealthBase/health/live" -TimeoutSeconds $healthTimeout)) {
                throw "[TARA-UPD-HEALTH-002] Management API health check failed at $apiHealthBase/health/live after update."
            }
        }
    }

    $updatedSummary = "proxy=$doProxy api=$doApi console=$doConsole docs=$doDocs"
    $backupSummary = if ($backupCreated) { $backupPath } else { '(disabled)' }
    Write-Host @"

Site update complete.
  Install root: $InstallRoot
  Version:      $($manifest.version)
  Updated:      $updatedSummary
  sandbox:      existing values preserved; config files updated: $configChangesCount
  Backup:       $backupSummary

"@
}
catch {
    $originalError = $_
    Write-Warning "[TARA-UPD-003] Update failed: $($originalError.Exception.Message)"
    if (-not $NoRollbackOnFailure -and $backupCreated -and (Test-Path -LiteralPath $backupPath)) {
        try {
            Write-Warning 'Attempting automatic rollback to pre-update backup...'
            $servicesInScope = @()
            if ($doProxy -and $proxyExisted) { $servicesInScope += $settings.ProxyServiceName }
            if ($doApi -and $apiExisted) { $servicesInScope += $settings.ManagementServiceName }
            foreach ($svcName in $servicesInScope) {
                $svc = Get-Service -Name $svcName -ErrorAction SilentlyContinue
                if ($svc -and $svc.Status -ne 'Stopped') {
                    Stop-Service -Name $svcName -Force -ErrorAction SilentlyContinue
                    Wait-TaraServiceStopped -ServiceName $svcName -TimeoutSeconds 30
                }
            }
            foreach ($key in $backupTargets.Keys) {
                $entry = $backupTargets[$key]
                $backupDir = Join-Path $backupPath $key
                if (Test-Path -LiteralPath $backupDir) {
                    [void](Restore-TaraDirectoryBackup -BackupPath $backupDir -TargetPath $entry.Target)
                }
                elseif ((Test-Path -LiteralPath $entry.Target) -and -not (Test-Path -LiteralPath $backupDir)) {
                    # Component did not exist before update; remove newly added files from failed update.
                    Remove-Item -LiteralPath $entry.Target -Recurse -Force -ErrorAction SilentlyContinue
                }
            }
            if (-not $packageIsInstallRoot) {
                foreach ($rootFile in @('tara.package.manifest.json', 'SHA256SUMS.json')) {
                    $backupFile = Join-Path $backupPath $rootFile
                    if (Test-Path -LiteralPath $backupFile) {
                        Copy-Item -LiteralPath $backupFile -Destination (Join-Path $InstallRoot $rootFile) -Force
                    }
                }
            }
            $configBackup = Join-Path $backupPath 'config'
            if (Test-Path -LiteralPath $configBackup) {
                Get-ChildItem -LiteralPath $configBackup -Recurse -File | ForEach-Object {
                    $relativeConfig = $_.FullName.Substring($configBackup.Length).TrimStart('\', '/')
                    $configTarget = Join-Path (Join-Path $InstallRoot 'sandbox') $relativeConfig
                    $configParent = Split-Path -Path $configTarget -Parent
                    if ($configParent -and -not (Test-Path -LiteralPath $configParent)) {
                        New-Item -ItemType Directory -Path $configParent -Force | Out-Null
                    }
                    Copy-Item -LiteralPath $_.FullName -Destination $configTarget -Force
                }
            }
            foreach ($mergeResult in @($configMergeResults)) {
                if ($mergeResult -and $mergeResult.Action -eq 'created' -and (Test-Path -LiteralPath $mergeResult.TargetPath)) {
                    Remove-Item -LiteralPath $mergeResult.TargetPath -Force -ErrorAction SilentlyContinue
                }
            }

            $servicesToRestart = $servicesInScope
            foreach ($svcName in $servicesToRestart) {
                try {
                    $svc = Get-Service -Name $svcName -ErrorAction Stop
                    if ($svc.Status -eq 'Stopped') {
                        Start-Service -Name $svcName -ErrorAction Stop
                        Write-Host "[OK] Restarted $svcName after rollback."
                    }
                }
                catch {
                    Write-Warning "Could not restart $svcName after rollback: $($_.Exception.Message)"
                }
            }
            Write-Warning "[OK] Rollback restored files from $backupPath. Backup retained for investigation/manual recovery."
        }
        catch {
            Write-Warning "[TARA-UPD-ROLLBACK-001] Automatic rollback failed: $($_.Exception.Message). Restore manually from '$backupPath'."
        }
    }
    elseif (-not $NoRollbackOnFailure -and $backupCreated -and (Test-Path -LiteralPath $backupPath)) {
        Write-Warning "Backup is retained at '$backupPath' for manual rollback."
    }
    throw
}
