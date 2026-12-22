#Requires -Version 5.1
<#
.SYNOPSIS
    Creates a self-signed node client certificate (dev lab) and prints sandbox binding snippet.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [Guid] $NodeId,
    [string] $RepoRoot,
    [string] $OutputDirectory
)

$ErrorActionPreference = 'Stop'
if (-not $RepoRoot) {
    $RepoRoot = Split-Path $PSScriptRoot -Parent
}

if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $RepoRoot 'sandbox\certs'
}

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$friendlyName = "TARA Node $NodeId (dev)"
Get-ChildItem Cert:\CurrentUser\My |
    Where-Object { $_.FriendlyName -eq $friendlyName } |
    ForEach-Object { Remove-Item -LiteralPath $_.PSPath -Force }

$dns = "tara-node-$NodeId"
$cert = New-SelfSignedCertificate `
    -Subject "CN=$dns" `
    -KeyUsage DigitalSignature, KeyEncipherment `
    -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.2') `
    -CertStoreLocation 'Cert:\CurrentUser\My' `
    -FriendlyName $friendlyName `
    -NotAfter (Get-Date).AddYears(2)

$pfxPath = Join-Path $OutputDirectory "node-$NodeId.pfx"
$metaPath = Join-Path $OutputDirectory "node-$NodeId.meta.json"
$password = ConvertTo-SecureString -String 'tara-dev-node-cert' -Force -AsPlainText
Export-PfxCertificate -Cert $cert -FilePath $pfxPath -Password $password | Out-Null
@{
    nodeId = $NodeId.ToString('D')
    thumbprint = $cert.Thumbprint
    pfxPath = $pfxPath
    password = 'tara-dev-node-cert'
} | ConvertTo-Json | Set-Content -LiteralPath $metaPath -Encoding UTF8

Write-Host @"

Dev node certificate created:
  PFX:        $pfxPath
  Password:   tara-dev-node-cert
  Thumbprint: $($cert.Thumbprint)

Add to sandbox TARA.Management.API appsettings.Development.json:

  `"Tara`": {
    `"NodeMtls`": {
      `"Enabled`": true,
      `"Bindings`": [
        { `"NodeId`": `"$NodeId`", `"Thumbprint`": `"$($cert.Thumbprint)`" }
      ]
    }
  }

Proxy Tara:Node (example):

  `"UseMutualTls`": true,
  `"ClientCertificatePath`": `"$pfxPath`",
  `"ClientCertificatePassword`": `"tara-dev-node-cert`",
  `"DangerousSkipServerCertificateValidation`": true,
  `"ManagementApiBaseUri`": `"https://127.0.0.1:5117`"

Use HTTPS Kestrel endpoint on Management API (see P2-node-mtls.md).

"@