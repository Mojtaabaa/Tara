#Requires -Version 5.1
<#
.SYNOPSIS
    P3 gateway smoke — API key auth on route path-service-b; 401 without key, 200 with X-Api-Key.
#>
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'Tara-SmokeGatewayLkg.ps1')
$devKey = 'dev-gateway-key'
$salt = 'dev-gateway-salt'

function Get-GatewayKeyHash {
    param([string]$Key, [string]$Salt)
    $bytes = [Text.Encoding]::UTF8.GetBytes($Salt + $Key)
    $hash = [System.Security.Cryptography.SHA256]::Create().ComputeHash($bytes)
    return ([System.BitConverter]::ToString($hash)).Replace('-', '').ToLowerInvariant()
}

$hash = Get-GatewayKeyHash -Key $devKey -Salt $salt
$sandbox = Join-Path $Root 'sandbox'
$devSettings = Join-Path $sandbox 'TARA.Proxy.Host\appsettings.Development.json'
$settingsText = Get-Content -LiteralPath $devSettings -Raw
$patched = $settingsText.Replace('"KeyHash": "PLACEHOLDER"', "`"KeyHash`": `"$hash`"")
Set-Content -LiteralPath $devSettings -Value $patched -Encoding UTF8 -NoNewline

dotnet build "$Root\TARA.slnx" -c Release | Out-Null

Get-Process TARA.Proxy.Host, TARA.Poc.MockBackend -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

$gwBackup = Hide-TaraGatewayLkgForSmoke -SandboxRoot $sandbox

$mock2 = Start-Process dotnet -ArgumentList @(
    'run', '--project', "$Root\poc\TARA.Poc.MockBackend",
    '--launch-profile', 'mock-2', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 5

$env:TARA_SANDBOX_ROOT = $sandbox
$proxy = Start-Process dotnet -ArgumentList @(
    'run', '--project', "$Root\src\DataPlane\TARA.Proxy.Host",
    '--launch-profile', 'proxy-dev', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 12

function Get-Code([string]$Url, [string[]]$Headers = @()) {
    $args = @('-s', '-o', 'NUL', '-w', '%{http_code}')
    foreach ($h in $Headers) { $args += @('-H', $h) }
    $args += $Url
    return [int](curl.exe @args)
}

$pingUrl = 'http://127.0.0.1:5081/service-b/api/ping'
try {
    $noAuth = Get-Code $pingUrl
    if ($noAuth -ne 401) { throw "Expected 401 without API key, got $noAuth" }
    Write-Host '[PASS] 401 without API key'

    $withKey = Get-Code $pingUrl @("X-Api-Key: $devKey")
    if ($withKey -ne 200) { throw "Expected 200 with API key, got $withKey" }
    Write-Host '[PASS] 200 with X-Api-Key'

    $securityHeaders = curl.exe -s -D - -o NUL $pingUrl -H "X-Api-Key: $devKey" | Select-String 'X-Content-Type-Options'
    if (-not $securityHeaders) { throw 'Security headers missing' }
    Write-Host '[PASS] security headers present'
}
finally {
    $settingsText.Replace("`"KeyHash`": `"$hash`"", '"KeyHash": "PLACEHOLDER"') | Set-Content -LiteralPath $devSettings -Encoding UTF8 -NoNewline
    Restore-TaraGatewayLkgForSmoke -SandboxRoot $sandbox -BackupPath $gwBackup
    Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue
    Stop-Process -Id $proxy.Id, $mock2.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Proxy.Host, TARA.Poc.MockBackend -ErrorAction SilentlyContinue | Stop-Process -Force
}

Write-Host 'P3 gateway smoke finished.'