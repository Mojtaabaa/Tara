#Requires -Version 5.1
<#
.SYNOPSIS
    TARA Link L1.2 constant-arrival-rate load test (open-loop, target RPS; not concurrency-based).
    Runs real Management API + real Proxy Host process(es) + destination server, with warmup, steady
    state and cooldown phases. Supports link redirect, YARP baseline/with-link, mixed traffic,
    analytics on/off, 1 or 2 proxy processes, and publish-during-load.
#>
param(
    [switch] $SkipBuild,
    [int] $TargetRps = 100,
    [int] $WarmupSeconds = 10,
    [int] $SteadySeconds = 30,
    [int] $CooldownSeconds = 5,
    [int] $TimeoutMs = 5000,
    [ValidateSet('link', 'yarp-baseline', 'yarp-with-link', 'mixed')]
    [string] $Scenario = 'link',
    [switch] $Analytics,
    [switch] $PublishDuringLoad,
    [int] $ProxyCount = 1,
    [int] $ApiPort = 5496,
    [int] $ProxyPortA = 5481,
    [int] $ProxyPortB = 5482,
    [int] $DestPort = 5499,
    [double] $MaxErrorRatePercent = 1,
    [double] $MaxDroppedPercent = 1,
    [string] $Label = ''
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$Artifacts = Join-Path $Root 'artifacts\TARA-Link-Load'
$TempRoot = Join-Path $env:TEMP ("tara-link-rate-" + [guid]::NewGuid().ToString('N'))
$EnvId = '11111111-1111-1111-1111-111111111101'
$LinkHost = 'go.load.test'
$LinkSlug = 'load'
$YarpHost = 'app.load.test'
$LinkDestination = 'http://dest.load.test:5299/landing?course=load'
$IngestKey = 'rate-test-only-ingest-key'
$Node = 'C:\Program Files\nodejs\node.exe'
if (-not (Test-Path $Node)) { $Node = (Get-Command node.exe).Source }
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$script:Processes = @()
$script:ProxyProcesses = @()

New-Item -ItemType Directory -Path $Artifacts -Force | Out-Null
New-Item -ItemType Directory -Path $TempRoot -Force | Out-Null

function Write-Utf8([string]$Path, [string]$Text) { [System.IO.File]::WriteAllText($Path, $Text, $Utf8NoBom) }
function Read-Json([string]$Path) { return (Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json) }

function Start-IsolatedProcess {
    param([string]$FilePath, [string[]]$Arguments, [string]$WorkingDirectory, [hashtable]$Environment, [string]$LogName)
    foreach ($key in $Environment.Keys) { Set-Item -Path "Env:$key" -Value $Environment[$key] }
    try {
        $out = Join-Path $Artifacts ($LogName + '.log')
        $err = Join-Path $Artifacts ($LogName + '.err.log')
        $proc = Start-Process -FilePath $FilePath -ArgumentList $Arguments -WorkingDirectory $WorkingDirectory -PassThru -WindowStyle Hidden -RedirectStandardOutput $out -RedirectStandardError $err
    }
    finally {
        foreach ($key in $Environment.Keys) { Remove-Item -Path "Env:$key" -ErrorAction SilentlyContinue }
    }
    $script:Processes += $proc
    return $proc
}

function Wait-Http {
    param([string]$Url, [int]$TimeoutSeconds = 60)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        try {
            $r = Invoke-WebRequest -Uri $Url -UseBasicParsing -TimeoutSec 3
            if ($r.StatusCode -eq 200) { return $true }
        }
        catch { }
        Start-Sleep -Milliseconds 400
    }
    return $false
}

