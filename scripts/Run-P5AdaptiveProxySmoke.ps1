#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$envId = '11111111-1111-1111-1111-111111111101'
$apiBase = 'http://127.0.0.1:5116/api/v1'
$sandbox = Join-Path $Root 'sandbox'
$devKey = 'dev-gateway-key'

function Get-GatewayKeyHash([string]$Key, [string]$Salt) {
    $bytes = [Text.Encoding]::UTF8.GetBytes($Salt + $Key)
    $hash = [System.Security.Cryptography.SHA256]::Create().ComputeHash($bytes)
    return ([System.BitConverter]::ToString($hash)).Replace('-', '').ToLowerInvariant()
}

$hash = Get-GatewayKeyHash $devKey 'dev-gateway-salt'
$devSettings = Join-Path $sandbox 'TARA.Proxy.Host\appsettings.Development.json'
(Get-Content $devSettings -Raw).Replace('"KeyHash": "PLACEHOLDER"', "`"KeyHash`": `"$hash`"") | Set-Content $devSettings -Encoding UTF8 -NoNewline

dotnet build "$Root\TARA.slnx" -c Release | Out-Null
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:TARA_SANDBOX_ROOT = $sandbox

$mock2 = Start-Process dotnet -ArgumentList @('run', '--project', "$Root\poc\TARA.Poc.MockBackend", '--launch-profile', 'mock-2', '--no-build', '-c', 'Release') -PassThru -WindowStyle Hidden
$api = Start-Process dotnet -ArgumentList @('run', '--project', "$Root\src\ControlPlane\TARA.Management.API", '--launch-profile', 'http', '--no-build', '-c', 'Release') -PassThru -WindowStyle Hidden -WorkingDirectory $Root
$proxy = Start-Process dotnet -ArgumentList @('run', '--project', "$Root\src\DataPlane\TARA.Proxy.Host", '--launch-profile', 'proxy-dev', '--no-build', '-c', 'Release') -PassThru -WindowStyle Hidden -WorkingDirectory $Root

function Wait-Live([string]$Url, [int]$Sec) {
    for ($i = 0; $i -lt $Sec; $i++) {
        Start-Sleep 1
        if ([int](curl.exe -s -o NUL -w '%{http_code}' $Url) -eq 200) { return $true }
    }
    return $false
}

try {
    if (-not (Wait-Live 'http://127.0.0.1:5116/health/live' 45)) { throw 'API not live' }
    if (-not (Wait-Live 'http://127.0.0.1:5081/health/live' 45)) { throw 'Proxy not live' }

    $login = Invoke-RestMethod -Method Post -Uri "$apiBase/auth/login" -ContentType 'application/json' `
        -Body (@{ username = 'admin@tara.local'; password = 'Admin123!' } | ConvertTo-Json -Compress)
    $headers = @{ Authorization = "Bearer $($login.accessToken)" }

    Invoke-RestMethod -Method Put -Uri "$apiBase/environments/$envId/intelligence/settings" -Headers $headers `
        -ContentType 'application/json' -Body (@{ adaptiveEnabled = $true; shadowMode = $false } | ConvertTo-Json -Compress) | Out-Null
    Write-Host '[PASS] adaptive intelligence enabled'

    $bundle = Invoke-RestMethod -Uri "$apiBase/environments/$envId/intelligence/runtime-bundle" `
        -Headers @{ 'X-Tara-Intelligence-Key' = 'dev-intelligence-bundle-key' }
    if (-not $bundle.settings.adaptiveEnabled) { throw 'Runtime bundle missing adaptive flag' }
    Write-Host '[PASS] runtime bundle fetch'

    $clusters = Invoke-RestMethod -Uri "$apiBase/environments/$envId/clusters" -Headers $headers
    $clusterId = $clusters[0].id
    $dests = $clusters[0].destinations
    Invoke-RestMethod -Method Put -Uri "$apiBase/environments/$envId/clusters/$clusterId" -Headers $headers `
        -ContentType 'application/json' -Body (@{ policy = 'AdaptiveWeighted'; destinations = $dests; sessionAffinityEnabled = $false } | ConvertTo-Json -Depth 6 -Compress) | Out-Null

    $pub = Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/publish/snapshot" -Headers $headers
    if (-not $pub.version) { throw 'Publish failed' }
    Write-Host "[PASS] published AdaptiveWeighted version=$($pub.version)"

    $ping = 'http://127.0.0.1:5081/service-b/api/ping'
    for ($i = 0; $i -lt 5; $i++) {
        $c = [int](curl.exe -s -o NUL -w '%{http_code}' -H "X-Api-Key: $devKey" $ping)
        if ($c -ne 200) { throw "Adaptive route failed with $c" }
    }
    Write-Host '[PASS] traffic through adaptive cluster'
}
finally {
    Stop-Process -Id $api.Id,$proxy.Id,$mock2.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Management.API,TARA.Proxy.Host,TARA.Poc.MockBackend -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
}

Write-Host 'P5 adaptive proxy smoke finished.'