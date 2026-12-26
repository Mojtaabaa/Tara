#Requires -Version 5.1
<#
.SYNOPSIS
    Enables IIS Application Request Routing (ARR) server proxy for TARA.Console /api -> Management API.
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot\TaraWindowsService.Common.ps1"
Assert-TaraAdministrator
Enable-TaraIisArrProxy