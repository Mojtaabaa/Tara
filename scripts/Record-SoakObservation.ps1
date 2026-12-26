#Requires -Version 5.1
<#
.SYNOPSIS
    Appends one soak observation row (health, optional console URL) for P1-24h evidence.
.EXAMPLE
    .\scripts\Record-SoakObservation.ps1 -ApiBase http://127.0.0.1:5116 -ConsoleUrl https://tara.viannacloud.ir -Note "T+4h spot check"
#>
[CmdletBinding()]
param(
    [string] $ApiBase = 'http://127.0.0.1:5116',
    [string] $ConsoleUrl,
    [string] $ProxyBase,
    [string] $Note = '',
    [string] $LogPath
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$artifacts = Join-Path $Root 'artifacts'
if (-not (Test-Path $artifacts)) { New-Item -ItemType Directory -Path $artifacts | Out-Null }
if (-not $LogPath) {
    $LogPath = Join-Path $artifacts 'soak-observations.jsonl'
}

function Get-HttpCode([string] $Url) {
    try {
        return [int](curl.exe -s -o NUL -w '%{http_code}' $Url)
    }
    catch { return 0 }
}

$entry = [ordered]@{
    recordedUtc = (Get-Date).ToUniversalTime().ToString('o')
    apiLive     = (Get-HttpCode "$ApiBase/health/live")
    apiReady    = (Get-HttpCode "$ApiBase/health/ready")
    consoleUrl  = $ConsoleUrl
    consoleOk   = if ($ConsoleUrl) { Get-HttpCode $ConsoleUrl } else { $null }
    proxyLive   = if ($ProxyBase) { Get-HttpCode "$ProxyBase/health/live" } else { $null }
    note        = $Note
}
($entry | ConvertTo-Json -Compress) | Add-Content -LiteralPath $LogPath -Encoding UTF8
Write-Host "[PASS] soak observation -> $LogPath"
Write-Host ($entry | ConvertTo-Json)