$BodyFile = Join-Path $TempRoot 'body.json'
$RespFile = Join-Path $TempRoot 'response.json'
function Invoke-Api {
    param([string]$Method, [string]$Path, [object]$Body = $null, [string]$Token = $null, [hashtable]$Headers = @{}, [int[]]$Expected = @(200))
    $curlArgs = @('-s', '-o', $RespFile, '-w', '%{http_code}', '-X', $Method)
    if ($Token) { $curlArgs += @('-H', "Authorization: Bearer $Token") }
    foreach ($k in $Headers.Keys) { $curlArgs += @('-H', "$k`: $($Headers[$k])") }
    if ($null -ne $Body) {
        Write-Utf8 $BodyFile ($Body | ConvertTo-Json -Depth 30 -Compress)
        $curlArgs += @('-H', 'Content-Type: application/json', '--data-binary', "@$BodyFile")
    }
    $curlArgs += "http://127.0.0.1:$ApiPort$Path"
    $code = [int](& curl.exe @curlArgs)
    $text = if (Test-Path $RespFile) { Get-Content -LiteralPath $RespFile -Raw -Encoding UTF8 } else { '' }
    if ($Expected -notcontains $code) { throw "$Method $Path expected $($Expected -join '/') but got $code. Body: $text" }
    $parsed = $null
    if ($text) { try { $parsed = $text | ConvertFrom-Json } catch { } }
    return [pscustomobject]@{ Status = $code; Body = $parsed; Raw = $text }
}

function Get-HttpProbe {
    param([int]$Port, [string]$HostName, [string]$Path, [int]$ExpectedStatus)
    $hdr = Join-Path $TempRoot ("hdr-" + [guid]::NewGuid().ToString('N') + ".txt")
    try {
        $code = [int](& curl.exe -s -o NUL -D $hdr -w '%{http_code}' -H "Host: $HostName" "http://127.0.0.1:$Port$Path")
        $location = ''
        if (Test-Path $hdr) {
            $line = Select-String -LiteralPath $hdr -Pattern '^Location:' | Select-Object -First 1
            if ($line) { $location = ($line.Line -replace '^Location:\s*', '').Trim() }
        }
        return [pscustomobject]@{ Status = $code; Location = $location; Ok = ($code -eq $ExpectedStatus) }
    }
    finally { Remove-Item -LiteralPath $hdr -Force -ErrorAction SilentlyContinue }
}

function Stop-PortListeners([int[]]$Ports) {
    foreach ($port in $Ports) {
        try {
            Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue |
                Select-Object -ExpandProperty OwningProcess -Unique |
                ForEach-Object { Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue }
        }
        catch { }
    }
}

function Get-ProcessMetrics([object]$Process) {
    if ($null -eq $Process) { return $null }
    try {
        $Process.Refresh()
        return [ordered]@{
            cpuSeconds = [math]::Round($Process.TotalProcessorTime.TotalSeconds, 3)
            workingSetMb = [math]::Round($Process.WorkingSet64 / 1MB, 1)
            privateMemoryMb = [math]::Round($Process.PrivateMemorySize64 / 1MB, 1)
            threads = $Process.Threads.Count
            handles = $Process.HandleCount
        }
    }
    catch { return [ordered]@{ error = $_.Exception.Message } }
}

function Get-PrometheusSnapshot([int]$Port) {
    $metrics = [ordered]@{}
    try {
        $text = (Invoke-WebRequest -Uri "http://127.0.0.1:$Port/metrics" -UseBasicParsing -TimeoutSec 5).Content
        foreach ($line in ($text -split "`n")) {
            $trim = $line.Trim()
            if (-not $trim -or $trim.StartsWith('#')) { continue }
            if ($trim -notmatch '^(?<name>[a-zA-Z_:][a-zA-Z0-9_:]*)(\{[^}]*\})?\s+(?<value>[-+0-9.eE]+)(?:\s+[-+0-9.eE]+)?$') { continue }
            $name = $Matches['name']
            $valueText = $Matches['value']
            if ($name -notmatch '^(aspnetcore_|process_runtime_dotnet_|process_memory_|dotnet_process_|tara_link_|http_server_|kestrel_|process_cpu_|process_runtime_|runtime_|gc_|thread_pool_|dotnet_gc|dotnet_thread)') { continue }
            $value = 0.0
            if ([double]::TryParse($valueText, [System.Globalization.NumberStyles]::Float, [System.Globalization.CultureInfo]::InvariantCulture, [ref]$value)) {
                if ($metrics.Contains($name)) { $metrics[$name] = [math]::Round([double]$metrics[$name] + $value, 4) }
                else { $metrics[$name] = [math]::Round($value, 4) }
            }
        }
        return [pscustomobject]@{
            Ok = $true
            Metrics = $metrics
            LineCount = @($text -split "`r?`n").Count
            Sample = @($text -split "`r?`n" | Where-Object { $_ -and -not $_.StartsWith('#') } | Select-Object -First 12)
        }
    }
    catch { return [pscustomobject]@{ Ok = $false; Error = $_.Exception.Message; Metrics = $metrics } }
}

