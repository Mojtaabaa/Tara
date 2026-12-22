#Requires -Version 5.1
<#
.SYNOPSIS
    Import enterprise-issued node client certificate (PFX) into Windows store for proxy mTLS.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $PfxPath,
    [Parameter(Mandatory)]
    [SecureString] $Password,
    [ValidateSet('LocalMachine', 'CurrentUser')]
    [string] $StoreLocation = 'LocalMachine',
    [switch] $Exportable
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $PfxPath)) {
    throw "PFX not found: $PfxPath"
}

$flags = [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::PersistKeySet
if ($Exportable) { $flags = $flags -bor [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::Exportable }

if ($StoreLocation -eq 'LocalMachine') {
    $flags = $flags -bor [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::MachineKeySet
}

Import-PfxCertificate -FilePath $PfxPath -CertStoreLocation "Cert:\$StoreLocation\My" -Password $Password -KeyStorageFlags $flags | ForEach-Object {
    Write-Host "Imported certificate thumbprint: $($_.Thumbprint)"
    Write-Host "Register in Console (Nodes -> mTLS) or PUT .../client-certificate with this thumbprint."
}