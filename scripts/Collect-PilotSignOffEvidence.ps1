#Requires -Version 5.1
<#
.SYNOPSIS
    Builds a pilot sign-off evidence bundle (gate JSON + checklist + optional GitHub CI status).
.EXAMPLE
    .\scripts\Collect-PilotSignOffEvidence.ps1 -RunFullGate
.EXAMPLE
    .\scripts\Collect-PilotSignOffEvidence.ps1 -GateReportPath artifacts\p1-pilot-gate-20261222.json
#>
[CmdletBinding()]
param(
    [switch] $RunFullGate,
    [string] $GateReportPath,
    [switch] $IncludeK6,
    [string] $OutputDir,
    [string] $DeployedSiteUrl,
    [string] $DeployedPackageVersion,
    [string] $SoakLogPath,
    [switch] $RunSoakSpotCheck,
    [string] $ApiBase = 'http://127.0.0.1:5116/api/v1'
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$artifacts = if ($OutputDir) { $OutputDir } else { Join-Path $Root 'artifacts' }
if (-not (Test-Path -LiteralPath $artifacts)) {
    New-Item -ItemType Directory -Path $artifacts -Force | Out-Null
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
if ($RunFullGate) {
    $GateReportPath = Join-Path $artifacts "p1-pilot-gate-$stamp.json"
    & (Join-Path $Root 'scripts\Run-P1PilotGate.ps1') -IncludeFullPilot -ReportPath $GateReportPath
    if ($LASTEXITCODE -ne 0) { Write-Warning 'Pilot gate reported failures; bundle will still be written.' }
}

if (-not $GateReportPath) {
    $latest = Get-ChildItem -Path $artifacts -Filter 'p1-pilot-gate-*.json' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $latest) {
        throw 'No gate report found. Pass -GateReportPath or -RunFullGate.'
    }
    $GateReportPath = $latest.FullName
}

$gate = Get-Content -LiteralPath $GateReportPath -Raw | ConvertFrom-Json
$gatePassed = ($gate.Overall -like 'Go*')

$soakSpot = $null
if ($RunSoakSpotCheck) {
    $spotArgs = @{
        ApiBase = $ApiBase
    }
    if ($DeployedSiteUrl) { $spotArgs['ConsoleUrl'] = $DeployedSiteUrl }
    & (Join-Path $Root 'scripts\Run-SoakSpotCheck.ps1') @spotArgs
    $soakSpot = @{ ranUtc = (Get-Date).ToUniversalTime().ToString('o'); passed = ($LASTEXITCODE -eq 0) }
}

if (-not $SoakLogPath) {
    $defaultSoak = Join-Path $artifacts 'soak-observations.jsonl'
    if (Test-Path -LiteralPath $defaultSoak) { $SoakLogPath = $defaultSoak }
}

$ci = [ordered]@{
    checked = $false
    conclusion = 'unknown'
    url = $null
}
if (Get-Command gh -ErrorAction SilentlyContinue) {
    try {
        $run = gh run list --workflow CI --branch main --limit 1 --json conclusion,url,status 2>$null | ConvertFrom-Json
        if ($run) {
            $ci.checked = $true
            $ci.conclusion = $run[0].conclusion
            $ci.status = $run[0].status
            $ci.url = $run[0].url
        }
    }
    catch {
        $ci.error = $_.Exception.Message
    }
}

$k6Summary = $null
if ($IncludeK6) {
    & (Join-Path $Root 'scripts\Run-P6K6CapacitySmoke.ps1')
    $k6File = Get-ChildItem -Path $artifacts -Filter 'k6-pilot-*.json' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if ($k6File) { $k6Summary = Get-Content $k6File.FullName -Raw | ConvertFrom-Json }
}

$automated = @(
    [ordered]@{ id = 'pilot-gate'; passed = $gatePassed; evidence = $GateReportPath }
    [ordered]@{ id = 'ci-main'; passed = ($ci.conclusion -eq 'success'); evidence = $ci.url }
)

$manualRemaining = @(
    'Install proxy Windows Service on Server 2022 (P1-18)',
    '24h soak window complete per P1-24h-soak-runsheet.md (use Record-SoakObservation.ps1 every 4h)',
    'Role sign-off rows in P1-20-signoff-checklist.md'
)
$bundle = [ordered]@{
    schema = 'tara.pilot-signoff.v1'
    generatedUtc = (Get-Date).ToUniversalTime().ToString('o')
    repositoryRoot = $Root
    automatedOverall = if ($gatePassed -and ($ci.conclusion -eq 'success' -or -not $ci.checked)) { 'Go' } else { 'Review' }
    gate = $gate
    gateReportPath = (Resolve-Path $GateReportPath).Path
    ci = $ci
    k6 = $k6Summary
    deployment = @{
        siteUrl = $DeployedSiteUrl
        packageVersion = $DeployedPackageVersion
        soakLogPath = $(if ($SoakLogPath -and (Test-Path -LiteralPath $SoakLogPath)) { (Resolve-Path $SoakLogPath).Path } else { $null })
        soakSpotCheck = $soakSpot
    }
    automatedChecks = $automated
    manualItemsRemaining = $manualRemaining
}

$bundlePath = Join-Path $artifacts "pilot-signoff-bundle-$stamp.json"
$bundle | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $bundlePath -Encoding UTF8

$mdPath = Join-Path $artifacts "pilot-signoff-checklist-$stamp.md"
@"
# Pilot sign-off evidence (generated)

- **UTC:** $($bundle.generatedUtc)
- **Gate report:** $($bundle.gateReportPath)
- **Automated overall:** $($bundle.automatedOverall)
- **Gate:** $($gate.Overall)
- **CI (main):** $($ci.conclusion) $(if ($ci.url) { "[$($ci.url)]" })

## Automated checks

| ID | Pass | Evidence |
| --- | --- | --- |
| pilot-gate | $(if ($gatePassed) { 'Yes' } else { 'No' }) | $($bundle.gateReportPath) |
| ci-main | $(if ($ci.conclusion -eq 'success') { 'Yes' } else { 'No / skipped' }) | $($ci.url) |

## Manual (still required)

$(($manualRemaining | ForEach-Object { "- $_" }) -join "`n")

## Role sign-off

| Role | Name | Date | Decision |
| --- | --- | --- | --- |
| Product Owner | | | Go / No-Go / Waiver |
| Architect | | | Go / No-Go / Waiver |
| Security | | | Go / No-Go / Waiver |
| QA | | | Go / No-Go / Waiver |
"@ | Set-Content -LiteralPath $mdPath -Encoding UTF8

Write-Host "Bundle: $bundlePath"
Write-Host "Checklist: $mdPath"
Write-Host "Automated overall: $($bundle.automatedOverall)"

if (-not $gatePassed) { exit 1 }
exit 0