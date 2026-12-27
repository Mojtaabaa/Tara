#Requires -Version 5.1
<#
.SYNOPSIS
    TARA Link L1.1 HA lab: real Management API (SQL Server LocalDB) + two independent Proxy Host processes
    using the Node Agent, real LKG files, publish/update/rollback propagation, control-plane outage,
    node failure/restart, and invalid snapshot rejection.
#>
param(
    [switch] $SkipBuild,
    [int] $ApiPort = 5196,
    [int] $ProxyPortA = 5181,
    [int] $ProxyPortB = 5182
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$Artifacts = Join-Path $Root 'artifacts\TARA-Link-HA'
$WorkDir = Join-Path $env:TEMP ("tara-link-ha-" + [guid]::NewGuid().ToString('N'))
$RunId = [guid]::NewGuid().ToString('N').Substring(0, 12)
$DbName = "TaraLinkHa_$RunId"
$ConnString = "Server=(localdb)\mssqllocaldb;Database=$DbName;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=30"
$EnvId = '11111111-1111-1111-1111-111111111101'
$NodeAId = '22222222-2222-2222-2222-222222222201'
$NodeBId = '22222222-2222-2222-2222-222222222202'
$NodeBKey = 'ha-node-2-key'
$HostName = 'go.ha.test'
$Slug = 'training'
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$script:Processes = @()
$script:Steps = New-Object System.Collections.ArrayList

if (Test-Path $Artifacts) {
    Get-ChildItem $Artifacts -File -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
}
New-Item -ItemType Directory -Path $Artifacts -Force | Out-Null
New-Item -ItemType Directory -Path $WorkDir -Force | Out-Null

function Write-JsonFile([string]$Path, [object]$Object) {
    New-Item -ItemType Directory -Path (Split-Path $Path -Parent) -Force | Out-Null
    [System.IO.File]::WriteAllText($Path, ($Object | ConvertTo-Json -Depth 40), $Utf8NoBom)
}

function Read-JsonFile([string]$Path) {
    return (Get-Content -LiteralPath $Path -Raw -Encoding UTF8 | ConvertFrom-Json)
}

function Start-IsolatedProcess {
    param(
        [string] $FilePath,
        [string[]] $Arguments,
        [string] $WorkingDirectory,
        [hashtable] $Environment,
        [string] $LogName
    )
    foreach ($key in $Environment.Keys) { Set-Item -Path "Env:$key" -Value $Environment[$key] }
    try {
        $stdout = Join-Path $Artifacts ($LogName + '.log')
        $stderr = Join-Path $Artifacts ($LogName + '.err.log')
        $proc = Start-Process -FilePath $FilePath -ArgumentList $Arguments -WorkingDirectory $WorkingDirectory -PassThru -WindowStyle Hidden -RedirectStandardOutput $stdout -RedirectStandardError $stderr
    }
    finally {
        foreach ($key in $Environment.Keys) { Remove-Item -Path "Env:$key" -ErrorAction SilentlyContinue }
    }
    $script:Processes += $proc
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
        Start-Sleep -Milliseconds 400
    }
    return $false
}

$script:BodyFile = Join-Path $WorkDir 'api-body.json'
$script:ResponseFile = Join-Path $WorkDir 'api-response.json'