function Get-NetworkTotals {
    try {
        $stats = Get-NetAdapterStatistics -ErrorAction Stop
        $rx = ($stats | Measure-Object -Property ReceivedBytes -Sum).Sum
        $tx = ($stats | Measure-Object -Property SentBytes -Sum).Sum
        return [ordered]@{ receivedBytes = $rx; sentBytes = $tx; adapterCount = @($stats).Count }
    }
    catch { return [ordered]@{ error = $_.Exception.Message } }
}

function Get-ProxyHealthDetails([int]$Port) {
    try {
        $d = Invoke-RestMethod -Uri "http://127.0.0.1:$Port/health/details" -TimeoutSec 5
        return [ordered]@{
            snapshotVersion = [int]$d.link.snapshotVersion
            snapshotValid = [bool]$d.link.snapshotValid
            analyticsQueueDepth = [long]$d.link.analyticsQueueDepth
            analyticsEventsDropped = [long]$d.link.analyticsEventsDropped
        }
    }
    catch { return [ordered]@{ error = $_.Exception.Message } }
}

try {
    if ($SkipBuild -eq $false) {
        dotnet build (Join-Path $Root 'TARA.slnx') -c Release | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }
    }
    if ($ProxyCount -lt 1 -or $ProxyCount -gt 2) { throw 'ProxyCount must be 1 or 2.' }
    $proxyPorts = if ($ProxyCount -eq 2) { @($ProxyPortA, $ProxyPortB) } else { @($ProxyPortA) }
    Stop-PortListeners (@($ApiPort, $DestPort) + $proxyPorts)
    Start-Sleep -Milliseconds 300

    New-Item -ItemType Directory -Path (Join-Path $TempRoot 'TARA.Management.API') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $TempRoot 'TARA.Proxy.Host\lkg') -Force | Out-Null
    Copy-Item (Join-Path $Root 'sandbox\TARA.Management.API\appsettings*.json') (Join-Path $TempRoot 'TARA.Management.API') -Force
    Copy-Item (Join-Path $Root 'sandbox\TARA.Proxy.Host\appsettings*.json') (Join-Path $TempRoot 'TARA.Proxy.Host') -Force

    $mgmtPath = Join-Path $TempRoot 'TARA.Management.API\appsettings.Development.json'
    $mgmt = Read-Json $mgmtPath
    $mgmt.Tara.Link.Enabled = $true
    $mgmt.Tara.Link.PublicScheme = 'http'
    $mgmt.Tara.Link.Analytics.Enabled = [bool]$Analytics
    if ($Analytics) { $mgmt.Tara.Link.Analytics.IngestApiKey = $IngestKey }
    $mgmt.Tara.Publish.RequireProductionApproval = $false
    Write-Utf8 $mgmtPath ($mgmt | ConvertTo-Json -Depth 30)

    $proxyPath = Join-Path $TempRoot 'TARA.Proxy.Host\appsettings.Development.json'
    $proxy = Read-Json $proxyPath
    $proxy.Tara.Node.Enabled = $false
    $proxy.Tara.Link.ResolverEnabled = ($Scenario -ne 'yarp-baseline')
    $proxy.Tara.Link.Analytics.Enabled = [bool]$Analytics
    if ($Analytics) {
        $proxy.Tara.Link.Analytics.IngestionUrl = "http://127.0.0.1:$ApiPort/api/v1/link-analytics/ingest"
        $proxy.Tara.Link.Analytics.IngestApiKey = $IngestKey
        $proxy.Tara.Link.Analytics.NodeId = 'rate-proxy'
    }
    $proxy.Tara.Link.RateLimit.Enabled = $false
    $proxy.Tara.Intelligence.PollSeconds = 3600
    $proxy.ReverseProxy = @{
        Routes = @{
            'rate-yarp' = @{
                ClusterId = 'rate-destination'
                Match = @{ Hosts = @($YarpHost); Path = '/{**catch-all}' }
                Order = 0
            }
        }
        Clusters = @{
            'rate-destination' = @{
                LoadBalancingPolicy = 'RoundRobin'
                Destinations = @{
                    'destination-1' = @{ Address = "http://127.0.0.1:$DestPort/" }
                }
            }
        }
    }
    Write-Utf8 $proxyPath ($proxy | ConvertTo-Json -Depth 30)

    $destScript = Join-Path $Root 'scripts\e2e-link-destination-server.mjs'
    Start-IsolatedProcess -FilePath $Node -Arguments @($destScript) -WorkingDirectory $Root -LogName 'rate-destination' -Environment @{ E2E_DEST_PORT = "$DestPort" } | Out-Null
    if (-not (Wait-Http -Url "http://127.0.0.1:$DestPort/health" -TimeoutSeconds 20)) { throw 'Destination server did not become healthy.' }

    $mgmtDll = Join-Path $Root 'src\ControlPlane\TARA.Management.API\bin\Release\net10.0\TARA.Management.API.dll'
    $proxyDll = Join-Path $Root 'src\DataPlane\TARA.Proxy.Host\bin\Release\net10.0\TARA.Proxy.Host.dll'
    $dbName = 'tara-link-rate-' + [guid]::NewGuid().ToString('N')

    Start-IsolatedProcess -FilePath 'dotnet' -Arguments @($mgmtDll, '--urls', "http://127.0.0.1:$ApiPort") -WorkingDirectory $Root -LogName 'rate-management-api' -Environment @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        TARA_SANDBOX_ROOT = $TempRoot
        Tara__UseInMemoryDatabase = 'true'
        Tara__InMemoryDatabaseName = $dbName
    } | Out-Null
    if (-not (Wait-Http -Url "http://127.0.0.1:$ApiPort/health/live" -TimeoutSeconds 60)) { throw 'Management API did not become live.' }

    $proxyIndex = 0
    $resolverEnabledText = if ($Scenario -eq 'yarp-baseline') { 'false' } else { 'true' }
    $analyticsEnabledText = if ($Analytics) { 'true' } else { 'false' }
    foreach ($port in $proxyPorts) {
        $proxyIndex++
        $proc = Start-IsolatedProcess -FilePath 'dotnet' -Arguments @($proxyDll, '--urls', "http://127.0.0.1:$port") -WorkingDirectory $Root -LogName "rate-proxy-host-$proxyIndex" -Environment @{
            ASPNETCORE_ENVIRONMENT = 'Development'
            TARA_SANDBOX_ROOT = $TempRoot
            Tara__Node__Enabled = 'false'
            Tara__Link__ResolverEnabled = $resolverEnabledText
            Tara__Link__Analytics__Enabled = $analyticsEnabledText
            Tara__Link__RateLimit__Enabled = 'false'
            Tara__Intelligence__PollSeconds = '3600'
        }
        $script:ProxyProcesses += $proc
        if (-not (Wait-Http -Url "http://127.0.0.1:$port/health/live" -TimeoutSeconds 60)) { throw "Proxy Host on port $port did not become live." }
    }

    $token = $null
    if ($Scenario -ne 'yarp-baseline') {
        $login = Invoke-Api -Method 'POST' -Path '/api/v1/auth/login' -Body @{ username = 'admin@tara.local'; password = 'Admin123!' }
        $token = $login.Body.accessToken
        $domain = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/link-domains" -Token $token -Expected @(201) -Body @{ host = $LinkHost; verificationMethod = 'DnsTxt' }
        $verify = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/link-domains/$($domain.Body.id)/verify" -Token $token -Body @{ method = 'AdminApproval'; evidence = 'Rate lab' }
        if ($verify.Body.verificationStatus -ne 'Verified') { throw 'Domain verification failed for rate lab.' }
        Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/links" -Token $token -Expected @(201) -Headers @{ 'Idempotency-Key' = "rate-$dbName" } -Body @{
            title = 'Rate Test Link'
            domainId = $domain.Body.id
            slug = $LinkSlug
            destinationUrl = $LinkDestination
        } | Out-Null
        $publish = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/publish/snapshot" -Token $token
        $version = $publish.Body.version

        $deadline = (Get-Date).AddSeconds(20)
        $ready = $false
        while ((Get-Date) -lt $deadline) {
            try {
                $probe = Get-HttpProbe -Port $proxyPorts[0] -HostName $LinkHost -Path "/$LinkSlug" -ExpectedStatus 302
                if ($probe.Ok -and $probe.Location -like '*course=load*') { $ready = $true; break }
            }
            catch { }
            Start-Sleep -Milliseconds 300
        }
        if (-not $ready) { throw 'Link resolver did not become ready before rate test.' }
    }

    if ($Scenario -in @('yarp-baseline', 'yarp-with-link', 'mixed')) {
        foreach ($port in $proxyPorts) {
            $deadline = (Get-Date).AddSeconds(20)
            $ready = $false
            while ((Get-Date) -lt $deadline) {
                try {
                    $probe = Get-HttpProbe -Port $port -HostName $YarpHost -Path '/app' -ExpectedStatus 200
                    if ($probe.Ok) { $ready = $true; break }
                }
                catch { }
                Start-Sleep -Milliseconds 300
            }
            if (-not $ready) { throw "YARP route did not become ready on port $port." }
        }
    }

    $targets = @()
    foreach ($port in $proxyPorts) {
        if ($Scenario -in @('link', 'mixed')) {
            $targets += [ordered]@{ url = "http://127.0.0.1:$port/$LinkSlug"; host = $LinkHost; expectStatus = 302; expectLocation = 'course=load'; weight = 1 }
        }
        if ($Scenario -in @('yarp-baseline', 'yarp-with-link', 'mixed')) {
            $targets += [ordered]@{ url = "http://127.0.0.1:$port/app"; host = $YarpHost; expectStatus = 200; weight = 1 }
        }
    }

    $proxyMetricsBefore = @()
    $promBefore = @()
    $analyticsBefore = @()
    for ($i = 0; $i -lt $proxyPorts.Count; $i++) {
        $port = $proxyPorts[$i]
        $proxyMetricsBefore += [ordered]@{ port = $port; process = Get-ProcessMetrics -Process $script:ProxyProcesses[$i] }
        $promBefore += Get-PrometheusSnapshot -Port $port
        $analyticsBefore += [ordered]@{ port = $port; details = Get-ProxyHealthDetails -Port $port }
    }
    $mgmtMetricsBefore = Get-ProcessMetrics $script:Processes[1]
    $networkBefore = Get-NetworkTotals

    $suffix = ($(if ($Analytics) { '-analytics-on' } else { '-analytics-off' })) + $(if ($PublishDuringLoad) { '-publish' } else { '' })
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $outPath = Join-Path $Artifacts ("rate-$Scenario-$($TargetRps)rps-$($ProxyCount)node$suffix-$stamp.json")
    $env:LOAD_TARGET_RPS = "$TargetRps"
    $env:LOAD_WARMUP_SECONDS = "$WarmupSeconds"
    $env:LOAD_STEADY_SECONDS = "$SteadySeconds"
    $env:LOAD_COOLDOWN_SECONDS = "$CooldownSeconds"
    $env:LOAD_TIMEOUT_MS = "$TimeoutMs"
    $env:LOAD_SCENARIO = $Scenario
    $env:LOAD_TARGETS_JSON = ($targets | ConvertTo-Json -Depth 8 -Compress)
    $env:LOAD_MAX_ERROR_RATE_PERCENT = "$MaxErrorRatePercent"
    $env:LOAD_MAX_DROPPED_PERCENT = "$MaxDroppedPercent"
    if ($PublishDuringLoad -and $token) {
        $env:LOAD_PUBLISH_URL = "http://127.0.0.1:$ApiPort/api/v1/environments/$EnvId/publish/snapshot"
        $env:LOAD_PUBLISH_TOKEN = $token
        $env:LOAD_PUBLISH_AT_SECONDS = "$($WarmupSeconds + [math]::Floor($SteadySeconds / 2))"
    }
    else {
        Remove-Item Env:\LOAD_PUBLISH_URL, Env:\LOAD_PUBLISH_TOKEN, Env:\LOAD_PUBLISH_AT_SECONDS -ErrorAction SilentlyContinue
    }

    & $Node (Join-Path $PSScriptRoot 'link-constant-rate-client.mjs') $outPath
    $clientExit = $LASTEXITCODE
    Remove-Item Env:\LOAD_TARGET_RPS, Env:\LOAD_WARMUP_SECONDS, Env:\LOAD_STEADY_SECONDS, Env:\LOAD_COOLDOWN_SECONDS, Env:\LOAD_TIMEOUT_MS, Env:\LOAD_SCENARIO, Env:\LOAD_TARGETS_JSON, Env:\LOAD_MAX_ERROR_RATE_PERCENT, Env:\LOAD_MAX_DROPPED_PERCENT, Env:\LOAD_PUBLISH_URL, Env:\LOAD_PUBLISH_TOKEN, Env:\LOAD_PUBLISH_AT_SECONDS -ErrorAction SilentlyContinue

    $analyticsImmediate = @()
    foreach ($port in $proxyPorts) {
        $analyticsImmediate += [ordered]@{ port = $port; details = Get-ProxyHealthDetails -Port $port }
    }
    # Allow the analytics dispatcher (default flush interval 1 s) to drain queued events before the settled snapshot.
    Start-Sleep -Milliseconds 1500

    $proxyMetricsAfter = @()
    $promAfter = @()
    $analyticsAfter = @()
    for ($i = 0; $i -lt $proxyPorts.Count; $i++) {
        $port = $proxyPorts[$i]
        $proxyMetricsAfter += [ordered]@{ port = $port; process = Get-ProcessMetrics -Process $script:ProxyProcesses[$i] }
        $promAfter += Get-PrometheusSnapshot -Port $port
        $analyticsAfter += [ordered]@{ port = $port; details = Get-ProxyHealthDetails -Port $port }
    }
    $mgmtMetricsAfter = Get-ProcessMetrics $script:Processes[1]
    $networkAfter = Get-NetworkTotals

    $result = Read-Json $outPath
    $result | Add-Member -NotePropertyName label -NotePropertyValue $Label -Force
    $result | Add-Member -NotePropertyName environment -NotePropertyValue ([ordered]@{
        mode = 'local-loopback'
        transport = 'http'
        proxyCount = $ProxyCount
        proxyPorts = $proxyPorts
        analyticsEnabled = [bool]$Analytics
        publishDuringLoad = [bool]$PublishDuringLoad
    }) -Force
    $result | Add-Member -NotePropertyName processMetrics -NotePropertyValue ([ordered]@{
        proxyBefore = $proxyMetricsBefore
        proxyAfter = $proxyMetricsAfter
        managementBefore = $mgmtMetricsBefore
        managementAfter = $mgmtMetricsAfter
    }) -Force
    $result | Add-Member -NotePropertyName prometheus -NotePropertyValue ([ordered]@{
        before = $promBefore
        after = $promAfter
    }) -Force
    $result | Add-Member -NotePropertyName network -NotePropertyValue ([ordered]@{
        before = $networkBefore
        after = $networkAfter
    }) -Force
    $result | Add-Member -NotePropertyName analyticsHealth -NotePropertyValue ([ordered]@{
        before = $analyticsBefore
        immediateAfterLoad = $analyticsImmediate
        settledAfterDrain = $analyticsAfter
    }) -Force
    Write-Utf8 $outPath ($result | ConvertTo-Json -Depth 30)
    Write-Host "[PASS] rate result: $outPath"
    if ($clientExit -ne 0) { throw "Constant-rate client reported failures (exit $clientExit)." }
}
finally {
    foreach ($proc in $script:Processes) { try { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue } catch { } }
    $portsToStop = @($ApiPort, $DestPort, $ProxyPortA, $ProxyPortB)
    Stop-PortListeners $portsToStop
    Start-Sleep -Milliseconds 500
    Remove-Item -LiteralPath $TempRoot -Recurse -Force -ErrorAction SilentlyContinue
}
