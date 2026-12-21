#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent

dotnet build "$Root\TARA.slnx" -c Release | Out-Null
$m1 = Start-Process dotnet -ArgumentList @('run', '--project', "$Root\poc\TARA.Poc.MockBackend", '--launch-profile', 'mock-1', '--no-build', '-c', 'Release') -PassThru -WindowStyle Hidden
$m2 = Start-Process dotnet -ArgumentList @('run', '--project', "$Root\poc\TARA.Poc.MockBackend", '--launch-profile', 'mock-2', '--no-build', '-c', 'Release') -PassThru -WindowStyle Hidden
$env:TARA_SANDBOX_ROOT = Join-Path $Root 'sandbox'
$proxy = Start-Process dotnet -ArgumentList @('run', '--project', "$Root\src\DataPlane\TARA.Proxy.Host", '--launch-profile', 'proxy-dev', '--no-build', '-c', 'Release') -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 10

$jar = Join-Path $env:TEMP "tara-affinity-$([Guid]::NewGuid().ToString('N')).txt"
try {
    $first = curl.exe -s -c $jar http://127.0.0.1:5081/lb/affinity/api/ping | ConvertFrom-Json
    $second = curl.exe -s -b $jar http://127.0.0.1:5081/lb/affinity/api/ping | ConvertFrom-Json
    if ($first.instanceId -ne $second.instanceId) {
        throw "Session affinity failed: $($first.instanceId) vs $($second.instanceId)"
    }
    Write-Host "[PASS] affinity sticky $($first.instanceId) (TC-P1-09)"
}
finally {
    Remove-Item $jar -ErrorAction SilentlyContinue
    Stop-Process -Id $proxy.Id, $m1.Id, $m2.Id -Force -ErrorAction SilentlyContinue
}