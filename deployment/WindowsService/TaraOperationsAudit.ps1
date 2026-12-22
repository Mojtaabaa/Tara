#Requires -Version 5.1
Set-StrictMode -Version Latest

function Get-TaraOperationsAuditDirectory {
    param([string] $InstallRoot = 'C:\inetpub\Tara')
    Join-Path $InstallRoot 'ops-audit'
}

function Write-TaraOperationsAuditEntry {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [string] $Action,
        [Parameter(Mandatory)]
        [string] $Outcome,
        [string] $InstallRoot = 'C:\inetpub\Tara',
        [string] $Actor = "$env:USERDOMAIN\$env:USERNAME",
        [string] $Detail,
        [hashtable] $Data
    )

    $dir = Get-TaraOperationsAuditDirectory -InstallRoot $InstallRoot
    if (-not (Test-Path -LiteralPath $dir)) {
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
    }

    $entry = [ordered]@{
        atUtc  = (Get-Date).ToUniversalTime().ToString('o')
        actor  = $Actor
        action = $Action
        outcome = $Outcome
        host   = $env:COMPUTERNAME
    }
    if ($Detail) { $entry.detail = $Detail }
    if ($Data) { $entry.data = $Data }

    $file = Join-Path $dir ('operations-{0:yyyyMMdd}.jsonl' -f (Get-Date))
    ($entry | ConvertTo-Json -Compress) | Add-Content -LiteralPath $file -Encoding UTF8
    return $file
}