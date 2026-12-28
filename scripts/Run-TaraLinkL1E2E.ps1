#Requires -Version 5.1
<#
.SYNOPSIS
    TARA Link L1.1 - real browser E2E run (Playwright + Chrome channel, Management API + Proxy + Console + destination server).
#>
param(
    [switch] $SkipBuild,
    [int] $ConsolePort = 5173,
    [int] $ApiPort = 5116,
    [int] $ProxyPort = 80,
    [int] $DestPort = 5099,
    [string] $Spec = ''
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$ConsoleDir = Join-Path $Root 'src\TARA.Console'
$Artifacts = Join-Path $Root 'artifacts\TARA-Link-E2E'
$TempRoot = Join-Path $env:TEMP ("tara-link-e2e-" + [guid]::NewGuid().ToString('N'))
$Node = 'C:\Program Files\nodejs\node.exe'
$Npx = 'C:\Program Files\nodejs\npx.cmd'
if (-not (Test-Path $Node)) { $Node = (Get-Command node.exe).Source }
if (-not (Test-Path $Npx)) { $Npx = (Get-Command npx.cmd).Source }

New-Item -ItemType Directory -Path $Artifacts -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $TempRoot 'TARA.Management.API') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $TempRoot 'TARA.Proxy.Host\lkg') -Force | Out-Null

Copy-Item (Join-Path $Root 'sandbox\TARA.Management.API\appsettings*.json') (Join-Path $TempRoot 'TARA.Management.API') -Force
Copy-Item (Join-Path $Root 'sandbox\TARA.Proxy.Host\appsettings*.json') (Join-Path $TempRoot 'TARA.Proxy.Host') -Force

# Isolated sandbox configuration (never modifies repository sandbox).
$mgmtPath = Join-Path $TempRoot 'TARA.Management.API\appsettings.Development.json'
$mgmt = Get-Content $mgmtPath -Raw -Encoding UTF8 | ConvertFrom-Json
$mgmt.Tara.Link.Enabled = $true
$mgmt.Tara.Link.PublicScheme = 'http'
$mgmt.Tara.Link.Analytics.Enabled = $true
$mgmt.Tara.Link.Analytics.IngestApiKey = 'e2e-ingest-key'
$mgmt.Tara.Publish.RequireProductionApproval = $false
$mgmt.Tara.Analytics.ProxyBaseUri = "http://127.0.0.1:$ProxyPort"
if ($mgmt.Tara.Link.PSObject.Properties.Name -contains 'Routing') {
    $mgmt.Tara.Link.Routing.Enabled = $true
    $mgmt.Tara.Link.Routing.ExperimentsEnabled = $true
}
if ($mgmt.Tara.Link.PSObject.Properties.Name -contains 'Health') {
    $mgmt.Tara.Link.Health.Enabled = $true
    $mgmt.Tara.Link.Health.ProbeWorkerEnabled = $false
}
if ($mgmt.Tara.Link.PSObject.Properties.Name -contains 'Enterprise') {
    $mgmt.Tara.Link.Enterprise.Enabled = $true
    $mgmt.Tara.Link.Enterprise.PoliciesEnabled = $true
    $mgmt.Tara.Link.Enterprise.ApplicationsEnabled = $true
    $mgmt.Tara.Link.Enterprise.ApiConsumersEnabled = $true
    $mgmt.Tara.Link.Enterprise.WebhooksEnabled = $true
    $mgmt.Tara.Link.Enterprise.CampaignsEnabled = $true
    $mgmt.Tara.Link.Enterprise.ConversionsEnabled = $true
    $mgmt.Tara.Link.Enterprise.NotificationsEnabled = $true
    $mgmt.Tara.Link.Enterprise.ScheduledReportsEnabled = $true
    $mgmt.Tara.Link.Enterprise.DashboardEnabled = $true
    $mgmt.Tara.Link.Enterprise.AutomationEnabled = $true
}
if ($mgmt.Tara.Link.PSObject.Properties.Name -contains 'Webhooks') {
    $mgmt.Tara.Link.Webhooks.AllowPrivateNetworks = $true
    $mgmt.Tara.Link.Webhooks.WorkerIntervalSeconds = 1
}
if ($mgmt.Tara.Link.PSObject.Properties.Name -contains 'Notifications') {
    $mgmt.Tara.Link.Notifications.WorkerIntervalSeconds = 1
}
if ($mgmt.Tara.Link.PSObject.Properties.Name -contains 'ScheduledReports') {
    $mgmt.Tara.Link.ScheduledReports.WorkerIntervalSeconds = 5
}
($mgmt | ConvertTo-Json -Depth 30) | Set-Content $mgmtPath -Encoding UTF8

