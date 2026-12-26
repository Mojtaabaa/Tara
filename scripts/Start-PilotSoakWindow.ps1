#Requires -Version 5.1
param(
    [string] $ConsoleUrl = 'https://tara.viannacloud.ir',
    [string] $ApiBase = 'https://tara.viannacloud.ir/api/v1',
    [string] $InstallRoot
)

$Root = Split-Path $PSScriptRoot -Parent
$start = (Get-Date).ToUniversalTime()
$metaPath = Join-Path $Root 'artifacts\soak-window.json'

$meta = [ordered]@{
    startedUtc = $start.ToString('o')
    endsUtc    = $start.AddHours(24).ToString('o')
    consoleUrl = $ConsoleUrl
    apiBase    = $ApiBase
    installRoot = $InstallRoot
    nextChecks = @(
        @{ at = $start.AddHours(4).ToString('o'); action = 'Run-SoakSpotCheck + Record-SoakObservation' },
        @{ at = $start.AddHours(8).ToString('o'); action = 'Run-SoakSpotCheck + Record-SoakObservation' },
        @{ at = $start.AddHours(12).ToString('o'); action = 'Run-SoakSpotCheck + Record-SoakObservation' },
        @{ at = $start.AddHours(16).ToString('o'); action = 'Run-SoakSpotCheck + Record-SoakObservation' },
        @{ at = $start.AddHours(20).ToString('o'); action = 'Run-SoakSpotCheck + Record-SoakObservation' },
        @{ at = $start.AddHours(24).ToString('o'); action = 'Collect-PilotSignOffEvidence -RunSoakSpotCheck' }
    )
}
$meta | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $metaPath -Encoding UTF8

& (Join-Path $PSScriptRoot 'Record-SoakObservation.ps1') -ApiBase ($ApiBase -replace '/api/v1$', '') `
    -ConsoleUrl $ConsoleUrl -Note "Soak T+0 started UTC $($start.ToString('o'))"

Write-Host "Soak window metadata: $metaPath"
Write-Host "Ends UTC: $($meta.endsUtc)"