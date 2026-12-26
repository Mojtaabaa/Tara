#Requires -Version 5.1
<#
.SYNOPSIS
    P1-20 pilot gate — runs automated MVP evidence (build, tests, optional smoke).
#>
[CmdletBinding()]
param(
    [switch] $IncludeSmoke,
    [switch] $IncludeP2Smoke,
    [switch] $IncludeP2HaLab,
    [switch] $IncludeP2MtlsSmoke,
    [switch] $IncludeP2ChaosSmoke,
    [switch] $IncludeP2ChaosExtended,
    [switch] $IncludeP2RestoreDrill,
    [switch] $IncludeP3GatewaySmoke,
    [switch] $IncludeP3GatewayJwtSmoke,
    [switch] $IncludeP3IntegrationsSmoke,
    [switch] $IncludeOpenApiSnapshot,
    [switch] $IncludeP8RoutesSmoke,
    [switch] $IncludeP9AnalyticsSmoke,
    [switch] $IncludeP4Smoke,
    [switch] $IncludeP5Smoke,
    [switch] $IncludeP6Smoke,
    [switch] $IncludeP6K6Smoke,
    [switch] $IncludeP10Smoke,
    [switch] $IncludePilotCore,
    [switch] $IncludeFullPilot,
    [switch] $IncludeP2DrainSmoke,
    [switch] $IncludeConsole,
    [string] $ReportPath
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$started = Get-Date
$results = [System.Collections.Generic.List[object]]::new()

function Add-Result {
    param([string] $Step, [bool] $Passed, [string] $Detail = '')
    $results.Add([pscustomobject]@{ Step = $Step; Passed = $Passed; Detail = $Detail })
    $label = if ($Passed) { '[PASS]' } else { '[FAIL]' }
    Write-Host "$label $Step $Detail"
    if (-not $Passed) { $script:GateFailed = $true }
}

$GateFailed = $false

if ($IncludePilotCore) {
    $IncludeConsole = $true
    $IncludeP10Smoke = $true
    $IncludeOpenApiSnapshot = $true
}

if ($IncludeFullPilot) {
    $IncludeSmoke = $true
    $IncludeP2Smoke = $true
    $IncludeP3GatewaySmoke = $true
    $IncludeP3GatewayJwtSmoke = $true
    $IncludeP3IntegrationsSmoke = $true
    $IncludeOpenApiSnapshot = $true
    $IncludeP8RoutesSmoke = $true
    $IncludeP9AnalyticsSmoke = $true
    $IncludeP4Smoke = $true
    $IncludeP5Smoke = $true
    $IncludeP6Smoke = $true
    $IncludeP6K6Smoke = $true
    $IncludeP10Smoke = $true
    $IncludeConsole = $true
}

try {
    Push-Location $Root

    dotnet restore TARA.slnx --locked-mode
    Add-Result -Step 'dotnet restore --locked-mode' -Passed ($LASTEXITCODE -eq 0)
    if ($LASTEXITCODE -ne 0) { throw 'restore failed' }

    dotnet build TARA.slnx -c Release --no-restore
    Add-Result -Step 'dotnet build Release' -Passed ($LASTEXITCODE -eq 0)

    dotnet test TARA.slnx -c Release --no-build --verbosity minimal
    Add-Result -Step 'dotnet test Release' -Passed ($LASTEXITCODE -eq 0)

    if ($IncludeConsole) {
        Push-Location (Join-Path $Root 'src\TARA.Console')
        npm ci
        npm run build
        Add-Result -Step 'console npm ci + build' -Passed ($LASTEXITCODE -eq 0)
        Pop-Location
    }

    if ($IncludeSmoke) {
        & (Join-Path $Root 'scripts\Run-P1RoutingSmoke.ps1')
        Add-Result -Step 'Run-P1RoutingSmoke' -Passed ($LASTEXITCODE -eq 0)
        & (Join-Path $Root 'scripts\Run-P1HealthSmoke.ps1')
        Add-Result -Step 'Run-P1HealthSmoke' -Passed ($LASTEXITCODE -eq 0)
        & (Join-Path $Root 'scripts\Run-P1BalancingSmoke.ps1')
        Add-Result -Step 'Run-P1BalancingSmoke' -Passed ($LASTEXITCODE -eq 0)
        & (Join-Path $Root 'scripts\Run-P1StreamingSmoke.ps1')
        Add-Result -Step 'Run-P1StreamingSmoke' -Passed ($LASTEXITCODE -eq 0)
        & (Join-Path $Root 'scripts\Run-P1SessionAffinitySmoke.ps1')
        Add-Result -Step 'Run-P1SessionAffinitySmoke' -Passed ($LASTEXITCODE -eq 0)
        & (Join-Path $Root 'scripts\Run-P1WebSocketSmoke.ps1')
        Add-Result -Step 'Run-P1WebSocketSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP2Smoke) {
        & (Join-Path $Root 'scripts\Run-P2ResilienceSmoke.ps1')
        Add-Result -Step 'Run-P2ResilienceSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP2HaLab) {
        & (Join-Path $Root 'scripts\Run-P2HaLabSmoke.ps1')
        Add-Result -Step 'Run-P2HaLabSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP2MtlsSmoke) {
        & (Join-Path $Root 'scripts\Run-P2NodeMtlsSmoke.ps1')
        Add-Result -Step 'Run-P2NodeMtlsSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP2DrainSmoke) {
        & (Join-Path $Root 'scripts\Run-P2OpsDrainSmoke.ps1')
        Add-Result -Step 'Run-P2OpsDrainSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP2ChaosSmoke) {
        & (Join-Path $Root 'scripts\Run-P2ChaosSmoke.ps1')
        Add-Result -Step 'Run-P2ChaosSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP2ChaosExtended) {
        & (Join-Path $Root 'scripts\Run-P2ChaosExtendedSmoke.ps1')
        Add-Result -Step 'Run-P2ChaosExtendedSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP2RestoreDrill) {
        & (Join-Path $Root 'scripts\Run-P2RestoreDrillSmoke.ps1')
        Add-Result -Step 'Run-P2RestoreDrillSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP3GatewaySmoke) {
        & (Join-Path $Root 'scripts\Run-P3GatewaySmoke.ps1')
        Add-Result -Step 'Run-P3GatewaySmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP3GatewayJwtSmoke) {
        & (Join-Path $Root 'scripts\Run-P3GatewayJwtSmoke.ps1')
        Add-Result -Step 'Run-P3GatewayJwtSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP3IntegrationsSmoke) {
        & (Join-Path $Root 'scripts\Run-P3IntegrationsStatusSmoke.ps1')
        Add-Result -Step 'Run-P3IntegrationsStatusSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP8RoutesSmoke) {
        & (Join-Path $Root 'scripts\Run-P8RoutesSmoke.ps1')
        Add-Result -Step 'Run-P8RoutesSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP9AnalyticsSmoke) {
        & (Join-Path $Root 'scripts\Run-P9AnalyticsHistorySmoke.ps1')
        Add-Result -Step 'Run-P9AnalyticsHistorySmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeOpenApiSnapshot) {
        & (Join-Path $Root 'scripts\Export-ManagementOpenApi.ps1')
        $openApiFile = Join-Path $Root 'docs\API\management-openapi.v1.json'
        $snapshotOk = (Test-Path -LiteralPath $openApiFile) -and ((Get-Item $openApiFile).Length -gt 100)
        Add-Result -Step 'Export-ManagementOpenApi' -Passed $snapshotOk
        if ($snapshotOk -and (Get-Command git -ErrorAction SilentlyContinue)) {
            Push-Location $Root
            git diff --exit-code -- docs/API/management-openapi.v1.json 2>$null
            $drift = $LASTEXITCODE -ne 0
            Pop-Location
            Add-Result -Step 'OpenAPI snapshot committed' -Passed (-not $drift) -Detail $(if ($drift) { 'run export and commit' } else { '' })
        }
    }

    if ($IncludeP4Smoke) {
        & (Join-Path $Root 'scripts\Run-P4PublishValidateSmoke.ps1')
        Add-Result -Step 'Run-P4PublishValidateSmoke' -Passed ($LASTEXITCODE -eq 0)
        & (Join-Path $Root 'scripts\Run-P4CanaryRollbackSmoke.ps1')
        Add-Result -Step 'Run-P4CanaryRollbackSmoke' -Passed ($LASTEXITCODE -eq 0)
        & (Join-Path $Root 'scripts\Run-P4CanaryPublishSmoke.ps1')
        Add-Result -Step 'Run-P4CanaryPublishSmoke' -Passed ($LASTEXITCODE -eq 0)
        & (Join-Path $Root 'scripts\Run-P4DockerLabSmoke.ps1')
        Add-Result -Step 'Run-P4DockerLabSmoke' -Passed ($LASTEXITCODE -eq 0)
        & (Join-Path $Root 'scripts\Run-P4PublishApprovalSmoke.ps1')
        Add-Result -Step 'Run-P4PublishApprovalSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP5Smoke) {
        & (Join-Path $Root 'scripts\Run-P5IntelligenceSmoke.ps1')
        Add-Result -Step 'Run-P5IntelligenceSmoke' -Passed ($LASTEXITCODE -eq 0)
        & (Join-Path $Root 'scripts\Run-P5AdaptiveProxySmoke.ps1')
        Add-Result -Step 'Run-P5AdaptiveProxySmoke' -Passed ($LASTEXITCODE -eq 0)
        & (Join-Path $Root 'scripts\Run-P5RemedialRepublishSmoke.ps1')
        Add-Result -Step 'Run-P5RemedialRepublishSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP6Smoke) {
        & (Join-Path $Root 'scripts\Run-P6MaintenanceGitOpsSmoke.ps1')
        Add-Result -Step 'Run-P6MaintenanceGitOpsSmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP6K6Smoke) {
        & (Join-Path $Root 'scripts\Run-P6K6CapacitySmoke.ps1')
        Add-Result -Step 'Run-P6K6CapacitySmoke' -Passed ($LASTEXITCODE -eq 0)
    }

    if ($IncludeP10Smoke) {
        & (Join-Path $Root 'scripts\Run-P10VersionsMaintenanceSmoke.ps1')
        Add-Result -Step 'Run-P10VersionsMaintenanceSmoke' -Passed ($LASTEXITCODE -eq 0)
    }
}
catch {
    Add-Result -Step 'gate execution' -Passed $false -Detail $_.Exception.Message
}
finally {
    Pop-Location
}

$duration = (Get-Date) - $started
$summary = [pscustomobject]@{
    Gate       = 'P1-20'
    StartedUtc = $started.ToUniversalTime().ToString('o')
    Duration   = $duration.ToString()
    Overall    = if ($GateFailed) { 'No-Go (automated)' } else { 'Go (automated)' }
    Steps      = $results
}

if (-not $ReportPath) {
    $ReportPath = Join-Path $Root "artifacts\p1-pilot-gate-$(Get-Date -Format 'yyyyMMdd-HHmmss').json"
}

$reportDir = Split-Path $ReportPath -Parent
if (-not (Test-Path -LiteralPath $reportDir)) {
    New-Item -ItemType Directory -Path $reportDir -Force | Out-Null
}

$summary | ConvertTo-Json -Depth 5 | Set-Content -Path $ReportPath -Encoding UTF8
Write-Host "`nReport: $ReportPath"
Write-Host "Overall: $($summary.Overall)"

if ($GateFailed) { exit 1 }
exit 0