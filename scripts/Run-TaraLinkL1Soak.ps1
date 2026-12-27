#Requires -Version 5.1
<#
.SYNOPSIS
    TARA Link L1.1 soak window runner. Default runs for 24 hours with periodic real probes against a
    live Management API + Proxy Host pair and writes observations JSONL.
    Use -Minutes only to validate the harness; a short validation run is NOT a 24h soak result.
#>
param(
    [switch] $SkipBuild,
    [double] $Hours = 24,
    [double] $Minutes = 0,
    [int] $SampleSeconds = 60,
    [int] $ApiPort = 5396,
    [int] $ProxyPort = 5381
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$Artifacts = Join-Path $Root 'artifacts\TARA-Link-Soak'
$TempRoot = Join-Path $env:TEMP ("tara-link-soak-" + [guid]::NewGuid().ToString('N'))
$EnvId = '11111111-1111-1111-1111-111111111101'
$HostName = 'go.soak.test'
$Slug = 'soak'
$Destination = 'http://dest.soak.test:5299/landing?course=soak'
$DurationSeconds = if ($Minutes -gt 0) { [int]($Minutes * 60) } else { [int]($Hours * 3600) }
$ValidationOnly = $Minutes -gt 0
$script:Processes = @()

New-Item -ItemType Directory -Path $Artifacts -Force | Out-Null
New-Item -ItemType Directory -Path $TempRoot -Force | Out-Null
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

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
        [System.IO.File]::WriteAllText($BodyFile, ($Body | ConvertTo-Json -Depth 30 -Compress), $Utf8NoBom)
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

function Get-RedirectProbe {
    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $hdr = Join-Path $TempRoot 'hdr.txt'
    $code = [int](& curl.exe -s -o NUL -D $hdr -w '%{http_code}' -H "Host: $HostName" "http://127.0.0.1:$ProxyPort/$Slug")
    $loc = ''
    if (Test-Path $hdr) {
        $line = Select-String -LiteralPath $hdr -Pattern '^Location:' | Select-Object -First 1
        if ($line) { $loc = ($line.Line -replace '^Location:\s*', '').Trim() }
        Remove-Item $hdr -ErrorAction SilentlyContinue
    }
    $sw.Stop()
    return [pscustomobject]@{ Code = $code; Location = $loc; LatencyMs = [math]::Round($sw.Elapsed.TotalMilliseconds, 2) }
}

function Get-RuntimeMetricSnapshot([int]$Port) {
    $result = @{}
    try {
        $text = (Invoke-WebRequest -Uri "http://127.0.0.1:$Port/metrics" -UseBasicParsing -TimeoutSec 3).Content
        foreach ($line in ($text -split "`n")) {
            $trim = $line.Trim()
            if ($trim -notmatch '^(?<name>[a-zA-Z_:][a-zA-Z0-9_:]*)(\{[^}]*\})?\s+(?<value>[-+0-9.eE]+)(?:\s+[-+0-9.eE]+)?$') { continue }
            $name = $Matches['name']
            $valueText = $Matches['value']
            if ($name -notmatch '^(dotnet_gc_collections_total|dotnet_thread_pool_thread_count_total|dotnet_gc_heap_total_allocated_bytes_total|aspnetcore_memory_pool_rented_bytes_total|dotnet_process_cpu_time_seconds_total|kestrel_active_connections)$') { continue }
            $value = 0.0
            if ([double]::TryParse($valueText, [System.Globalization.NumberStyles]::Float, [System.Globalization.CultureInfo]::InvariantCulture, [ref]$value)) {
                if ($result.ContainsKey($name)) { $result[$name] = [double]$result[$name] + $value }
                else { $result[$name] = $value }
            }
        }
    }
    catch { }
    return $result
}

function Get-ProcessRssMb([string]$Name) {
    try {
        return [math]::Round(((Get-Process -Name $Name -ErrorAction SilentlyContinue | Measure-Object WorkingSet64 -Sum).Sum) / 1MB, 1)
    }
    catch { return $null }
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

try {
    if (-not $SkipBuild) {
        dotnet build (Join-Path $Root 'TARA.slnx') -c Release | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }
    }
    Stop-PortListeners @($ApiPort, $ProxyPort)
    Start-Sleep -Milliseconds 300

    New-Item -ItemType Directory -Path (Join-Path $TempRoot 'TARA.Management.API') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $TempRoot 'TARA.Proxy.Host\lkg') -Force | Out-Null
    Copy-Item (Join-Path $Root 'sandbox\TARA.Management.API\appsettings*.json') (Join-Path $TempRoot 'TARA.Management.API') -Force
    Copy-Item (Join-Path $Root 'sandbox\TARA.Proxy.Host\appsettings*.json') (Join-Path $TempRoot 'TARA.Proxy.Host') -Force

    $mgmtPath = Join-Path $TempRoot 'TARA.Management.API\appsettings.Development.json'
    $mgmt = Get-Content $mgmtPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $mgmt.Tara.Link.Enabled = $true
    $mgmt.Tara.Link.PublicScheme = 'http'
    $mgmt.Tara.Link.Analytics.Enabled = $false
    $mgmt.Tara.Publish.RequireProductionApproval = $false
    [System.IO.File]::WriteAllText($mgmtPath, ($mgmt | ConvertTo-Json -Depth 30), $Utf8NoBom)

    $proxyPath = Join-Path $TempRoot 'TARA.Proxy.Host\appsettings.Development.json'
    $proxy = Get-Content $proxyPath -Raw -Encoding UTF8 | ConvertFrom-Json
    $proxy.Tara.Node.Enabled = $false
    $proxy.Tara.Link.ResolverEnabled = $true
    $proxy.Tara.Link.Analytics.Enabled = $false
    $proxy.Tara.Link.RateLimit.Enabled = $false
    $proxy.Tara.Intelligence.PollSeconds = 3600
    [System.IO.File]::WriteAllText($proxyPath, ($proxy | ConvertTo-Json -Depth 30), $Utf8NoBom)

    $mgmtDll = Join-Path $Root 'src\ControlPlane\TARA.Management.API\bin\Release\net10.0\TARA.Management.API.dll'
    $proxyDll = Join-Path $Root 'src\DataPlane\TARA.Proxy.Host\bin\Release\net10.0\TARA.Proxy.Host.dll'
    $dbName = 'tara-link-soak-' + [guid]::NewGuid().ToString('N')

    $mgmtProc = Start-IsolatedProcess -FilePath 'dotnet' -Arguments @($mgmtDll, '--urls', "http://127.0.0.1:$ApiPort") -WorkingDirectory $Root -LogName 'management-api' -Environment @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        TARA_SANDBOX_ROOT = $TempRoot
        Tara__UseInMemoryDatabase = 'true'
        Tara__InMemoryDatabaseName = $dbName
    }
    if (-not (Wait-Http -Url "http://127.0.0.1:$ApiPort/health/live" -TimeoutSeconds 60)) { throw 'Management API did not become live.' }
    $proxyProc = Start-IsolatedProcess -FilePath 'dotnet' -Arguments @($proxyDll, '--urls', "http://127.0.0.1:$ProxyPort") -WorkingDirectory $Root -LogName 'proxy-host' -Environment @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        TARA_SANDBOX_ROOT = $TempRoot
        Tara__Node__Enabled = 'false'
        Tara__Link__ResolverEnabled = 'true'
        Tara__Link__Analytics__Enabled = 'false'
        Tara__Link__RateLimit__Enabled = 'false'
        Tara__Intelligence__PollSeconds = '3600'
    }
    if (-not (Wait-Http -Url "http://127.0.0.1:$ProxyPort/health/live" -TimeoutSeconds 60)) { throw 'Proxy Host did not become live.' }

    $login = Invoke-Api -Method 'POST' -Path '/api/v1/auth/login' -Body @{ username = 'admin@tara.local'; password = 'Admin123!' }
    $token = $login.Body.accessToken
    $domain = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/link-domains" -Token $token -Expected @(201) -Body @{ host = $HostName; verificationMethod = 'DnsTxt' }
    $verify = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/link-domains/$($domain.Body.id)/verify" -Token $token -Body @{ method = 'AdminApproval'; evidence = 'Soak lab' }
    if ($verify.Body.verificationStatus -ne 'Verified') { throw 'Domain verification failed for soak lab.' }
    Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/links" -Token $token -Expected @(201) -Headers @{ 'Idempotency-Key' = "soak-$dbName" } -Body @{
        title = 'Soak Link'
        domainId = $domain.Body.id
        slug = $Slug
        destinationUrl = $Destination
    } | Out-Null
    $publish = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/publish/snapshot" -Token $token
    $deadline = (Get-Date).AddSeconds(20)
    $ready = $false
    while ((Get-Date) -lt $deadline) {
        try {
            $p = Get-RedirectProbe
            if ($p.Code -eq 302 -and $p.Location -like '*course=soak*') { $ready = $true; break }
        }
        catch { }
        Start-Sleep -Milliseconds 300
    }
    if (-not $ready) { throw 'Soak link was not resolving before soak window started.' }

    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $observationPath = Join-Path $Artifacts ("soak-observations-$stamp.jsonl")
    $startedUtc = (Get-Date).ToUniversalTime()
    $endAt = $startedUtc.AddSeconds($DurationSeconds)
    $samples = 0
    $failures = 0
    $maxRedirectMs = 0.0
    $maxApiMs = 0.0
    $maxProxyRss = 0.0
    $maxApiRss = 0.0
    $firstProxyRss = $null
    $lastProxyRss = $null
    $firstProxyHandles = $null
    $lastProxyHandles = $null
    $maxProxyHandles = 0
    $maxProxyThreads = 0
    $maxProxyCpuSeconds = 0.0
    $maxGcCollections = 0.0
    $maxThreadPoolThreads = 0.0
    $maxAnalyticsQueueDepth = 0
    $analyticsEventsDroppedTotal = 0
    Write-Host ("Soak window started {0}; durationSeconds={1}; validationOnly={2}; observations={3}" -f $startedUtc.ToString('o'), $DurationSeconds, $ValidationOnly, $observationPath)

    while ((Get-Date).ToUniversalTime() -lt $endAt) {
        $probeOk = $false
        $redirect = $null
        $apiLive = 0
        $apiReady = 0
        $proxyLive = 0
        $proxyReady = 0
        $apiLatencyMs = $null
        try {
            $redirect = Get-RedirectProbe
            $probeOk = ($redirect.Code -eq 302 -and $redirect.Location -like '*course=soak*')
        }
        catch { }
        try {
            $sw = [System.Diagnostics.Stopwatch]::StartNew()
            $apiHealth = Invoke-Api -Method 'GET' -Path '/api/v1/environments/11111111-1111-1111-1111-111111111101/publish/active' -Token $token
            $sw.Stop()
            $apiLatencyMs = [math]::Round($sw.Elapsed.TotalMilliseconds, 2)
            $apiReady = $apiHealth.Status
        }
        catch { }
        try { $apiLive = (Invoke-WebRequest -Uri "http://127.0.0.1:$ApiPort/health/live" -UseBasicParsing -TimeoutSec 3).StatusCode } catch { }
        try { $proxyLive = (Invoke-WebRequest -Uri "http://127.0.0.1:$ProxyPort/health/live" -UseBasicParsing -TimeoutSec 3).StatusCode } catch { }
        try { $proxyReady = (Invoke-WebRequest -Uri "http://127.0.0.1:$ProxyPort/health/ready" -UseBasicParsing -TimeoutSec 3).StatusCode } catch { }
        $proxyDetails = $null
        try { $proxyDetails = Invoke-RestMethod -Uri "http://127.0.0.1:$ProxyPort/health/details" -TimeoutSec 3 } catch { }
        try { $proxyProc.Refresh(); $rssProxy = [math]::Round($proxyProc.WorkingSet64 / 1MB, 1) } catch { $rssProxy = $null }
        try { $mgmtProc.Refresh(); $rssApi = [math]::Round($mgmtProc.WorkingSet64 / 1MB, 1) } catch { $rssApi = $null }
        $proxyHandles = $null; $proxyThreads = $null; $proxyCpu = $null; $apiHandles = $null; $apiThreads = $null; $apiCpu = $null
        try { $proxyHandles = $proxyProc.HandleCount; $proxyThreads = $proxyProc.Threads.Count; $proxyCpu = [math]::Round($proxyProc.TotalProcessorTime.TotalSeconds, 3) } catch { }
        try { $apiHandles = $mgmtProc.HandleCount; $apiThreads = $mgmtProc.Threads.Count; $apiCpu = [math]::Round($mgmtProc.TotalProcessorTime.TotalSeconds, 3) } catch { }
        $runtimeMetrics = Get-RuntimeMetricSnapshot -Port $ProxyPort
        $gcCollections = if ($runtimeMetrics.ContainsKey('dotnet_gc_collections_total')) { $runtimeMetrics['dotnet_gc_collections_total'] } else { $null }
        $threadPoolThreads = if ($runtimeMetrics.ContainsKey('dotnet_thread_pool_thread_count_total')) { $runtimeMetrics['dotnet_thread_pool_thread_count_total'] } else { $null }
        $heapAllocated = if ($runtimeMetrics.ContainsKey('dotnet_gc_heap_total_allocated_bytes_total')) { $runtimeMetrics['dotnet_gc_heap_total_allocated_bytes_total'] } else { $null }
        $kestrelConnections = if ($runtimeMetrics.ContainsKey('kestrel_active_connections')) { $runtimeMetrics['kestrel_active_connections'] } else { $null }
        $kvConnections = if ($runtimeMetrics.ContainsKey('kestrel_active_connections')) { $runtimeMetrics['kestrel_active_connections'] } else { $null }
        $queueDepth = if ($proxyDetails) { [int]$proxyDetails.link.analyticsQueueDepth } else { $null }
        $eventsDropped = if ($proxyDetails) { [int]$proxyDetails.link.analyticsEventsDropped } else { $null }
        if ($rssProxy -and $null -eq $firstProxyRss) { $firstProxyRss = $rssProxy; $lastProxyRss = $rssProxy }
        elseif ($rssProxy) { $lastProxyRss = $rssProxy }
        if ($null -ne $proxyHandles -and $null -eq $firstProxyHandles) { $firstProxyHandles = $proxyHandles; $lastProxyHandles = $proxyHandles }
        elseif ($null -ne $proxyHandles) { $lastProxyHandles = $proxyHandles }
        if ($proxyHandles -and $proxyHandles -gt $maxProxyHandles) { $maxProxyHandles = [int]$proxyHandles }
        if ($proxyThreads -and $proxyThreads -gt $maxProxyThreads) { $maxProxyThreads = [int]$proxyThreads }
        if ($proxyCpu -and $proxyCpu -gt $maxProxyCpuSeconds) { $maxProxyCpuSeconds = [double]$proxyCpu }
        if ($gcCollections -and $gcCollections -gt $maxGcCollections) { $maxGcCollections = [double]$gcCollections }
        if ($threadPoolThreads -and $threadPoolThreads -gt $maxThreadPoolThreads) { $maxThreadPoolThreads = [double]$threadPoolThreads }
        if ($queueDepth -and $queueDepth -gt $maxAnalyticsQueueDepth) { $maxAnalyticsQueueDepth = [int]$queueDepth }
        if ($eventsDropped -and $eventsDropped -gt $analyticsEventsDroppedTotal) { $analyticsEventsDroppedTotal = [int]$eventsDropped }
        $sample = [ordered]@{
            recordedUtc = (Get-Date).ToUniversalTime().ToString('o')
            ok = $probeOk
            redirectStatus = if ($redirect) { $redirect.Code } else { 0 }
            redirectLocation = if ($redirect) { $redirect.Location } else { '' }
            redirectMs = if ($redirect) { $redirect.LatencyMs } else { $null }
            apiLive = $apiLive
            apiPublishActiveStatus = $apiReady
            apiLatencyMs = $apiLatencyMs
            proxyLive = $proxyLive
            proxyReady = $proxyReady
            snapshotVersion = if ($proxyDetails) { $proxyDetails.link.snapshotVersion } else { $null }
            snapshotValid = if ($proxyDetails) { $proxyDetails.link.snapshotValid } else { $false }
            proxyRssMb = $rssProxy
            apiRssMb = $rssApi
            proxyHandles = $proxyHandles
            proxyThreads = $proxyThreads
            proxyCpuSeconds = $proxyCpu
            apiHandles = $apiHandles
            apiThreads = $apiThreads
            apiCpuSeconds = $apiCpu
            gcCollections = $gcCollections
            threadPoolThreads = $threadPoolThreads
            gcHeapAllocatedBytes = $heapAllocated
            kestrelActiveConnections = $kestrelConnections
            analyticsQueueDepth = $queueDepth
            analyticsEventsDropped = $eventsDropped
        }
        Add-Content -LiteralPath $observationPath -Value ($sample | ConvertTo-Json -Compress) -Encoding UTF8
        $samples += 1
        if (-not $probeOk -or $apiLive -ne 200 -or $apiReady -ne 200 -or $proxyLive -ne 200) { $failures += 1 }
        if ($redirect -and $redirect.LatencyMs -gt $maxRedirectMs) { $maxRedirectMs = $redirect.LatencyMs }
        if ($apiLatencyMs -and $apiLatencyMs -gt $maxApiMs) { $maxApiMs = $apiLatencyMs }
        if ($rssProxy -and $rssProxy -gt $maxProxyRss) { $maxProxyRss = $rssProxy }
        if ($rssApi -and $rssApi -gt $maxApiRss) { $maxApiRss = $rssApi }
        $remaining = ($endAt - (Get-Date).ToUniversalTime()).TotalSeconds
        if ($remaining -le 0) { break }
        Start-Sleep -Seconds ([math]::Min($SampleSeconds, [math]::Max(1, $remaining)))
    }

    $summary = [ordered]@{
        startedUtc = $startedUtc.ToString('o')
        completedUtc = (Get-Date).ToUniversalTime().ToString('o')
        configuredDurationSeconds = $DurationSeconds
        validationOnly = $ValidationOnly
        sampleIntervalSeconds = $SampleSeconds
        samples = $samples
        failedSamples = $failures
        maxRedirectMs = $maxRedirectMs
        maxApiLatencyMs = $maxApiMs
        maxProxyRssMb = $maxProxyRss
        maxApiRssMb = $maxApiRss
        proxyRssStartMb = $firstProxyRss
        proxyRssEndMb = $lastProxyRss
        proxyRssGrowthMb = if ($null -ne $firstProxyRss -and $null -ne $lastProxyRss) { [math]::Round([double]$lastProxyRss - [double]$firstProxyRss, 1) } else { $null }
        proxyHandlesStart = $firstProxyHandles
        proxyHandlesEnd = $lastProxyHandles
        maxProxyHandles = $maxProxyHandles
        maxProxyThreads = $maxProxyThreads
        maxProxyCpuSeconds = $maxProxyCpuSeconds
        maxGcCollections = $maxGcCollections
        maxThreadPoolThreads = $maxThreadPoolThreads
        maxAnalyticsQueueDepth = $maxAnalyticsQueueDepth
        analyticsEventsDroppedTotal = $analyticsEventsDroppedTotal
        monitored = @('memory_rss', 'handles', 'threads', 'cpu_time', 'gc_collections', 'thread_pool_threads', 'kestrel_connections', 'redirect_and_api_latency', 'health', 'snapshot_version_valid', 'analytics_queue_depth', 'analytics_events_dropped')
        notApplicableInLocalInMemoryMode = @('disk_analytics_database_growth', 'cache_growth_gauge_not_exposed')
        snapshotVersion = $publish.Body.version
        observationsFile = $observationPath
        result = if ($failures -eq 0 -and $samples -gt 0) { 'Passed' } else { 'Failed' }
    }
    $summaryPath = Join-Path $Artifacts ("soak-summary-$stamp.json")
    [System.IO.File]::WriteAllText($summaryPath, ($summary | ConvertTo-Json -Depth 6), $Utf8NoBom)
    Write-Host ($summary | ConvertTo-Json -Depth 6)
    if ($failures -ne 0) { throw "Soak/validation run recorded $failures failed samples." }
    if ($ValidationOnly) {
        Write-Host '[PASS] Soak harness validation run completed. This short run is NOT a 24h soak result.'
    }
    else {
        Write-Host "[PASS] Soak window completed: $summaryPath"
    }
}
finally {
    foreach ($proc in $script:Processes) { try { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue } catch { } }
    Stop-PortListeners @($ApiPort, $ProxyPort)
    Start-Sleep -Milliseconds 500
    Remove-Item -LiteralPath $TempRoot -Recurse -Force -ErrorAction SilentlyContinue
}
