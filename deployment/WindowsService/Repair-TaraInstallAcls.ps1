#Requires -Version 5.1
<#
.SYNOPSIS
    Fixes sandbox/binary ACLs after an install that removed Administrator inheritance.
.EXAMPLE
    .\Repair-TaraInstallAcls.ps1 -InstallRoot C:\inetpub\Tara
#>
[CmdletBinding()]
param(
    [string] $InstallRoot
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\TaraWindowsService.Common.ps1"
if (-not $InstallRoot) {
    $InstallRoot = (Get-TaraInstallSettings).DefaultInstallRoot
}

Repair-TaraLockedInstallDirectories -InstallRoot $InstallRoot