$proxyPath = Join-Path $TempRoot 'TARA.Proxy.Host\appsettings.Development.json'
$proxy = Get-Content $proxyPath -Raw -Encoding UTF8 | ConvertFrom-Json
$proxy.Tara.Node.Enabled = $false
$proxy.Tara.Link.ResolverEnabled = $true
$proxy.Tara.Link.Analytics.Enabled = $true
$proxy.Tara.Link.Analytics.IngestionUrl = "http://127.0.0.1:$ApiPort/api/v1/link-analytics/ingest"
$proxy.Tara.Link.Analytics.IngestApiKey = 'e2e-ingest-key'
$proxy.Tara.Link.Analytics.NodeId = 'e2e-proxy'
$proxy.Tara.Link.RateLimit.Enabled = $false
if ($proxy.Tara.Link.PSObject.Properties.Name -contains 'Routing') {
    $proxy.Tara.Link.Routing.Enabled = $true
}
($proxy | ConvertTo-Json -Depth 30) | Set-Content $proxyPath -Encoding UTF8

if (-not $SkipBuild) {
    Write-Host 'Building solution and console...'
    dotnet build (Join-Path $Root 'TARA.slnx') -c Release | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }
}

$processes = @()
function Start-IsolatedProcess {
    param(
        [string] $FilePath,
        [string[]] $Arguments,
        [string] $WorkingDirectory,
        [hashtable] $Environment,
        [string] $LogName
    )
    foreach ($key in $Environment.Keys) { Set-Item -Path "Env:$key" -Value $Environment[$key] }
    $stdout = Join-Path $Artifacts ($LogName + '.log')
    $stderr = Join-Path $Artifacts ($LogName + '.err.log')
    $proc = Start-Process -FilePath $FilePath -ArgumentList $Arguments -WorkingDirectory $WorkingDirectory -PassThru -WindowStyle Hidden -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    foreach ($key in $Environment.Keys) { Remove-Item -Path "Env:$key" -ErrorAction SilentlyContinue }
    $script:processes += $proc
    return $proc
}

function Wait-Http {
    param([string] $Url, [int] $TimeoutSeconds = 60)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $response = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 3
            if ($response.StatusCode -eq 200) { return $true }
        }
        catch { }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

