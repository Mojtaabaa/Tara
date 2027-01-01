#Requires -Version 5.1
<#
.SYNOPSIS
    Optional: installs TARA.Management.API as a Windows Service (IIS hosting remains supported for production consoles).
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [string] $RepoRoot,
    [switch] $SkipPublish,
    [switch] $Force,
    [switch] $SkipHealthCheck,
    [int] $HealthCheckTimeoutSeconds = 60
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\TaraWindowsService.Common.ps1"

try {
    Assert-TaraAdministrator
    $settings = Get-TaraInstallSettings
    if (-not $InstallRoot) { $InstallRoot = $settings.DefaultInstallRoot }
    if (-not $RepoRoot) { $RepoRoot = Get-TaraInstallSourceRoot -StartPath $PSScriptRoot }

    $serviceName = $settings.ManagementServiceName
    $serviceIdentity = "NT SERVICE\$serviceName"
    $apiDest = Join-Path $InstallRoot $settings.ManagementFolderName
    $projectPath = Join-Path $RepoRoot "src\ControlPlane\$($settings.ManagementFolderName)\$($settings.ManagementFolderName).csproj"

    Ensure-TaraInstallRootAccessible -InstallRoot $InstallRoot

    $serviceExists = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if ($serviceExists -and -not $Force) {
        Write-TaraInstallGuidance -Topic ServiceAlreadyExists -InstallRoot $InstallRoot -ServiceName $serviceName
        throw "[TARA-SVC-002] Service '$serviceName' already exists. Use -Force to repair and reinstall."
    }

    if ($serviceExists -and $Force) {
        if ($serviceExists.Status -ne 'Stopped') {
            Stop-Service -Name $serviceName -Force -ErrorAction SilentlyContinue
            Wait-TaraServiceStopped -ServiceName $serviceName
        }
        Ensure-TaraInstallRootAccessible -InstallRoot $InstallRoot
    }

    if (-not (Test-TaraAspNetCore10RuntimeInstalled)) {
        Write-TaraInstallGuidance -Topic ServiceStartFailed -InstallRoot $InstallRoot -ServiceName $serviceName `
            -Detail 'ASP.NET Core 10.0 Hosting Bundle / runtime was not detected before service start.'
        throw '[TARA-SVC-003] Missing Microsoft.AspNetCore.App 10.x runtime. Install Hosting Bundle and reboot, then re-run with -Force.'
    }

    New-Item -ItemType Directory -Path $InstallRoot -Force | Out-Null
    if (-not $SkipPublish) {
        Publish-TaraProject -ProjectPath $projectPath -OutputPath $apiDest
    }
    elseif (-not (Test-Path -LiteralPath (Join-Path $apiDest "$($settings.ManagementFolderName).exe"))) {
        throw "[TARA-SBX-001] Published binary not found at '$apiDest'. Run Install-TaraSite.ps1 from the package folder."
    }

    Assert-TaraPublishedHostLayout -HostDirectory $apiDest -HostBaseName $settings.ManagementFolderName -InstallRoot $InstallRoot

    $sandboxRoot = Copy-TaraSandboxSeed -RepoRoot $RepoRoot -InstallRoot $InstallRoot

    $exePath = Join-Path $apiDest "$($settings.ManagementFolderName).exe"
    $binPath = "`"$exePath`""

    if (-not $serviceExists) {
        sc.exe create $serviceName binPath= $binPath start= auto DisplayName= "$($settings.ManagementDisplayName)" | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "sc.exe create failed with exit code $LASTEXITCODE." }
        sc.exe description $serviceName "TARA control-plane management API." | Out-Null
    }
    else {
        sc.exe config $serviceName binPath= $binPath start= auto | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "sc.exe config failed with exit code $LASTEXITCODE." }
    }

    sc.exe config $serviceName obj= $serviceIdentity | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "sc.exe config (service account) failed with exit code $LASTEXITCODE." }
    sc.exe failure $serviceName reset= 86400 actions= restart/60000/restart/60000/restart/60000 | Out-Null

    try {
        Grant-TaraServiceInstallLayoutAccess -InstallRoot $InstallRoot -ServiceIdentity $serviceIdentity `
            -ServiceName $serviceName -BinaryPath $apiDest -SandboxRoot $sandboxRoot -SandboxRights Modify
    }
    catch {
        Write-TaraInstallGuidance -Topic ServiceIdentityAcl -InstallRoot $InstallRoot -ServiceName $serviceName -Detail $_.Exception.Message
        throw
    }

    Set-TaraServiceEnvironment -ServiceName $serviceName -Environment @(
        "TARA_SANDBOX_ROOT=$sandboxRoot"
        'DOTNET_ENVIRONMENT=Production'
        'ASPNETCORE_ENVIRONMENT=Production'
    )

    Write-Host "Starting service '$serviceName'..."
    Start-TaraWindowsService -ServiceName $serviceName -InstallRoot $InstallRoot -ExePath $exePath -SandboxRoot $sandboxRoot

    $healthBase = Get-TaraKestrelHealthBaseUrl -HostDirectory $apiDest -DefaultPort 5116
    $liveUrl = "$healthBase/health/live"
    if ($SkipHealthCheck) {
        Write-Host "[INFO] Management API health check skipped (-SkipHealthCheck). Check $liveUrl manually."
    }
    else {
        Write-Host "Waiting for health endpoint ($liveUrl)..."
        $healthy = Wait-TaraHttpHealth -Url $liveUrl -TimeoutSeconds $HealthCheckTimeoutSeconds
        if (-not $healthy) {
            Write-Warning "[TARA-HEALTH-002] Management API started but $liveUrl did not return HTTP 200. Check SQL connection and logs, then restart the service."
        }
        else {
            Write-Host '[OK] Management API is running.'
        }
    }
    Write-Host "[OK] $serviceName installed. Configure SQL in $sandboxRoot\$($settings.ManagementFolderName)\appsettings.Production.json if not configured yet."
}
catch {
    $msg = $_.Exception.Message
    if ($msg -notmatch '^\[TARA-') {
        Write-TaraInstallGuidance -Topic Generic -InstallRoot $(if ($InstallRoot) { $InstallRoot } else { 'C:\inetpub\Tara' }) -Detail $msg
    }
    throw
}