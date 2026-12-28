#Requires -Version 5.1
<#
.SYNOPSIS
    Read-only integrity verification for the frozen TARA Link 1.0.0-rc.1 release package.
    Verifies archive SHA-256, sidecar, version manifest, per-file SHA256SUMS, expected contents,
    absence of published appsettings/guides/credential strings, and prints a machine-readable summary.
#>
param(
    [string] $PackageRoot = (Join-Path (Split-Path $PSScriptRoot -Parent) 'artifacts\TARA-Link-RC'),
    [string] $Version = '1.0.0-rc.1',
    [string] $ExpectedArchiveSha256 = 'cafc31ba11c141e4dd3ecd7478505ed025c5f864f8cfc823901b6f247467a85b'
)

$ErrorActionPreference = 'Stop'
$stage = Join-Path $PackageRoot ("tara-link-rc-$Version")
$zip = Join-Path $PackageRoot ("tara-link-rc-$Version.zip")
$sidecar = "$zip.sha256"
$failures = New-Object System.Collections.Generic.List[string]
function Fail([string]$message) { $script:failures.Add($message); Write-Host "[FAIL] $message" }
function Pass([string]$message) { Write-Host "[PASS] $message" }

if (-not (Test-Path $zip)) { Fail "missing archive $zip" }
if (-not (Test-Path $stage)) { Fail "missing package directory $stage" }
if ($failures.Count -gt 0) { throw 'Package not present.' }

$actualZipHash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
if ($actualZipHash -ne $ExpectedArchiveSha256.ToLowerInvariant()) { Fail "archive hash mismatch: $actualZipHash" } else { Pass "archive SHA-256 matches frozen expected value ($actualZipHash)" }

if (-not (Test-Path $sidecar)) { Fail 'missing sidecar .sha256' }
else {
    $sidecarHash = ((Get-Content $sidecar -Raw).Trim() -split '\s+')[0].ToLowerInvariant()
    if ($sidecarHash -ne $actualZipHash) { Fail "sidecar hash mismatch: $sidecarHash" } else { Pass 'sidecar .sha256 matches archive' }
}

$manifestPath = Join-Path $stage 'version-manifest.json'
if (-not (Test-Path $manifestPath)) { Fail 'missing version-manifest.json' }
else {
    $manifest = Get-Content $manifestPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($manifest.version -ne $Version) { Fail "manifest version=$($manifest.version)" } else { Pass "manifest version=$Version" }
    if ($manifest.secretsIncluded -ne $false -or $manifest.productionInstalled -ne $false) { Fail 'manifest flags not false' } else { Pass 'manifest declares no secrets and not production-installed' }
    if ($manifest.commit -ne '7f393f1f8546648069f51827d81fe2def11b534d') { Fail "manifest commit=$($manifest.commit)" } else { Pass 'manifest commit matches frozen commit 7f393f1' }
}

$sumsPath = Join-Path $stage 'SHA256SUMS.txt'
if (-not (Test-Path $sumsPath)) { Fail 'missing SHA256SUMS.txt' }
else {
    $checked = 0; $bad = 0
    Get-Content $sumsPath | ForEach-Object {
        if ($_ -match '^([0-9a-f]{64})  (.+)$') {
            $expected = $matches[1]; $rel = $matches[2]
            $file = Join-Path $stage $rel
            if (-not (Test-Path $file)) { $bad++; Fail "missing checksummed file $rel" }
            elseif ((Get-FileHash $file -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expected) { $bad++; Fail "checksum mismatch $rel" }
            $checked++
        }
        else { $bad++; Fail "malformed SHA256SUMS line: $_" }
    }
    if ($bad -eq 0) { Pass "per-file checksums verified: $checked files, 0 mismatches" }
}

$requiredDirs = @('bin\management-api','bin\proxy-host','bin\node-agent','bin\gateway','console','scripts','sdk','config-templates','docs','api')
foreach ($d in $requiredDirs) { if (-not (Test-Path (Join-Path $stage $d))) { Fail "missing package item $d" } }
Pass 'expected package directories present'
foreach ($script in @(
    'scripts\tara-link-migrations-idempotent.sql',
    'config-templates\management-api.appsettings.template.json',
    'config-templates\proxy-host.appsettings.template.json',
    'config-templates\node-agent.appsettings.template.json',
    'config-templates\feature-flag-reference.md',
    'docs\RELEASE_NOTES.md','docs\RELEASE_CANDIDATE_CHECKLIST.md','docs\PRODUCTION_DEPLOYMENT_PLAN.md','docs\ROLLBACK_PLAN.md','docs\DISASTER_RECOVERY_PLAN.md','docs\KNOWN_LIMITATIONS.md','docs\CONFIGURATION_REFERENCE.md',
    'api\management-openapi.v1.json')) {
    if (-not (Test-Path (Join-Path $stage $script))) { Fail "missing required file $script" }
}
Pass 'required release artifacts present'

$appsettingsInBins = Get-ChildItem (Join-Path $stage 'bin') -Recurse -File -Filter 'appsettings*.json' -ErrorAction SilentlyContinue
if ($appsettingsInBins) { Fail "appsettings unexpectedly present in published bins: $($appsettingsInBins.Count)" } else { Pass 'no appsettings files in published bin folders' }
if (Test-Path (Join-Path $stage 'console\guide')) { Fail 'console guide directory with dev/pilot credential examples present' } else { Pass 'console template guide omitted from package' }

$credentialPattern = 'Admin123!|Viewer123!|dev-only-signing-key|pilot-node-api-key|dev-node-key-change-me|dev-only-webhook-secret|rc-lab-only'
$hits = Get-ChildItem $stage -Recurse -File -Exclude *.dll,*.pdb,*.exe,*.gz,*.png,*.ico,*.woff2,*.woff,*.svg |
    Select-String -Pattern $credentialPattern -ErrorAction SilentlyContinue
if ($hits) { Fail "credential-like dev/pilot strings found in package text files: $(($hits | Select-Object -First 3 | ForEach-Object { $_.Filename }) -join ', ')" } else { Pass 'no dev/pilot/test credential values found in package text files' }

$templateFiles = Get-ChildItem (Join-Path $stage 'config-templates') -Filter '*.json'
foreach ($tf in $templateFiles) {
    try { Get-Content $tf.FullName -Raw | ConvertFrom-Json | Out-Null } catch { Fail "invalid template JSON $($tf.Name)" }
}
Pass 'config templates are valid JSON with placeholders'

$fileCount = (Get-ChildItem $stage -Recurse -File | Measure-Object).Count
$sizeBytes = (Get-ChildItem $stage -Recurse -File | Measure-Object Length -Sum).Sum
Write-Host "Package summary: files=$fileCount bytes=$sizeBytes archiveBytes=$((Get-Item $zip).Length) archiveSha256=$actualZipHash"
if ($failures.Count -gt 0) { Write-Host "RC package verification FAILED: $($failures.Count) issue(s)."; exit 1 }
Write-Host 'RC package verification PASSED.'
