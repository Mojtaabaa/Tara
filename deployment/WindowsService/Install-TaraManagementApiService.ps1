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
    [switch] $Force
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\TaraWindowsService.Common.ps1"

Assert-TaraAdministrator
$settings = Get-TaraInstallSettings
if (-not $InstallRoot) { $InstallRoot = $settings.DefaultInstallRoot }
if (-not $RepoRoot) { $RepoRoot = Get-TaraInstallSourceRoot -StartPath $PSScriptRoot }

$serviceName = $settings.ManagementServiceName
$serviceIdentity = "NT SERVICE\$serviceName"
$apiDest = Join-Path $InstallRoot $settings.ManagementFolderName
$projectPath = Join-Path $RepoRoot "src\ControlPlane\$($settings.ManagementFolderName)\$($settings.ManagementFolderName).csproj"

if ((Get-Service -Name $serviceName -ErrorAction SilentlyContinue) -and -not $Force) {
    throw "Service '$serviceName' already exists. Use -Force to repair."
}

New-Item -ItemType Directory -Path $InstallRoot -Force | Out-Null
if (-not $SkipPublish) {
    Publish-TaraProject -ProjectPath $projectPath -OutputPath $apiDest
}
elseif (-not (Test-Path -LiteralPath (Join-Path $apiDest "$($settings.ManagementFolderName).exe"))) {
    throw "Published binary not found at '$apiDest'. Remove -SkipPublish or publish manually."
}

$sandboxRoot = Copy-TaraSandboxSeed -RepoRoot $RepoRoot -InstallRoot $InstallRoot

Grant-TaraServiceDirectoryAccess -Path $apiDest -Identity $serviceIdentity -Rights ReadAndExecute
Grant-TaraServiceDirectoryAccess -Path $sandboxRoot -Identity $serviceIdentity -Rights Modify

$exePath = Join-Path $apiDest "$($settings.ManagementFolderName).exe"
$binPath = "`"$exePath`""

if (-not (Get-Service -Name $serviceName -ErrorAction SilentlyContinue)) {
    sc.exe create $serviceName binPath= $binPath start= auto DisplayName= "$($settings.ManagementDisplayName)" | Out-Null
    sc.exe description $serviceName "TARA control-plane management API." | Out-Null
}
else {
    sc.exe config $serviceName binPath= $binPath start= auto | Out-Null
}

sc.exe config $serviceName obj= $serviceIdentity | Out-Null
sc.exe failure $serviceName reset= 86400 actions= restart/60000/restart/60000/restart/60000 | Out-Null

Set-TaraServiceEnvironment -ServiceName $serviceName -Environment @(
    "TARA_SANDBOX_ROOT=$sandboxRoot"
    'DOTNET_ENVIRONMENT=Production'
    'ASPNETCORE_ENVIRONMENT=Production'
)

Start-Service -Name $serviceName
Write-Host "[OK] $serviceName installed. Configure SQL connection string in $sandboxRoot\$($settings.ManagementFolderName)\appsettings.Production.json before production use."