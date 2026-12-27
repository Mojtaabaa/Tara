#Requires -Version 5.1
<#
.SYNOPSIS
    TARA Link L1.1 bounded load test: real Management API + real Proxy Host + real link resolver.
    Uses the built-in Node.js load client (no Redis/RabbitMQ/new packages) and records JSON results.
#>
param(
    [switch] $SkipBuild,
    [int] $ApiPort = 5296,
    [int] $ProxyPort = 5281,
    [int] $Concurrency = 50,
    [int] $DurationSeconds = 15,
    [int] $WarmupSeconds = 2,
    [int] $TimeoutMs = 5000,
    [string] $Scenario = 'link-redirect'
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$Artifacts = Join-Path $Root 'artifacts\TARA-Link-Load'
$TempRoot = Join-Path $env:TEMP ("tara-link-load-" + [guid]::NewGuid().ToString('N'))
$EnvId = '11111111-1111-1111-1111-111111111101'
$HostName = 'go.load.test'
$Slug = 'load'
$Destination = 'http://dest.load.test:5299/landing?course=load'
$Node = 'C:\Program Files\nodejs\node.exe'
if (-not (Test-Path $Node)) { $Node = (Get-Command node.exe).Source }
$script:Processes = @()

New-Item -ItemType Directory -Path $Artifacts -Force | Out-Null
New-Item -ItemType Directory -Path $TempRoot -Force | Out-Null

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
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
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

function Get-RedirectCode {
    $hdr = Join-Path $TempRoot 'hdr.txt'
    $code = [int](& curl.exe -s -o NUL -D $hdr -w '%{http_code}' -H "Host: $HostName" "http://127.0.0.1:$ProxyPort/$Slug")
    $loc = ''
    if (Test-Path $hdr) {
        $line = Select-String -LiteralPath $hdr -Pattern '^Location:' | Select-Object -First 1
        if ($line) { $loc = ($line.Line -replace '^Location:\s*', '').Trim() }
        Remove-Item $hdr -ErrorAction SilentlyContinue
    }
    return [pscustomobject]@{ Code = $code; Location = $loc }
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
    $dbName = 'tara-link-load-' + [guid]::NewGuid().ToString('N')

    Start-IsolatedProcess -FilePath 'dotnet' -Arguments @($mgmtDll, '--urls', "http://127.0.0.1:$ApiPort") -WorkingDirectory $Root -LogName 'management-api' -Environment @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        TARA_SANDBOX_ROOT = $TempRoot
        Tara__UseInMemoryDatabase = 'true'
        Tara__InMemoryDatabaseName = $dbName
    } | Out-Null
    if (-not (Wait-Http -Url "http://127.0.0.1:$ApiPort/health/live" -TimeoutSeconds 60)) { throw 'Management API did not become live.' }

    Start-IsolatedProcess -FilePath 'dotnet' -Arguments @($proxyDll, '--urls', "http://127.0.0.1:$ProxyPort") -WorkingDirectory $Root -LogName 'proxy-host' -Environment @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        TARA_SANDBOX_ROOT = $TempRoot
        Tara__Node__Enabled = 'false'
        Tara__Link__ResolverEnabled = 'true'
        Tara__Link__Analytics__Enabled = 'false'
        Tara__Link__RateLimit__Enabled = 'false'
        Tara__Intelligence__PollSeconds = '3600'
    } | Out-Null
    if (-not (Wait-Http -Url "http://127.0.0.1:$ProxyPort/health/live" -TimeoutSeconds 60)) { throw 'Proxy Host did not become live.' }

    $login = Invoke-Api -Method 'POST' -Path '/api/v1/auth/login' -Body @{ username = 'admin@tara.local'; password = 'Admin123!' }
    $token = $login.Body.accessToken
    $domain = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/link-domains" -Token $token -Expected @(201) -Body @{ host = $HostName; verificationMethod = 'DnsTxt' }
    $verify = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/link-domains/$($domain.Body.id)/verify" -Token $token -Body @{ method = 'AdminApproval'; evidence = 'Load lab' }
    if ($verify.Body.verificationStatus -ne 'Verified') { throw 'Domain verification failed for load lab.' }
    Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/links" -Token $token -Expected @(201) -Headers @{ 'Idempotency-Key' = "load-$dbName" } -Body @{
        title = 'Load Test Link'
        domainId = $domain.Body.id
        slug = $Slug
        destinationUrl = $Destination
    } | Out-Null
    $publish = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/publish/snapshot" -Token $token
    $version = $publish.Body.version

    $redirect = $null
    $deadline = (Get-Date).AddSeconds(20)
    while ((Get-Date) -lt $deadline) {
        try {
            $redirect = Get-RedirectCode
            if ($redirect.Code -eq 302 -and $redirect.Location -like '*course=load*') { break }
        }
        catch { }
        Start-Sleep -Milliseconds 300
    }
    if ($null -eq $redirect -or $redirect.Code -ne 302 -or $redirect.Location -notlike '*course=load*') {
        throw "Proxy did not serve the published link before load test: $($redirect | ConvertTo-Json -Compress)"
    }
    Write-Host "[PASS] link published (version $version) and resolver is serving $($redirect.Location)"

    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $outPath = Join-Path $Artifacts ("load-$Scenario-c$Concurrency-$stamp.json")
    $env:LOAD_URL = "http://127.0.0.1:$ProxyPort/$Slug"
    $env:LOAD_HOST = $HostName
    $env:LOAD_CONCURRENCY = "$Concurrency"
    $env:LOAD_DURATION_SECONDS = "$DurationSeconds"
    $env:LOAD_WARMUP_SECONDS = "$WarmupSeconds"
    $env:LOAD_TIMEOUT_MS = "$TimeoutMs"
    $env:LOAD_SCENARIO = $Scenario
    $env:LOAD_EXPECT_STATUS = '302'
    $env:LOAD_EXPECT_LOCATION = 'course=load'
    & $Node (Join-Path $PSScriptRoot 'link-load-client.mjs') $outPath
    $clientExit = $LASTEXITCODE
    Remove-Item Env:\LOAD_URL, Env:\LOAD_HOST, Env:\LOAD_CONCURRENCY, Env:\LOAD_DURATION_SECONDS, Env:\LOAD_WARMUP_SECONDS, Env:\LOAD_TIMEOUT_MS, Env:\LOAD_SCENARIO, Env:\LOAD_EXPECT_STATUS, Env:\LOAD_EXPECT_LOCATION -ErrorAction SilentlyContinue
    if ($clientExit -ne 0) { throw "Load client reported failures (exit $clientExit)."; }
    Write-Host "[PASS] TARA Link L1.1 load test completed. Result: $outPath"
}
finally {
    foreach ($proc in $script:Processes) { try { Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue } catch { } }
    Stop-PortListeners @($ApiPort, $ProxyPort)
    Start-Sleep -Milliseconds 500
    Remove-Item -LiteralPath $TempRoot -Recurse -Force -ErrorAction SilentlyContinue
}
