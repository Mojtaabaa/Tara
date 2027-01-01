#Requires -Version 5.1
<#
.SYNOPSIS
    Clean reinstall: backup sandbox, remove services, repair ACLs, run full Install-TaraSite.ps1.
.DESCRIPTION
    Use when a previous install left partial binaries, ACL lockout, or broken Windows services.
    PackageRoot must be the extracted site-install folder (contains tara.package.manifest.json).
    Use -Preview to inspect the plan without changing files or services.
.EXAMPLE
    .\Run-TaraCleanInstall.ps1 -InstallRoot C:\inetpub\Tara -IncludeManagementApi -ConfigureIis
#>
[CmdletBinding()]
param(
    [string] $PackageRoot,
    [string] $InstallRoot,
    [switch] $IncludeManagementApi,
    [switch] $SkipProxy,
    [switch] $ConfigureIis,
    [switch] $SkipSandboxBackup,
    [string] $IisHostName,
    [int] $IisHttpPort,
    [int] $IisHttpsPort,
    [switch] $IisEnableHttps,
    [string] $IisSslThumbprint,
    [switch] $IisHttpsOnly,
    [string] $IisSiteName,
    [string] $IisCertificateStore = 'My',
    [string] $ManagementApiBaseUri,
    [int] $ProxyPort = 0,
    [int] $ManagementApiPort = 0,
    [string] $SqlConnectionString = '',
    [string] $SqlConnectionStringFile = '',
    [switch] $SkipPackageChecksum,
    [switch] $SkipPreflight,
    [switch] $SkipHealthCheck,
    [int] $HealthCheckTimeoutSeconds = 60,
    [switch] $AllowMissingIisModules,
    [switch] $Preview
)

$ErrorActionPreference = 'Stop'
if (-not $PackageRoot) { $PackageRoot = $PSScriptRoot }

$manifestPath = Join-Path $PackageRoot 'tara.package.manifest.json'
if (-not (Test-Path -LiteralPath $manifestPath)) {
    throw '[TARA-CLEAN-001] PackageRoot must be the extracted install folder (missing tara.package.manifest.json).'
}

$settingsPath = Join-Path $PackageRoot 'deployment\WindowsService\tara.install.settings.psd1'
if (-not (Test-Path -LiteralPath $settingsPath)) {
    throw '[TARA-CLEAN-002] Installer settings missing under package (deployment\WindowsService\tara.install.settings.psd1).'
}
$settings = Import-PowerShellDataFile -Path $settingsPath
if (-not $InstallRoot) { $InstallRoot = $settings.DefaultInstallRoot }

$ws = Join-Path $PackageRoot 'deployment\WindowsService\TaraWindowsService.Common.ps1'
. $ws

$installArgs = @{
    PackageRoot          = $PackageRoot
    InstallRoot          = $InstallRoot
    IncludeManagementApi = $IncludeManagementApi.IsPresent
    SkipProxy            = $SkipProxy.IsPresent
    ConfigureIis         = $ConfigureIis.IsPresent
    Force                = $true
}
if ($IisHostName) { $installArgs['IisHostName'] = $IisHostName }
if ($IisHttpPort) { $installArgs['IisHttpPort'] = $IisHttpPort }
if ($IisHttpsPort) { $installArgs['IisHttpsPort'] = $IisHttpsPort }
if ($IisEnableHttps) { $installArgs['IisEnableHttps'] = $true }
if ($IisSslThumbprint) { $installArgs['IisSslThumbprint'] = $IisSslThumbprint }
if ($IisHttpsOnly) { $installArgs['IisHttpsOnly'] = $true }
if ($IisSiteName) { $installArgs['IisSiteName'] = $IisSiteName }
if ($IisCertificateStore) { $installArgs['IisCertificateStore'] = $IisCertificateStore }
if ($ManagementApiBaseUri) { $installArgs['ManagementApiBaseUri'] = $ManagementApiBaseUri }
if ($ProxyPort -gt 0) { $installArgs['ProxyPort'] = $ProxyPort }
if ($ManagementApiPort -gt 0) { $installArgs['ManagementApiPort'] = $ManagementApiPort }
if ($SqlConnectionString) { $installArgs['SqlConnectionString'] = $SqlConnectionString }
if ($SqlConnectionStringFile) { $installArgs['SqlConnectionStringFile'] = $SqlConnectionStringFile }
if ($SkipPackageChecksum) { $installArgs['SkipPackageChecksum'] = $true }
if ($SkipPreflight) { $installArgs['SkipPreflight'] = $true }
if ($SkipHealthCheck) { $installArgs['SkipHealthCheck'] = $true }
if ($HealthCheckTimeoutSeconds -gt 0) { $installArgs['HealthCheckTimeoutSeconds'] = $HealthCheckTimeoutSeconds }
if ($AllowMissingIisModules) { $installArgs['AllowMissingIisModules'] = $true }

if ($Preview) {
    Write-Host '=== TARA clean reinstall PREVIEW (no changes) ==='
    Write-Host "  Target: $InstallRoot"
    Write-Host "  Plan: backup sandbox$(if ($SkipSandboxBackup) { ' (backup skipped)' } else { '' }), remove TARA services, repair ACLs, then run Install-TaraSite.ps1."
    $previewArgs = @{}
    foreach ($key in $installArgs.Keys) { $previewArgs[$key] = $installArgs[$key] }
    $previewArgs['Preview'] = $true
    & (Join-Path $PackageRoot 'Install-TaraSite.ps1') @previewArgs
    return
}

Assert-TaraAdministrator

Write-Host '=== TARA clean reinstall ==='
Write-Host "  Package: $PackageRoot"
Write-Host "  Target:  $InstallRoot"

$sandbox = Join-Path $InstallRoot 'sandbox'
if ((Test-Path -LiteralPath $sandbox) -and -not $SkipSandboxBackup) {
    $backupRoot = Join-Path $InstallRoot 'backup'
    $path = Backup-TaraSandbox -SandboxRoot $sandbox -BackupRoot $backupRoot
    if ($path) { Write-Host "[OK] Sandbox backed up to $path" }
}

Ensure-TaraInstallRootAccessible -InstallRoot $InstallRoot

$installerDir = Join-Path $PackageRoot 'deployment\WindowsService'
& (Join-Path $installerDir 'Uninstall-TaraManagementApiService.ps1') -InstallRoot $InstallRoot
& (Join-Path $installerDir 'Uninstall-TaraProxyService.ps1') -InstallRoot $InstallRoot
Repair-TaraLockedInstallDirectories -InstallRoot $InstallRoot

& (Join-Path $PackageRoot 'Install-TaraSite.ps1') @installArgs

Write-Host @'

=== Clean install finished ===
Verify:
  Get-Service TARA.Proxy, TARA.Management.API
  Test-Path C:\inetpub\Tara\TARA.Proxy.Host\TARA.Proxy.Host.runtimeconfig.json
  curl.exe http://127.0.0.1:5080/health/live
  curl.exe http://127.0.0.1:5116/health/live
Configure SQL and auth in sandbox\TARA.Management.API\appsettings.Production.json if not done yet.

'@ -replace 'C:\\inetpub\\Tara', $InstallRoot
