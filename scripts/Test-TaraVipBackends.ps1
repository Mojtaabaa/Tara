#Requires -Version 5.1
<#
.SYNOPSIS
    P2-01 production check — VIP responds; each backend /health/ready is reachable (pre-LB validation).
.EXAMPLE
    .\Test-TaraVipBackends.ps1 -VipBaseUrl 'https://tara.contoso.local' `
        -BackendHealthUrls @('http://10.0.1.11:5080/health/ready','http://10.0.1.12:5080/health/ready')
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $VipBaseUrl,
    [Parameter(Mandatory)]
    [string[]] $BackendHealthUrls,
    [string] $VipProbePath = '/health/live'
)

$ErrorActionPreference = 'Stop'

function Get-HttpCode([string] $Url) {
    return [int](curl.exe -s -o NUL -w '%{http_code}' $Url)
}

$vipUrl = ($VipBaseUrl.TrimEnd('/') + $VipProbePath)
$vipCode = Get-HttpCode $vipUrl
if ($vipCode -ne 200) {
    throw "VIP probe failed: $vipUrl returned HTTP $vipCode (expected 200)"
}
Write-Host "[PASS] VIP $vipUrl -> $vipCode"

foreach ($backend in $BackendHealthUrls) {
    $code = Get-HttpCode $backend
    if ($code -ne 200) {
        throw "Backend not ready: $backend returned HTTP $code (expected 200)"
    }
    Write-Host "[PASS] backend $backend -> $code"
}

Write-Host 'P2-01 VIP/backend validation finished.'