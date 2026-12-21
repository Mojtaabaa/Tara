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
    [switch] $Force
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\TaraWindowsService.Common.ps1"

Assert-TaraAdministrator
$settings = Get-TaraInstallSettings
if (-not $InstallRoot) { $InstallRoot = $settings.DefaultInstallRoot }
if (-not $RepoRoot) { $RepoRoot = Get-TaraInstallSourceRoot -StartPath $PSScriptRoot }

$serviceName = $settings.ProxyServiceName
$serviceIdentity = "NT SERVICE\$serviceName"
$proxyDest = Join-Path $InstallRoot $settings.ProxyFolderName
$projectPath = Join-Path $RepoRoot "src\DataPlane\$($settings.ProxyFolderName)\$($settings.ProxyFolderName).csproj"

if ((Get-Service -Name $serviceName -ErrorAction SilentlyContinue) -and -not $Force) {
    throw "Service '$serviceName' already exists. Use -Force to reinstall binaries and repair ACLs."
}

Write-Host "Install root: $InstallRoot"
New-Item -ItemType Directory -Path $InstallRoot -Force | Out-Null

if (-not $SkipPublish) {
    Publish-TaraProject -ProjectPath $projectPath -OutputPath $proxyDest
}
elseif (-not (Test-Path -LiteralPath (Join-Path $proxyDest "$($settings.ProxyFolderName).exe"))) {
    throw "Published binary not found at '$proxyDest'. Remove -SkipPublish or publish manually."
}

$sandboxRoot = Copy-TaraSandboxSeed -RepoRoot $RepoRoot -InstallRoot $InstallRoot

Grant-TaraServiceDirectoryAccess -Path $proxyDest -Identity $serviceIdentity -Rights ReadAndExecute
Grant-TaraServiceDirectoryAccess -Path $sandboxRoot -Identity $serviceIdentity -Rights ReadAndExecute

$exePath = Join-Path $proxyDest "$($settings.ProxyFolderName).exe"
$binPath = "`"$exePath`""

$existing = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if (-not $existing) {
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

$envBlock = @(
    "TARA_SANDBOX_ROOT=$sandboxRoot"
    'DOTNET_ENVIRONMENT=Production'
    'ASPNETCORE_ENVIRONMENT=Production'
)
Set-TaraServiceEnvironment -ServiceName $serviceName -Environment $envBlock

Write-Host "Starting service '$serviceName'..."
Start-Service -Name $serviceName

$liveUrl = 'http://127.0.0.1:5080/health/live'
Write-Host "Waiting for health endpoint ($liveUrl)..."
$healthy = $false
for ($i = 0; $i -lt 30; $i++) {
    try {
        $response = Invoke-WebRequest -Uri $liveUrl -UseBasicParsing -TimeoutSec 2
        if ($response.StatusCode -eq 200) {
            $healthy = $true
            break
        }
    }
    catch {
        Start-Sleep -Seconds 2
    }
}

if (-not $healthy) {
    Write-Warning "Service started but health check did not succeed on port 5080. Verify sandbox URLs and Kestrel bindings."
}
else {
    Write-Host '[OK] TARA.Proxy is running.'
}

Write-Host @"

Installed:
  Service:  $serviceName ($serviceIdentity)
  Binary:   $exePath
  Sandbox:  $sandboxRoot  (preserved on future upgrades)

Upgrade binaries only:
  .\Update-TaraProxyService.ps1 -InstallRoot `"$InstallRoot`"

"@