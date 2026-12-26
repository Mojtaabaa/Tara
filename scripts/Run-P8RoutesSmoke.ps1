#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$envId = '11111111-1111-1111-1111-111111111101'
$apiBase = 'http://127.0.0.1:5116/api/v1'
$sandbox = Join-Path $Root 'sandbox'
$clusterId = 'smoke-p8-cluster'
$routeId = 'smoke-p8-route'

dotnet build "$Root\src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj" -c Release | Out-Null
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:TARA_SANDBOX_ROOT = $sandbox
$env:Tara__UseInMemoryDatabase = 'true'
$env:Tara__Pilot__SeedDefaults = 'false'

$api = Start-Process dotnet -ArgumentList @(
    'run', '--project', (Join-Path $Root 'src\ControlPlane\TARA.Management.API'),
    '--launch-profile', 'http', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden -WorkingDirectory $Root

function Wait-Api {
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep 1
        $c = [int](curl.exe -s -o NUL -w '%{http_code}' 'http://127.0.0.1:5116/health/live')
        if ($c -eq 200) { return $true }
    }
    return $false
}

function Invoke-TaraApi {
    param(
        [string] $Method,
        [string] $Uri,
        [hashtable] $Headers,
        [object] $Body = $null
    )
    $params = @{
        Method      = $Method
        Uri         = $Uri
        Headers     = $Headers
        ContentType = 'application/json'
    }
    if ($null -ne $Body) {
        $params.Body = ($Body | ConvertTo-Json -Compress -Depth 6)
    }
    try {
        return Invoke-RestMethod @params
    }
    catch {
        $detail = $_.ErrorDetails.Message
        if ([string]::IsNullOrWhiteSpace($detail)) { $detail = $_.Exception.Message }
        throw "Tara API $Method $Uri failed: $detail"
    }
}

try {
    if (-not (Wait-Api)) { throw 'API not live' }
    $login = Invoke-RestMethod -Method Post -Uri "$apiBase/auth/login" -ContentType 'application/json' `
        -Body (@{ username = 'admin@tara.local'; password = 'Admin123!' } | ConvertTo-Json -Compress)
    $headers = @{ Authorization = "Bearer $($login.accessToken)" }

    $existing = Invoke-TaraApi -Method Get -Uri "$apiBase/environments/$envId/clusters" -Headers $headers
    if (-not ($existing | Where-Object { $_.id -eq $clusterId })) {
        $clusterJson = @"
{"id":"$clusterId","policy":"RoundRobin","destinations":[{"id":"d1","address":"http://localhost:5999/","weight":1,"enabled":true}]}
"@
        try {
            Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/clusters" -Headers $headers `
                -ContentType 'application/json' -Body $clusterJson | Out-Null
        }
        catch [System.Net.WebException] {
            if ($null -eq $_.Exception.Response -or [int]$_.Exception.Response.StatusCode -ne 409) { throw }
        }
    }

    try {
        Invoke-TaraApi -Method Delete -Uri "$apiBase/environments/$envId/routes/$routeId" -Headers $headers
    }
    catch { }

    $created = Invoke-TaraApi -Method Post -Uri "$apiBase/environments/$envId/routes" -Headers $headers -Body @{
        id        = $routeId
        clusterId = $clusterId
        matchPath = '/smoke-p8'
        order     = 9000
    }
    if ($created.id -ne $routeId) { throw 'create route id mismatch' }

    $fetched = Invoke-TaraApi -Method Get -Uri "$apiBase/environments/$envId/routes/$routeId" -Headers $headers
    if ($fetched.clusterId -ne $clusterId) { throw 'get route cluster mismatch' }

    $updated = Invoke-TaraApi -Method Put -Uri "$apiBase/environments/$envId/routes/$routeId" -Headers $headers -Body @{
        clusterId = $clusterId
        matchPath = '/smoke-p8-v2'
        order     = 9001
    }
    if ($updated.matchPath -notlike '*v2*') { throw 'update route failed' }

    Invoke-TaraApi -Method Delete -Uri "$apiBase/environments/$envId/routes/$routeId" -Headers $headers | Out-Null
    Write-Host '[PASS] routes CRUD smoke-p8-route'
}
finally {
    Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
}

Write-Host 'P8 routes smoke finished.'