#Requires -Version 5.1
<#
.SYNOPSIS
    Installs or repairs the TARA.Proxy Windows Service with a least-privilege virtual service account.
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

    $serviceName = $settings.ProxyServiceName
    $serviceIdentity = "NT SERVICE\$serviceName"
    $proxyDest = Join-Path $InstallRoot $settings.ProxyFolderName
    $projectPath = Join-Path $RepoRoot "src\DataPlane\$($settings.ProxyFolderName)\$($settings.ProxyFolderName).csproj"

    Ensure-TaraInstallRootAccessible -InstallRoot $InstallRoot

    $serviceExists = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if ($serviceExists -and -not $Force) {
        Write-TaraInstallGuidance -Topic ServiceAlreadyExists -InstallRoot $InstallRoot -ServiceName $serviceName
        throw "[TARA-SVC-002] Service '$serviceName' already exists. Use -Force to repair and reinstall."
    }

    if ($serviceExists -and $Force) {
        Write-Host "Repairing existing '$serviceName' installation (-Force)..."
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

    Write-Host "Install root: $InstallRoot"
    New-Item -ItemType Directory -Path $InstallRoot -Force | Out-Null

    if (-not $SkipPublish) {
        Publish-TaraProject -ProjectPath $projectPath -OutputPath $proxyDest
    }
    elseif (-not (Test-Path -LiteralPath (Join-Path $proxyDest "$($settings.ProxyFolderName).exe"))) {
        throw "[TARA-SBX-001] Published binary not found at '$proxyDest'. Run Install-TaraSite.ps1 from the package folder."
    }

    Assert-TaraPublishedHostLayout -HostDirectory $proxyDest -HostBaseName $settings.ProxyFolderName -InstallRoot $InstallRoot

    $sandboxRoot = Copy-TaraSandboxSeed -RepoRoot $RepoRoot -InstallRoot $InstallRoot

    $exePath = Join-Path $proxyDest "$($settings.ProxyFolderName).exe"
    $binPath = "`"$exePath`""

    if (-not $serviceExists) {
        sc.exe create $serviceName binPath= $binPath start= auto DisplayName= "$($settings.ProxyDisplayName)" | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "sc.exe create failed with exit code $LASTEXITCODE." }
        sc.exe description $serviceName "TARA data-plane reverse proxy (YARP/Kestrel)." | Out-Null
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
            -ServiceName $serviceName -BinaryPath $proxyDest -SandboxRoot $sandboxRoot -SandboxRights ReadAndExecute
    }
    catch {
        Write-TaraInstallGuidance -Topic ServiceIdentityAcl -InstallRoot $InstallRoot -ServiceName $serviceName -Detail $_.Exception.Message
        throw
    }

    $envBlock = @(
        "TARA_SANDBOX_ROOT=$sandboxRoot"
        'DOTNET_ENVIRONMENT=Production'
        'ASPNETCORE_ENVIRONMENT=Production'
    )
    Set-TaraServiceEnvironment -ServiceName $serviceName -Environment $envBlock

    Write-Host "Starting service '$serviceName'..."
    Start-TaraWindowsService -ServiceName $serviceName -InstallRoot $InstallRoot -ExePath $exePath -SandboxRoot $sandboxRoot

    $healthBase = Get-TaraKestrelHealthBaseUrl -HostDirectory $proxyDest -DefaultPort 5080
    $liveUrl = "$healthBase/health/live"
    if ($SkipHealthCheck) {
        Write-Host "[INFO] Proxy health check skipped (-SkipHealthCheck). Check $liveUrl manually."
    }
    else {
        Write-Host "Waiting for health endpoint ($liveUrl)..."
        $healthy = Wait-TaraHttpHealth -Url $liveUrl -TimeoutSeconds $HealthCheckTimeoutSeconds
        if (-not $healthy) {
            Write-TaraInstallGuidance -Topic ProxyHealthTimeout -InstallRoot $InstallRoot `
                -Detail "Install continued; check configuration and restart the service. Health URL: $liveUrl"
            Write-Warning '[TARA-HEALTH-001] Proxy health check did not succeed (see guidance above).'
        }
        else {
            Write-Host '[OK] TARA.Proxy is running.'
        }
    }

    Write-Host @"

Installed:
  Service:  $serviceName ($serviceIdentity)
  Binary:   $exePath
  Sandbox:  $sandboxRoot  (preserved on future upgrades)

Upgrade binaries only:
  .\Update-TaraProxyService.ps1 -InstallRoot `"$InstallRoot`"

"@
}
catch {
    $msg = $_.Exception.Message
    if ($msg -notmatch '^\[TARA-') {
        Write-TaraInstallGuidance -Topic Generic -InstallRoot $(if ($InstallRoot) { $InstallRoot } else { 'C:\inetpub\Tara' }) -Detail $msg
    }
    throw
}