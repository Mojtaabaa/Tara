#Requires -Version 5.1
<#
.SYNOPSIS
    P2-08 — restore sandbox from a zip produced by Backup-TaraSandbox.ps1 (config + LKG).
#>
param(
    [Parameter(Mandatory)]
    [string] $ZipPath,
    [string] $InstallRoot = 'C:\inetpub\Tara',
    [switch] $WhatIf
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $ZipPath)) {
    throw "Backup zip not found: $ZipPath"
}

$sandbox = Join-Path $InstallRoot 'sandbox'
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$preRestore = Join-Path $InstallRoot "sandbox-pre-restore-$stamp"

if (Test-Path -LiteralPath $sandbox) {
    if ($WhatIf) {
        Write-Host "WhatIf: would move $sandbox -> $preRestore"
    }
    else {
        Move-Item -LiteralPath $sandbox -Destination $preRestore
        Write-Host "Previous sandbox preserved at $preRestore"
    }
}

$temp = Join-Path $env:TEMP "tara-restore-$stamp"
if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Recurse -Force }
New-Item -ItemType Directory -Path $temp -Force | Out-Null
Expand-Archive -LiteralPath $ZipPath -DestinationPath $temp -Force

$expanded = Get-ChildItem -LiteralPath $temp
if ($expanded.Count -eq 1 -and $expanded[0].PSIsContainer -and $expanded[0].Name -eq 'sandbox') {
    $source = $expanded[0].FullName
}
else {
    $source = $temp
}

if ($WhatIf) {
    Write-Host "WhatIf: would copy $source -> $sandbox"
    exit 0
}

New-Item -ItemType Directory -Path $InstallRoot -Force | Out-Null
if (Test-Path -LiteralPath $sandbox) {
    Remove-Item -LiteralPath $sandbox -Recurse -Force
}
New-Item -ItemType Directory -Path $sandbox -Force | Out-Null
Copy-Item -Path (Join-Path $source '*') -Destination $sandbox -Recurse -Force
Write-Host "Sandbox restored under $sandbox from $ZipPath"