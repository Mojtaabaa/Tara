#Requires -Version 5.1
<#
.SYNOPSIS
    P2-08 — backup sandbox folder (config + LKG pointers) from install root.
#>
param(
    [string] $InstallRoot = 'C:\inetpub\Tara',
    [string] $OutputZip
)

$ErrorActionPreference = 'Stop'
$sandbox = Join-Path $InstallRoot 'sandbox'
if (-not (Test-Path -LiteralPath $sandbox)) {
    throw "sandbox not found at $sandbox"
}

if (-not $OutputZip) {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $OutputZip = Join-Path $InstallRoot "TARA-sandbox-backup-$stamp.zip"
}

Compress-Archive -Path $sandbox -DestinationPath $OutputZip -Force
Write-Host "Backup written to $OutputZip"