#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent

dotnet build "$Root\TARA.slnx" -c Release | Out-Null
$mock = Start-Process dotnet -ArgumentList @(
    'run', '--project', "$Root\poc\TARA.Poc.MockBackend",
    '--launch-profile', 'mock-1', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden
$env:TARA_SANDBOX_ROOT = Join-Path $Root 'sandbox'
$proxy = Start-Process dotnet -ArgumentList @(
    'run', '--project', "$Root\src\DataPlane\TARA.Proxy.Host",
    '--launch-profile', 'proxy-dev', '--no-build', '-c', 'Release'
) -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 8

try {
    $live = (curl.exe -s -o NUL -w '%{http_code}' http://127.0.0.1:5081/health/live)
    if ($live -ne '200') { throw "proxy live expected 200 got $live" }
    Write-Host "[PASS] proxy live"
    Write-Host "[MANUAL] WebSocket: connect ws://127.0.0.1:5081/ws and expect echo:mock-1:<payload> (TC-P1-08)"
}
finally {
    Stop-Process -Id $proxy.Id, $mock.Id -Force -ErrorAction SilentlyContinue
}