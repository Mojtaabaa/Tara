#Requires -Version 5.1
<#
.SYNOPSIS
    Creates or updates an IIS site for the TARA console (HTTP and/or HTTPS with custom hostname).
.PARAMETER HostName
    Host header for bindings, e.g. tara.contoso.local (recommended for HTTPS/SNI).
.PARAMETER EnableHttps
    Adds or updates an HTTPS binding and attaches the certificate from the machine store.
.PARAMETER SslThumbprint
    Certificate thumbprint (LocalMachine store). Required when -EnableHttps is set.
.PARAMETER UseSni
    Enables Server Name Indication when HostName is set (default: true).
.PARAMETER HttpEnabled
    Create or keep an HTTP binding (default: true). Set -HttpEnabled:`$false with -EnableHttps for HTTPS-only.
#>
[CmdletBinding()]
param(
    [string] $InstallRoot,
    [string] $SiteName,
    [string] $HostName,
    [int] $HttpPort,
    [int] $HttpsPort,
    [switch] $EnableHttps,
    [string] $SslThumbprint,
    [string] $CertificateStore = 'My',
    [switch] $UseSni,
    [bool] $HttpEnabled = $true,
    [string] $PackageRoot,
    [string] $ManagementApiBaseUri = 'http://127.0.0.1:5116'
)

$ErrorActionPreference = 'Stop'

if (-not $PackageRoot) {
    $PackageRoot = $PSScriptRoot
}

$settingsPath = Join-Path $PackageRoot 'deployment\WindowsService\tara.install.settings.psd1'
if (-not (Test-Path -LiteralPath $settingsPath)) {
    $settingsPath = Join-Path (Split-Path $PSScriptRoot -Parent) 'WindowsService\tara.install.settings.psd1'
}
$settings = Import-PowerShellDataFile -Path $settingsPath

if (-not $InstallRoot) { $InstallRoot = $settings.DefaultInstallRoot }
if (-not $SiteName) { $SiteName = $settings.DefaultIisSiteName }
if (-not $PSBoundParameters.ContainsKey('HttpPort')) { $HttpPort = [int]$settings.DefaultIisHttpPort }
if (-not $PSBoundParameters.ContainsKey('HttpsPort')) { $HttpsPort = [int]$settings.DefaultIisHttpsPort }
if (-not $PSBoundParameters.ContainsKey('HostName') -and $settings.DefaultIisHostName) {
    $HostName = $settings.DefaultIisHostName
}

if ($EnableHttps -and [string]::IsNullOrWhiteSpace($SslThumbprint)) {
  if ($settings.DefaultIisSslThumbprint) {
      $SslThumbprint = $settings.DefaultIisSslThumbprint
  }
  else {
      throw 'EnableHttps requires -SslThumbprint (or DefaultIisSslThumbprint in tara.install.settings.psd1).'
  }
}

if (-not $PSBoundParameters.ContainsKey('UseSni')) {
    $UseSni = -not [string]::IsNullOrWhiteSpace($HostName)
}

. (Join-Path (Split-Path $settingsPath -Parent) 'TaraWindowsService.Common.ps1')
Assert-TaraAdministrator

function Convert-TaraCertificateThumbprintToBytes {
    param([Parameter(Mandatory)][string] $Thumbprint)
    $normalized = ($Thumbprint -replace '\s', '').ToUpperInvariant()
    if ($normalized.Length -ne 40) {
        throw "SslThumbprint must be 40 hex characters (got length $($normalized.Length))."
    }

    $bytes = New-Object byte[] 20
    for ($i = 0; $i -lt 20; $i++) {
        $bytes[$i] = [Convert]::ToByte($normalized.Substring($i * 2, 2), 16)
    }

    return $bytes
}

function Test-TaraCertificateInStore {
    param(
        [string] $Thumbprint,
        [string] $StoreName
    )

    $normalized = ($Thumbprint -replace '\s', '').ToUpperInvariant()
    $cert = Get-ChildItem -Path "Cert:\LocalMachine\$StoreName" -ErrorAction SilentlyContinue |
        Where-Object { ($_.Thumbprint -replace '\s', '').ToUpperInvariant() -eq $normalized } |
        Select-Object -First 1

    if (-not $cert) {
        throw "Certificate thumbprint '$normalized' was not found in LocalMachine\$StoreName."
    }

    return $cert
}

function Get-TaraBindingInformation {
    param(
        [int] $Port,
        [string] $HostHeader
    )

    $hostPart = if ([string]::IsNullOrWhiteSpace($HostHeader)) { '' } else { $HostHeader.Trim() }
    return "*:${Port}:$hostPart"
}

function Ensure-TaraWebBinding {
    param(
        [string] $Name,
        [string] $Protocol,
        [int] $Port,
        [string] $HostHeader
    )

    $desired = Get-TaraBindingInformation -Port $Port -HostHeader $HostHeader
    $existing = Get-WebBinding -Name $Name -ErrorAction SilentlyContinue |
        Where-Object { $_.protocol -eq $Protocol -and $_.bindingInformation -eq $desired }

    if ($existing) {
        return
    }

    if ([string]::IsNullOrWhiteSpace($HostHeader)) {
        New-WebBinding -Name $Name -Protocol $Protocol -Port $Port | Out-Null
    }
    else {
        New-WebBinding -Name $Name -Protocol $Protocol -Port $Port -HostHeader $HostHeader.Trim() | Out-Null
    }
}

function Set-TaraHttpsCertificate {
    param(
        [string] $Name,
        [int] $Port,
        [string] $HostHeader,
        [string] $Thumbprint,
        [string] $StoreName,
        [bool] $Sni
    )

    $desired = Get-TaraBindingInformation -Port $Port -HostHeader $HostHeader
    $dllPath = Join-Path $env:windir 'system32\inetsrv\Microsoft.Web.Administration.dll'
    if (-not (Test-Path -LiteralPath $dllPath)) {
        throw "Microsoft.Web.Administration.dll was not found. Install IIS management tools."
    }

    Add-Type -Path $dllPath
    $hashBytes = Convert-TaraCertificateThumbprintToBytes -Thumbprint $Thumbprint
    $manager = New-Object Microsoft.Web.Administration.ServerManager
    $site = $manager.Sites[$Name]
    if ($null -eq $site) {
        throw "IIS site '$Name' was not found."
    }

    $binding = $site.Bindings | Where-Object { $_.Protocol -eq 'https' -and $_.BindingInformation -eq $desired } | Select-Object -First 1
    if ($null -eq $binding) {
        $binding = $site.Bindings.Add($desired, $hashBytes, $StoreName)
        $binding.Protocol = 'https'
    }
    else {
        $binding.CertificateHash = $hashBytes
        $binding.CertificateStoreName = $StoreName
    }

    $sslNone = [Microsoft.Web.Administration.SslFlags]::None
    $sslSni = [Microsoft.Web.Administration.SslFlags]::Sni
    $binding.SslFlags = if ($Sni -and -not [string]::IsNullOrWhiteSpace($HostHeader)) { $sslSni } else { $sslNone }
    $manager.CommitChanges()
}

Import-Module WebAdministration -ErrorAction Stop

$consolePath = Join-Path $InstallRoot 'TARA.Console'
if (-not (Test-Path -LiteralPath $consolePath)) {
    throw "Console files not found at '$consolePath'. Run Install-TaraSite.ps1 first."
}

if ($EnableHttps) {
    Test-TaraCertificateInStore -Thumbprint $SslThumbprint -StoreName $CertificateStore | Out-Null
}

$poolName = "$SiteName-AppPool"
if (-not (Test-Path -LiteralPath "IIS:\AppPools\$poolName")) {
    New-WebAppPool -Name $poolName | Out-Null
    Set-ItemProperty -LiteralPath "IIS:\AppPools\$poolName" -Name managedRuntimeVersion -Value ''
}

$siteExists = $null -ne (Get-Website -Name $SiteName -ErrorAction SilentlyContinue)
if (-not $siteExists) {
    $initialPort = if ($HttpEnabled) { $HttpPort } else { $HttpsPort }
    $initialProtocol = if ($HttpEnabled) { 'http' } else { 'https' }

    if ($initialProtocol -eq 'http') {
        if ([string]::IsNullOrWhiteSpace($HostName)) {
            New-Website -Name $SiteName -Port $initialPort -PhysicalPath $consolePath -ApplicationPool $poolName | Out-Null
        }
        else {
            New-Website -Name $SiteName -Port $initialPort -HostHeader $HostName.Trim() -PhysicalPath $consolePath -ApplicationPool $poolName | Out-Null
        }
    }
    else {
        if ([string]::IsNullOrWhiteSpace($HostName)) {
            New-Website -Name $SiteName -Port $HttpsPort -PhysicalPath $consolePath -ApplicationPool $poolName -Ssl | Out-Null
        }
        else {
            New-Website -Name $SiteName -Port $HttpsPort -HostHeader $HostName.Trim() `
                -PhysicalPath $consolePath -ApplicationPool $poolName -Ssl | Out-Null
        }
    }
}
else {
    Set-ItemProperty -LiteralPath "IIS:\Sites\$SiteName" -Name physicalPath -Value $consolePath
    Set-ItemProperty -LiteralPath "IIS:\Sites\$SiteName" -Name applicationPool -Value $poolName
}