try {
    $mgmtDll = Join-Path $Root 'src\ControlPlane\TARA.Management.API\bin\Release\net10.0\TARA.Management.API.dll'
    $proxyDll = Join-Path $Root 'src\DataPlane\TARA.Proxy.Host\bin\Release\net10.0\TARA.Proxy.Host.dll'
    $dbName = 'tara-link-e2e-' + [guid]::NewGuid().ToString('N')

    Start-IsolatedProcess -FilePath 'dotnet' -Arguments @($mgmtDll, '--urls', "http://127.0.0.1:$ApiPort") -WorkingDirectory $Root -LogName 'management-api' -Environment @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        TARA_SANDBOX_ROOT     = $TempRoot
        Tara__UseInMemoryDatabase = 'true'
        Tara__InMemoryDatabaseName = $dbName
    } | Out-Null

    if (-not (Wait-Http -Url "http://127.0.0.1:$ApiPort/health/live" -TimeoutSeconds 60)) {
        throw 'Management API did not become live.'
    }

    Start-IsolatedProcess -FilePath 'dotnet' -Arguments @($proxyDll, '--urls', "http://127.0.0.1:$ProxyPort") -WorkingDirectory $Root -LogName 'proxy-host' -Environment @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        TARA_SANDBOX_ROOT     = $TempRoot
        Tara__Node__Enabled   = 'false'
        Tara__Link__ResolverEnabled = 'true'
        Tara__Link__Analytics__Enabled = 'true'
        Tara__Link__Analytics__IngestionUrl = "http://127.0.0.1:$ApiPort/api/v1/link-analytics/ingest"
        Tara__Link__Analytics__IngestApiKey = 'e2e-ingest-key'
        Tara__Link__Analytics__NodeId = 'e2e-proxy'
        Tara__Link__RateLimit__Enabled = 'false'
        Tara__Intelligence__PollSeconds = '3600'
    } | Out-Null

    if (-not (Wait-Http -Url "http://127.0.0.1:$ProxyPort/health/live" -TimeoutSeconds 60)) {
        throw 'Proxy Host did not become live.'
    }

    $destScript = Join-Path $Root 'scripts\e2e-link-destination-server.mjs'
    Start-IsolatedProcess -FilePath $Node -Arguments @($destScript) -WorkingDirectory $Root -LogName 'destination-server' -Environment @{
        E2E_DEST_PORT = "$DestPort"
    } | Out-Null
    if (-not (Wait-Http -Url "http://127.0.0.1:$DestPort/health" -TimeoutSeconds 20)) {
        throw 'E2E destination server did not become healthy.'
    }

    $vite = Join-Path $ConsoleDir 'node_modules\vite\bin\vite.js'
    Start-IsolatedProcess -FilePath $Node -Arguments @($vite, '--host', '127.0.0.1', '--port', "$ConsolePort", '--strictPort') -WorkingDirectory $ConsoleDir -LogName 'console-vite' -Environment @{} | Out-Null
    if (-not (Wait-Http -Url "http://127.0.0.1:$ConsolePort" -TimeoutSeconds 60)) {
        throw 'Console Vite server did not become ready.'
    }

    $env:PLAYWRIGHT_BASE_URL = "http://127.0.0.1:$ConsolePort"
    $env:TARA_E2E_API = "http://127.0.0.1:$ApiPort"
    $env:E2E_ARTIFACTS = $Artifacts
    $env:E2E_DEST_PORT = "$DestPort"
    Push-Location $ConsoleDir
    try {
        if ([string]::IsNullOrWhiteSpace($Spec)) {
            & $Npx playwright test --config playwright.config.ts
        }
        else {
            & $Npx playwright test --config playwright.config.ts $Spec
        }
        $code = $LASTEXITCODE
    }
    finally {
        Pop-Location
    }
    if ($code -ne 0) { throw "Playwright E2E failed with exit code $code" }
    Write-Host "[PASS] TARA Link L1.1 E2E completed. Artifacts: $Artifacts"
}
finally {
    foreach ($proc in $processes) {
        try { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue } catch { }
    }
    foreach ($port in @($ConsolePort, $ApiPort, $ProxyPort, $DestPort)) {
        try {
            Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue |
                Select-Object -ExpandProperty OwningProcess -Unique |
                ForEach-Object { Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue }
        }
        catch { }
    }
    Start-Sleep -Milliseconds 500
    if (Test-Path $TempRoot) {
        Copy-Item (Join-Path $TempRoot 'TARA.Proxy.Host\lkg\*') (Join-Path $Artifacts 'final-lkg') -Force -ErrorAction SilentlyContinue
        Remove-Item -Recurse -Force $TempRoot -ErrorAction SilentlyContinue
    }
    Remove-Item Env:\PLAYWRIGHT_BASE_URL, Env:\TARA_E2E_API, Env:\E2E_ARTIFACTS -ErrorAction SilentlyContinue
}