function Invoke-Api {
    param(
        [string] $Method,
        [string] $Path,
        [object] $Body = $null,
        [string] $Token = $null,
        [hashtable] $Headers = @{},
        [int[]] $Expected = @(200)
    )
    $uri = "http://127.0.0.1:$ApiPort$Path"
    $curlArgs = @('-s', '-o', $script:ResponseFile, '-w', '%{http_code}', '-X', $Method)
    if ($Token) { $curlArgs += @('-H', "Authorization: Bearer $Token") }
    foreach ($key in $Headers.Keys) { $curlArgs += @('-H', "$key`: $($Headers[$key])") }
    if ($null -ne $Body) {
        $json = $Body | ConvertTo-Json -Depth 30 -Compress
        [System.IO.File]::WriteAllText($script:BodyFile, $json, $Utf8NoBom)
        $curlArgs += @('-H', 'Content-Type: application/json', '--data-binary', "@$($script:BodyFile)")
    }
    $curlArgs += $uri
    $code = [int](& curl.exe @curlArgs)
    $text = ''
    if (Test-Path $script:ResponseFile) { $text = Get-Content -LiteralPath $script:ResponseFile -Raw -Encoding UTF8 }
    if ($Expected -notcontains $code) {
        throw "$Method $Path expected HTTP $($Expected -join '/') but got $code. Body: $text"
    }
    $parsed = $null
    if ($text) {
        try { $parsed = $text | ConvertFrom-Json } catch { $parsed = $null }
    }
    return [pscustomobject]@{ Status = $code; Body = $parsed; Raw = $text }
}

function Get-LinkResponse {
    param([int] $Port, [string] $PathAndQuery = "/$Slug")
    $headerFile = Join-Path $WorkDir ("hdr-" + [guid]::NewGuid().ToString('N') + ".txt")
    try {
        $code = [int](& curl.exe -s -o NUL -D $headerFile -w '%{http_code}' -H "Host: $HostName" "http://127.0.0.1:$Port$PathAndQuery")
        $location = ''
        if (Test-Path $headerFile) {
            $line = Select-String -LiteralPath $headerFile -Pattern '^Location:' | Select-Object -First 1
            if ($line) { $location = ($line.Line -replace '^Location:\s*', '').Trim() }
        }
        return [pscustomobject]@{ Status = $code; Location = $location }
    }
    finally {
        Remove-Item -LiteralPath $headerFile -Force -ErrorAction SilentlyContinue
    }
}

function Wait-ProxyRedirect {
    param(
        [int] $Port,
        [string] $Name,
        [string] $ExpectedLocationPart,
        [int] $ExpectedVersion = 0,
        [int] $TimeoutSeconds = 25
    )
    $started = [DateTime]::UtcNow
    $deadline = $started.AddSeconds($TimeoutSeconds)
    $last = $null
    $lastError = ''
    while ([DateTime]::UtcNow -lt $deadline) {
        try {
            $last = Get-LinkResponse -Port $Port
            $details = Invoke-RestMethod -Uri "http://127.0.0.1:$Port/health/details" -TimeoutSec 3
            $versionOk = ($ExpectedVersion -le 0) -or ([int]$details.link.snapshotVersion -eq $ExpectedVersion)
            if ($last.Status -eq 302 -and $last.Location -like "*$ExpectedLocationPart*" -and $versionOk) {
                $elapsed = [math]::Round(((Get-Date).ToUniversalTime() - $started).TotalMilliseconds)
                return [pscustomobject]@{ Name = $Name; Status = $last.Status; Location = $last.Location; SnapshotVersion = [int]$details.link.snapshotVersion; ElapsedMs = $elapsed }
            }
            $lastError = "status=$($last.Status) location=$($last.Location) snapshotVersion=$($details.link.snapshotVersion) snapshotValid=$($details.link.snapshotValid)"
        }
        catch {
            $lastError = $_.Exception.Message
        }
        Start-Sleep -Milliseconds 600
    }
    throw "$Name did not converge to redirect containing '$ExpectedLocationPart' at version $ExpectedVersion within ${TimeoutSeconds}s. Last=$lastError"
}

function Assert-Condition([bool] $Condition, [string] $Message) {
    if (-not $Condition) { throw $Message }
}

function Add-Step([string] $Name, [hashtable] $Data = @{}) {
    $entry = [ordered]@{ step = $Name; utc = [DateTime]::UtcNow.ToString('o') }
    foreach ($key in $Data.Keys) { $entry[$key] = $Data[$key] }
    [void]$script:Steps.Add($entry)
    Write-Host ("[PASS] {0}" -f $Name)
}

function Stop-ProcessQuiet([object] $Process) {
    if ($null -eq $Process) { return }
    try { Stop-Process -Id $Process.Id -Force -ErrorAction SilentlyContinue } catch { }
}

