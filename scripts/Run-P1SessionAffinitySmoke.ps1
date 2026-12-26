#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent

Get-Process TARA.Proxy.Host, TARA.Poc.MockBackend -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 2

dotnet build "$Root\TARA.slnx" -c Release | Out-Null
$m1 = Start-Process dotnet -ArgumentList @('run', '--project', "$Root\poc\TARA.Poc.MockBackend", '--launch-profile', 'mock-1', '--no-build', '-c', 'Release') -PassThru -WindowStyle Hidden
$m2 = Start-Process dotnet -ArgumentList @('run', '--project', "$Root\poc\TARA.Poc.MockBackend", '--launch-profile', 'mock-2', '--no-build', '-c', 'Release') -PassThru -WindowStyle Hidden
$previousSandbox = $env:TARA_SANDBOX_ROOT
$env:TARA_SANDBOX_ROOT = Join-Path $Root 'sandbox'
$proxy = Start-Process dotnet -ArgumentList @('run', '--project', "$Root\src\DataPlane\TARA.Proxy.Host", '--launch-profile', 'proxy-dev', '--no-build', '-c', 'Release') -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 12

$url = 'http://127.0.0.1:5081/lb/affinity/api/ping'
$passed = $false
$lastError = $null

try {
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        $jar = Join-Path $env:TEMP "tara-affinity-$([Guid]::NewGuid().ToString('N')).txt"
        try {
            $first = curl.exe -s -c $jar $url | ConvertFrom-Json
            $second = curl.exe -s -b $jar $url | ConvertFrom-Json
            if ($first.instanceId -eq $second.instanceId) {
                Write-Host "[PASS] affinity sticky $($first.instanceId) (TC-P1-09, attempt $attempt)"
                $passed = $true
                break
            }
            $lastError = "Session affinity failed: $($first.instanceId) vs $($second.instanceId)"
            Start-Sleep -Seconds 2
        }
        finally {
            Remove-Item $jar -ErrorAction SilentlyContinue
        }
    }
    if (-not $passed) { throw $lastError }
}
finally {
    if ($null -ne $previousSandbox) { $env:TARA_SANDBOX_ROOT = $previousSandbox } else { Remove-Item Env:\TARA_SANDBOX_ROOT -ErrorAction SilentlyContinue }
    Stop-Process -Id $proxy.Id, $m1.Id, $m2.Id -Force -ErrorAction SilentlyContinue
    Get-Process TARA.Proxy.Host, TARA.Poc.MockBackend -ErrorAction SilentlyContinue | Stop-Process -Force
}