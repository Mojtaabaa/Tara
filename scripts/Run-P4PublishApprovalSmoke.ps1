#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$envId = '11111111-1111-1111-1111-111111111101'
$apiBase = 'http://127.0.0.1:5116/api/v1'
$sandbox = Join-Path $Root 'sandbox'

Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

function Invoke-StatusCode {
    param([string] $Method, [string] $Uri, [hashtable] $Headers = @{})
    $args = @('-s', '-o', 'NUL', '-w', '%{http_code}', '-X', $Method, $Uri)
    if ($Headers.Authorization) {
        $args += @('-H', "Authorization: $($Headers.Authorization)")
    }
    if ($Headers.'X-Tara-Approval-Id') {
        $args += @('-H', "X-Tara-Approval-Id: $($Headers.'X-Tara-Approval-Id')")
    }
    return [int](curl.exe @args)
}

dotnet build "$Root\src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj" -c Release | Out-Null
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:TARA_SANDBOX_ROOT = $sandbox
$env:Tara__UseInMemoryDatabase = 'true'
$env:Tara__InMemoryDatabaseName = "tara-p4-approval-$([Guid]::NewGuid().ToString('N'))"
$env:Tara__Pilot__SeedDefaults = 'true'
$env:Tara__Smoke__ProductionApproval = 'true'

$api = Start-Process dotnet -ArgumentList @(
    'run', '--project', (Join-Path $Root 'src\ControlPlane\TARA.Management.API'),
    '--launch-profile', 'http', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden -WorkingDirectory $Root

function Wait-Api {
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep 1
        if ((Invoke-StatusCode -Method GET -Uri 'http://127.0.0.1:5116/health/live') -eq 200) { return $true }
    }
    return $false
}

try {
    if (-not (Wait-Api)) { throw 'API not live' }
    $login = Invoke-RestMethod -Method Post -Uri "$apiBase/auth/login" -ContentType 'application/json' `
        -Body (@{ username = 'admin@tara.local'; password = 'Admin123!' } | ConvertTo-Json -Compress)
    $token = $login.accessToken
    $headers = @{ Authorization = "Bearer $token" }

    $blocked = Invoke-StatusCode -Method POST -Uri "$apiBase/environments/$envId/publish/snapshot" -Headers $headers
    if ($blocked -ne 428) { throw "Expected 428 without approval, got $blocked" }
    Write-Host '[PASS] production publish blocked without approval (428)'

    $approval = Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/publish/approvals" -Headers $headers
    $approvalId = $approval.approvalId
    if (-not $approvalId) { $approvalId = $approval.ApprovalId }
    if (-not $approvalId) { throw 'Missing approvalId' }
    $pubHeaders = @{
        Authorization        = "Bearer $token"
        'X-Tara-Approval-Id' = $approvalId
    }
    $pub = Invoke-RestMethod -Method Post -Uri "$apiBase/environments/$envId/publish/snapshot" -Headers $pubHeaders
    $version = $pub.version
    if (-not $version) { $version = $pub.Version }
    if (-not $version) { throw 'Publish with approval failed' }
    Write-Host "[PASS] production publish with approval version=$version"

    $reused = Invoke-StatusCode -Method POST -Uri "$apiBase/environments/$envId/publish/snapshot" -Headers $pubHeaders
    if ($reused -ne 428) { throw "Reused approval should be 428, got $reused" }
    Write-Host '[PASS] approval single-use enforced'
}
finally {
    Stop-Process -Id $api.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Management.API -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__UseInMemoryDatabase -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__InMemoryDatabaseName -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__Pilot__SeedDefaults -ErrorAction SilentlyContinue
    Remove-Item Env:\Tara__Smoke__ProductionApproval -ErrorAction SilentlyContinue
}

Write-Host 'P4 publish approval smoke finished.'