function Stop-PortListeners([int[]] $Ports) {
    foreach ($port in $Ports) {
        try {
            Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue |
                Select-Object -ExpandProperty OwningProcess -Unique |
                ForEach-Object { Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue }
        }
        catch { }
    }
}

function Get-ManagementProcess {
    $mgmtDll = Join-Path $Root 'src\ControlPlane\TARA.Management.API\bin\Release\net10.0\TARA.Management.API.dll'
    return Start-IsolatedProcess -FilePath 'dotnet' -Arguments @($mgmtDll, '--urls', "http://127.0.0.1:$ApiPort") -WorkingDirectory $Root -LogName "management-api-$($script:ManagementGeneration)" -Environment @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        TARA_SANDBOX_ROOT = (Join-Path $WorkDir 'mgmt')
        Tara__UseInMemoryDatabase = 'false'
        ConnectionStrings__TARA_DB = $ConnString
        Tara__Link__Enabled = 'true'
        Tara__Link__PublicScheme = 'http'
        Tara__Link__Analytics__Enabled = 'false'
        Tara__Publish__RequireProductionApproval = 'false'
    }
}

function Get-ProxyProcess([string] $Slot, [int] $Port, [string] $NodeId, [string] $ApiKey) {
    $proxyDll = Join-Path $Root 'src\DataPlane\TARA.Proxy.Host\bin\Release\net10.0\TARA.Proxy.Host.dll'
    return Start-IsolatedProcess -FilePath 'dotnet' -Arguments @($proxyDll, '--urls', "http://127.0.0.1:$Port") -WorkingDirectory $Root -LogName "proxy-$Slot-$($script:ProxyGeneration[$Slot])" -Environment @{
        ASPNETCORE_ENVIRONMENT = 'Development'
        TARA_SANDBOX_ROOT = (Join-Path $WorkDir "proxy$Slot")
        Tara__Node__Enabled = 'true'
        Tara__Node__NodeId = $NodeId
        Tara__Node__ApiKey = $ApiKey
        Tara__Node__ManagementApiBaseUri = "http://127.0.0.1:$ApiPort"
        Tara__Node__HeartbeatIntervalSeconds = '5'
        Tara__Node__SnapshotPollIntervalSeconds = '5'
        Tara__Link__ResolverEnabled = 'true'
        Tara__Link__Analytics__Enabled = 'false'
        Tara__Link__RateLimit__Enabled = 'false'
        Tara__Intelligence__PollSeconds = '3600'
    }
}

function Get-LkgFiles([string] $Slot) {
    $dir = Join-Path $WorkDir "proxy$Slot\TARA.Proxy.Host\lkg"
    return [pscustomobject]@{
        Dir = $dir
        Links = Join-Path $dir 'links.json'
        Active = Join-Path $dir 'active.json'
        Snapshot = Join-Path $dir 'snapshot.json'
    }
}

function Test-LkgConsistency([string] $Slot) {
    $files = Get-LkgFiles $Slot
    if (-not (Test-Path $files.Links) -or -not (Test-Path $files.Active)) {
        return [pscustomobject]@{ Consistent = $false; Reason = 'missing-lkg-files' }
    }
    try {
        $links = Read-JsonFile $files.Links
        $active = Read-JsonFile $files.Active
        return [pscustomobject]@{
            Consistent = ([int]$links.version -eq [int]$active.version)
            LinksVersion = [int]$links.version
            ActiveVersion = [int]$active.version
            Sha256 = $links.sha256
            Reason = ''
        }
    }
    catch {
        return [pscustomobject]@{ Consistent = $false; Reason = $_.Exception.Message }
    }
}