if ($HttpEnabled) {
    Ensure-TaraWebBinding -Name $SiteName -Protocol 'http' -Port $HttpPort -HostHeader $HostName
}

if ($EnableHttps) {
    Ensure-TaraWebBinding -Name $SiteName -Protocol 'https' -Port $HttpsPort -HostHeader $HostName
    Set-TaraHttpsCertificate -Name $SiteName -Port $HttpsPort -HostHeader $HostName `
        -Thumbprint $SslThumbprint -StoreName $CertificateStore -Sni $UseSni
}

Test-TaraIisUrlRewriteModule | Out-Null
if (Test-TaraIisApplicationRequestRouting) {
    Enable-TaraIisArrProxy -Quiet | Out-Null
}
else {
    Write-Warning '[TARA-IIS-ARR-001] Install ARR and run deployment\WindowsService\Enable-TaraIisArrProxy.ps1 or /api may return IIS 502.'
}
Set-TaraConsoleIisWebConfig -ConsolePath $consolePath -ManagementApiBaseUri $ManagementApiBaseUri

$hostLabel = if ([string]::IsNullOrWhiteSpace($HostName)) { '*' } else { $HostName.Trim() }
$urls = @()
if ($HttpEnabled) {
    $urls += "http://${hostLabel}:$HttpPort/"
}
if ($EnableHttps) {
    $urls += "https://${hostLabel}:$HttpsPort/"
}

Write-Host "[OK] IIS site '$SiteName' -> $consolePath"
foreach ($u in $urls) {
    Write-Host "     $u"
}