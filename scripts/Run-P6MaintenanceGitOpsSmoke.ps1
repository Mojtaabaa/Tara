#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$envId = '11111111-1111-1111-1111-111111111101'
$apiBase = 'http://127.0.0.1:5116/api/v1'
$sandbox = Join-Path $Root 'sandbox'

Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

function Invoke-StatusCode([string] $Method, [string] $Uri, [hashtable] $Headers = @{}) {
    $args = @('-s', '-o', 'NUL', '-w', '%{http_code}', '-X', $Method, $Uri)
    if ($Headers.Authorization) { $args += @('-H', "Authorization: $($Headers.Authorization)") }
    return [int](curl.exe @args)
}

dotnet build "$Root\src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj" -c Release | Out-Null
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:TARA_SANDBOX_ROOT = $sandbox
$env:Tara__UseInMemoryDatabase = 'true'
$env:Tara__InMemoryDatabaseName = "tara-p6-maint-$([Guid]::NewGuid().ToString('N'))"
$env:Tara__Pilot__SeedDefaults = 'true'

$api = Start-Process dotnet -ArgumentList @(
    'run', '--project', (Join-Path $Root 'src\ControlPlane\TARA.Management.API'),
    '--launch-profile', 'http', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden -WorkingDirectory $Root

function Wait-Api {
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep 1
        if ((Invoke-StatusCode GET 'http://127.0.0.1:5116/health/live') -eq 200) { return $true }
    }
    return $false
}

try {
    if (-not (Wait-Api)) { throw 'API not live' }
    $login = Invoke-RestMethod -Method Post -Uri "$apiBase/auth/login" -ContentType 'application/json' `
        -Body (@{ username = 'admin@tara.local'; password = 'Admin123!' } | ConvertTo-Json -Compress)
    $headers = @{ Authorization = "Bearer $($login.accessToken)" }

    $seed = Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/publish/snapshot" -Headers $headers
    if (-not $seed.version) { throw 'Initial publish required for gitops export' }
    Write-Host "[PASS] seed publish v$($seed.version)"

    $gitops = Invoke-RestMethod -Uri "$apiBase/environments/$envId/publish/active/gitops" -Headers $headers
    if (-not $gitops.version -or -not $gitops.sha256) { throw 'GitOps export missing version' }
    Write-Host '[PASS] gitops active snapshot export'

    $start = (Get-Date).ToUniversalTime().AddMinutes(-1).ToString('o')
    $end = (Get-Date).ToUniversalTime().AddHours(1).ToString('o')
    $window = Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/maintenance/windows" -Headers $headers `
        -ContentType 'application/json' -Body (@{ startsUtc = $start; endsUtc = $end; reason = 'smoke' } | ConvertTo-Json -Compress)
    $status = Invoke-RestMethod -Uri "$apiBase/environments/$envId/maintenance/status" -Headers $headers
    if (-not $status.inMaintenance) { throw 'Expected inMaintenance=true' }

    $blocked = Invoke-StatusCode POST "$apiBase/environments/$envId/publish/snapshot" $headers
    if ($blocked -ne 503) { throw "Publish should be 503 during maintenance, got $blocked" }
    Write-Host '[PASS] publish blocked in maintenance'

    Invoke-RestMethod -Method Delete -Uri "$apiBase/environments/$envId/maintenance/windows/$($window.id)" -Headers $headers | Out-Null
    $ok = Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/publish/snapshot" -Headers $headers
    if (-not $ok.version) { throw 'Publish after maintenance failed' }
    Write-Host "[PASS] publish after maintenance v$($ok.version)"
}
finally {
    Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__UseInMemoryDatabase -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__InMemoryDatabaseName -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__Pilot__SeedDefaults -ErrorAction SilentlyContinue
}

Write-Host 'P6 maintenance + gitops smoke finished.'