try {
    if (-not $SkipBuild) {
        Write-Host 'Building solution (Release)...'
        dotnet build (Join-Path $Root 'TARA.slnx') -c Release | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }
    }

    Stop-PortListeners @($ApiPort, $ProxyPortA, $ProxyPortB)
    Start-Sleep -Milliseconds 300

    # Isolated configuration for management and both proxies.
    $mgmtAppDir = Join-Path $WorkDir 'mgmt\TARA.Management.API'
    New-Item -ItemType Directory -Path $mgmtAppDir -Force | Out-Null
    Copy-Item (Join-Path $Root 'sandbox\TARA.Management.API\appsettings*.json') $mgmtAppDir -Force
    $mgmtProxyDir = Join-Path $WorkDir 'mgmt\TARA.Proxy.Host'
    New-Item -ItemType Directory -Path (Join-Path $mgmtProxyDir 'lkg') -Force | Out-Null
    Copy-Item (Join-Path $Root 'sandbox\TARA.Proxy.Host\appsettings*.json') $mgmtProxyDir -Force
    $mgmtConfigPath = Join-Path $mgmtAppDir 'appsettings.Development.json'
    $mgmt = Read-JsonFile $mgmtConfigPath
    $mgmt.Tara.Link.Enabled = $true
    $mgmt.Tara.Link.PublicScheme = 'http'
    $mgmt.Tara.Link.Analytics.Enabled = $false
    $mgmt.Tara.Publish.RequireProductionApproval = $false
    $nodes = @($mgmt.Tara.DevAuth.Nodes) + [pscustomobject]@{
        NodeId = $NodeBId
        ApiKey = $NodeBKey
        EnvironmentId = $EnvId
    }
    $mgmt.Tara.DevAuth.Nodes = $nodes
    Write-JsonFile $mgmtConfigPath $mgmt

    foreach ($slot in @('A', 'B')) {
        $dir = Join-Path $WorkDir "proxy$slot\TARA.Proxy.Host"
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
        Copy-Item (Join-Path $Root 'sandbox\TARA.Proxy.Host\appsettings*.json') $dir -Force
        $nodeId = if ($slot -eq 'A') { $NodeAId } else { $NodeBId }
        $apiKey = if ($slot -eq 'A') { 'dev-node-key-change-me' } else { $NodeBKey }
        $proxyConfigPath = Join-Path $dir 'appsettings.Development.json'
        $proxyConfig = Read-JsonFile $proxyConfigPath
        $proxyConfig.Tara.Node.Enabled = $true
        $proxyConfig.Tara.Node.NodeId = $nodeId
        $proxyConfig.Tara.Node.ApiKey = $apiKey
        $proxyConfig.Tara.Node.ManagementApiBaseUri = "http://127.0.0.1:$ApiPort"
        $proxyConfig.Tara.Node.HeartbeatIntervalSeconds = 5
        $proxyConfig.Tara.Node.SnapshotPollIntervalSeconds = 5
        $proxyConfig.Tara.Link.ResolverEnabled = $true
        $proxyConfig.Tara.Link.Analytics.Enabled = $false
        $proxyConfig.Tara.Link.RateLimit.Enabled = $false
        $proxyConfig.Tara.Intelligence.PollSeconds = 3600
        Write-JsonFile $proxyConfigPath $proxyConfig
    }

    $script:ManagementGeneration = 1
    $script:ProxyGeneration = @{ A = 1; B = 1 }
    $mgmtProc = Get-ManagementProcess
    if (-not (Wait-Http -Url "http://127.0.0.1:$ApiPort/health/ready" -TimeoutSeconds 90)) {
        throw 'Management API did not become ready (SQL migrations/seed).'
    }
    Add-Step 'management-api-started-sql-localdb' @{ database = $DbName }

    # Insert the second node with a deterministic id matching its DevAuth credential.
    $insertSql = "SET NOCOUNT ON; IF NOT EXISTS (SELECT 1 FROM ops.ProxyNodes WHERE Id = '$NodeBId') INSERT INTO ops.ProxyNodes (Id, EnvironmentId, Name, Enabled, ReportedAppliedVersion, ReportedState, LastSeenUtc) VALUES ('$NodeBId', '$EnvId', 'ha-proxy-2', 1, 0, 'Unknown', NULL);"
    $sqlOutput = & sqlcmd -S '(localdb)\mssqllocaldb' -d $DbName -E -b -I -Q $insertSql 2>&1
    $sqlExit = $LASTEXITCODE
    Write-Host ($sqlOutput | Out-String)
    if ($sqlExit -ne 0) { throw "Failed to insert second proxy node into SQL (exit $sqlExit)." }
    Add-Step 'two-proxy-nodes-registered' @{ nodeIds = @($NodeAId, $NodeBId) }

    $proxyA = Get-ProxyProcess 'A' $ProxyPortA $NodeAId 'dev-node-key-change-me'
    $proxyB = Get-ProxyProcess 'B' $ProxyPortB $NodeBId $NodeBKey
    if (-not (Wait-Http -Url "http://127.0.0.1:$ProxyPortA/health/live" -TimeoutSeconds 60)) { throw 'Proxy A did not become live.' }
    if (-not (Wait-Http -Url "http://127.0.0.1:$ProxyPortB/health/live" -TimeoutSeconds 60)) { throw 'Proxy B did not become live.' }
    Add-Step 'two-proxy-processes-live' @{ proxyA = $ProxyPortA; proxyB = $ProxyPortB }

    # Admin authentication and Link resources.
    $login = Invoke-Api -Method 'POST' -Path '/api/v1/auth/login' -Body @{ username = 'admin@tara.local'; password = 'Admin123!' }
    $token = $login.Body.accessToken
    Assert-Condition ([bool]$token) 'Admin login returned no access token.'

    $domainResp = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/link-domains" -Token $token -Expected @(201) -Body @{ host = $HostName; verificationMethod = 'DnsTxt' }
    $domainId = $domainResp.Body.id
    $verifyResp = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/link-domains/$domainId/verify" -Token $token -Body @{ method = 'AdminApproval'; evidence = "HA lab $RunId" }
    Assert-Condition ($verifyResp.Body.verificationStatus -eq 'Verified') "Domain verification failed: $($verifyResp.Body.verificationStatus)"
    Add-Step 'domain-created-verified' @{ domainId = $domainId; host = $HostName; verification = $verifyResp.Body.verificationStatus }

    $linkResp = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/links" -Token $token -Expected @(201) -Headers @{ 'Idempotency-Key' = "ha-link-$RunId" } -Body @{
        title = 'HA Training Link'
        domainId = $domainId
        slug = $Slug
        destinationUrl = 'http://dest.ha.test:5199/landing?course=1'
    }
    $linkId = $linkResp.Body.id
    $etag = $linkResp.Body.etag
    Add-Step 'link-created' @{ linkId = $linkId; slug = $Slug; etag = $etag }

    function Publish-AndWait {
        param([int] $ExpectedVersion, [string] $ExpectedLocationPart, [string] $Label)
        $publishStarted = [DateTime]::UtcNow
        $publish = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/publish/snapshot" -Token $token
        $version = [int]$publish.Body.version
        if ($ExpectedVersion -gt 0 -and $version -ne $ExpectedVersion) {
            throw "Publish expected version $ExpectedVersion but got $version"
        }
        $waitA = Wait-ProxyRedirect -Port $ProxyPortA -Name 'proxyA' -ExpectedLocationPart $ExpectedLocationPart -ExpectedVersion $version
        $waitB = Wait-ProxyRedirect -Port $ProxyPortB -Name 'proxyB' -ExpectedLocationPart $ExpectedLocationPart -ExpectedVersion $version
        $totalMs = [math]::Round(((Get-Date).ToUniversalTime() - $publishStarted).TotalMilliseconds)
        $consistencyA = Test-LkgConsistency 'A'
        $consistencyB = Test-LkgConsistency 'B'
        Assert-Condition $consistencyA.Consistent "Proxy A LKG version mismatch: $($consistencyA | ConvertTo-Json -Compress)"
        Assert-Condition $consistencyB.Consistent "Proxy B LKG version mismatch: $($consistencyB | ConvertTo-Json -Compress)"
        Assert-Condition ($consistencyA.LinksVersion -eq $version -and $consistencyB.LinksVersion -eq $version) 'Node LKG links version does not match published snapshot version.'
        Add-Step $Label @{
            version = $version
            sha256 = $publish.Body.sha256
            proxyAElapsedMs = $waitA.ElapsedMs
            proxyBElapsedMs = $waitB.ElapsedMs
            endToEndMs = $totalMs
            location = $waitA.Location
            lkgConsistent = $true
        }
        return $version
    }

    $v1 = Publish-AndWait -ExpectedVersion 1 -ExpectedLocationPart 'course=1' -Label 'publish-v1-propagated-to-both-proxies'

    # Update destination and publish v2.
    $updateBody = @{ destinationUrl = 'http://dest.ha.test:5199/landing?course=2' }
    $updateResp = Invoke-Api -Method 'PUT' -Path "/api/v1/environments/$EnvId/links/$linkId" -Token $token -Headers @{ 'If-Match' = $etag } -Body $updateBody
    $etag = $updateResp.Body.etag
    $v2 = Publish-AndWait -ExpectedVersion 2 -ExpectedLocationPart 'course=2' -Label 'update-publish-v2-propagated'

    # Rollback to v1 (LKG and active snapshot must revert).
    $rollbackStarted = [DateTime]::UtcNow
    $rollback = Invoke-Api -Method 'POST' -Path "/api/v1/environments/$EnvId/publish/rollback/$v1" -Token $token
    Assert-Condition ([int]$rollback.Body.version -eq $v1) "Rollback response version mismatch: $($rollback.Body.version)"
    $waitA = Wait-ProxyRedirect -Port $ProxyPortA -Name 'proxyA-rollback' -ExpectedLocationPart 'course=1' -ExpectedVersion $v1
    $waitB = Wait-ProxyRedirect -Port $ProxyPortB -Name 'proxyB-rollback' -ExpectedLocationPart 'course=1' -ExpectedVersion $v1
    $rollbackMs = [math]::Round(((Get-Date).ToUniversalTime() - $rollbackStarted).TotalMilliseconds)
    $activeAfterRollback = Invoke-Api -Method 'GET' -Path "/api/v1/environments/$EnvId/publish/active" -Token $token
    Assert-Condition ([int]$activeAfterRollback.Body.version -eq $v1) 'Active version does not match rolled-back version.'
    Add-Step 'rollback-to-v1-propagated' @{
        version = $v1
        proxyAElapsedMs = $waitA.ElapsedMs
        proxyBElapsedMs = $waitB.ElapsedMs
        endToEndMs = $rollbackMs
        location = $waitA.Location
    }

    # Publish forward after rollback to prove history remains usable.
    $updateResp2 = Invoke-Api -Method 'PUT' -Path "/api/v1/environments/$EnvId/links/$linkId" -Token $token -Headers @{ 'If-Match' = $etag } -Body @{ destinationUrl = 'http://dest.ha.test:5199/landing?course=3' }
    $etag = $updateResp2.Body.etag
    $v3 = Publish-AndWait -ExpectedVersion 3 -ExpectedLocationPart 'course=3' -Label 'publish-after-rollback-v3-propagated'

    # Control-plane outage: both proxies must keep serving their LKG snapshot.
    Stop-ProcessQuiet $mgmtProc
    Start-Sleep -Seconds 2
    $outageResponses = @()
    foreach ($port in @($ProxyPortA, $ProxyPortB)) {
        for ($i = 0; $i -lt 3; $i++) {
            $r = Get-LinkResponse -Port $port
            Assert-Condition ($r.Status -eq 302 -and $r.Location -like '*course=3*') "Proxy $port failed during control-plane outage: $($r | ConvertTo-Json -Compress)"
            $outageResponses += [pscustomobject]@{ port = $port; status = $r.Status; location = $r.Location }
            Start-Sleep -Milliseconds 100
        }
    }
    $apiDown = $false
    try {
        Invoke-WebRequest -Uri "http://127.0.0.1:$ApiPort/health/live" -UseBasicParsing -TimeoutSec 2 | Out-Null
    }
    catch { $apiDown = $true }
    Assert-Condition $apiDown 'Management API was expected to be unreachable during simulated outage.'
    Add-Step 'control-plane-outage-proxies-continue-serving' @{ requests = $outageResponses.Count; proxyVersions = @($v3, $v3) }

    # Restart proxy A while the control plane is still down: it must boot from its LKG file.
    Stop-ProcessQuiet $proxyA
    Start-Sleep -Milliseconds 800
    $script:ProxyGeneration['A'] = 2
    $proxyA = Get-ProxyProcess 'A' $ProxyPortA $NodeAId 'dev-node-key-change-me'
    if (-not (Wait-Http -Url "http://127.0.0.1:$ProxyPortA/health/live" -TimeoutSeconds 60)) { throw 'Proxy A did not restart live during control-plane outage.' }
    $lkgBoot = Wait-ProxyRedirect -Port $ProxyPortA -Name 'proxyA-lkg-boot' -ExpectedLocationPart 'course=3' -ExpectedVersion $v3 -TimeoutSeconds 20
    Add-Step 'node-restart-from-lkg-without-control-plane' @{ version = $lkgBoot.SnapshotVersion; elapsedMs = $lkgBoot.ElapsedMs; location = $lkgBoot.Location }

    # Restart Management API (same SQL DB) and verify node reconnection and new publish.
    $script:ManagementGeneration = 2
    $mgmtProc = Get-ManagementProcess
    if (-not (Wait-Http -Url "http://127.0.0.1:$ApiPort/health/ready" -TimeoutSeconds 60)) { throw 'Management API did not restart ready on the existing database.' }
    $login2 = Invoke-Api -Method 'POST' -Path '/api/v1/auth/login' -Body @{ username = 'admin@tara.local'; password = 'Admin123!' }
    $token = $login2.Body.accessToken
    $linkGet = Invoke-Api -Method 'GET' -Path "/api/v1/environments/$EnvId/links/$linkId" -Token $token
    $etag = $linkGet.Body.etag
    $updateResp3 = Invoke-Api -Method 'PUT' -Path "/api/v1/environments/$EnvId/links/$linkId" -Token $token -Headers @{ 'If-Match' = $etag } -Body @{ destinationUrl = 'http://dest.ha.test:5199/landing?course=4' }
    $etag = $updateResp3.Body.etag
    $v4 = Publish-AndWait -ExpectedVersion 4 -ExpectedLocationPart 'course=4' -Label 'control-plane-restart-publish-v4-propagated'

    # Node failure: stop proxy B, proxy A must keep serving.
    Stop-ProcessQuiet $proxyB
    Start-Sleep -Seconds 1
    $duringBOutage = Get-LinkResponse -Port $ProxyPortA
    Assert-Condition ($duringBOutage.Status -eq 302 -and $duringBOutage.Location -like '*course=4*') 'Proxy A failed while proxy B was down.'
    $nodeList = Invoke-Api -Method 'GET' -Path "/api/v1/environments/$EnvId/nodes" -Token $token
    $nodeB = @($nodeList.Body | Where-Object { $_.id -eq $NodeBId }) | Select-Object -First 1
    Assert-Condition ($null -ne $nodeB) 'Proxy B was not listed after registration/failure.'
    Add-Step 'node-failure-single-node-survives' @{ survivingPort = $ProxyPortA; status = $duringBOutage.Status; location = $duringBOutage.Location; stoppedNode = $NodeBId }

    # Restart proxy B and ensure it catches up from snapshot API.
    $script:ProxyGeneration['B'] = 2
    $proxyB = Get-ProxyProcess 'B' $ProxyPortB $NodeBId $NodeBKey
    if (-not (Wait-Http -Url "http://127.0.0.1:$ProxyPortB/health/live" -TimeoutSeconds 60)) { throw 'Proxy B did not restart live.' }
    $caughtUp = Wait-ProxyRedirect -Port $ProxyPortB -Name 'proxyB-restart' -ExpectedLocationPart 'course=4' -ExpectedVersion $v4
    Add-Step 'node-restart-catches-up-latest-snapshot' @{ version = $caughtUp.SnapshotVersion; elapsedMs = $caughtUp.ElapsedMs; location = $caughtUp.Location }

    # Invalid snapshot rejection: tamper with B's links.json so checksum fails; resolver must keep last valid version.
    $lkgB = Get-LkgFiles 'B'
    $validJson = Get-Content -LiteralPath $lkgB.Links -Raw -Encoding UTF8
    $tampered = $validJson.Replace('course=4', 'course=999')
    Assert-Condition ($tampered -ne $validJson) 'Could not create tampered snapshot payload.'
    $beforeTamper = Invoke-RestMethod -Uri "http://127.0.0.1:$ProxyPortB/health/details" -TimeoutSec 5
    [System.IO.File]::WriteAllText($lkgB.Links, $tampered, $Utf8NoBom)
    Start-Sleep -Seconds 2
    $afterTamper = Invoke-RestMethod -Uri "http://127.0.0.1:$ProxyPortB/health/details" -TimeoutSec 5
    $servedAfterTamper = Get-LinkResponse -Port $ProxyPortB
    Assert-Condition ([int]$afterTamper.link.snapshotVersion -eq [int]$beforeTamper.link.snapshotVersion) 'Invalid snapshot changed active resolver version.'
    Assert-Condition ($afterTamper.link.snapshotValid -eq $true) 'Resolver lost valid snapshot after invalid file was written.'
    Assert-Condition ($servedAfterTamper.Status -eq 302 -and $servedAfterTamper.Location -like '*course=4*') 'Tampered snapshot was served; expected previous valid snapshot to be retained.'
    $rejectedLog = Select-String -Path (Join-Path $Artifacts "proxy-B-$($script:ProxyGeneration['B']).log") -Pattern 'Link snapshot rejected' -ErrorAction SilentlyContinue | Select-Object -First 1
    Assert-Condition ($null -ne $rejectedLog) 'Proxy log does not contain snapshot rejection warning.'
    # Restore a valid LKG file so the directory remains bootable.
    [System.IO.File]::WriteAllText($lkgB.Links, $validJson, $Utf8NoBom)
    Start-Sleep -Seconds 1
    $afterRestore = Get-LinkResponse -Port $ProxyPortB
    Assert-Condition ($afterRestore.Status -eq 302 -and $afterRestore.Location -like '*course=4*') 'Proxy B did not remain healthy after restoring valid LKG.'
    Add-Step 'invalid-snapshot-rejected-and-lkg-retained' @{
        version = [int]$afterTamper.link.snapshotVersion
        snapshotValid = $afterTamper.link.snapshotValid
        servedLocation = $servedAfterTamper.Location
        logWarning = $rejectedLog.Line.Trim()
    }

    $summary = [ordered]@{
        runId = $RunId
        completedUtc = [DateTime]::UtcNow.ToString('o')
        database = $DbName
        processes = @{ managementApi = $ApiPort; proxyA = $ProxyPortA; proxyB = $ProxyPortB }
        versions = @{ v1 = $v1; v2 = $v2; rollbackTo = $v1; v3 = $v3; v4 = $v4 }
        steps = $script:Steps
        result = 'Passed'
    }
    Write-JsonFile (Join-Path $Artifacts 'ha-summary.json') $summary
    Write-Host "[PASS] TARA Link L1.1 HA lab completed. Summary: $(Join-Path $Artifacts 'ha-summary.json')"
}
finally {
    foreach ($proc in $script:Processes) { Stop-ProcessQuiet $proc }
    Stop-PortListeners @($ApiPort, $ProxyPortA, $ProxyPortB)
    Start-Sleep -Milliseconds 500
    try {
        & sqlcmd -S '(localdb)\mssqllocaldb' -d master -E -Q "IF DB_ID('$DbName') IS NOT NULL BEGIN ALTER DATABASE [$DbName] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$DbName]; END" | Out-Null
    }
    catch { }
    Remove-Item -LiteralPath $WorkDir -Recurse -Force -ErrorAction SilentlyContinue
}
