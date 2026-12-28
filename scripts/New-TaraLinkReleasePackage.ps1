#Requires -Version 5.1
<#
.SYNOPSIS
    Builds a local TARA Link Release Candidate deployment package (no registry publish, no Production install).
    Package under ignored artifacts/TARA-Link-RC/; contains framework-dependent published hosts, console dist,
    idempotent EF migration script, sanitized config templates, SDK packages, manifest, checksums and release docs.
#>
param(
    [string] $Version = '1.0.0-rc.1',
    [switch] $SkipBuild,
    [switch] $SkipConsole
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path $PSScriptRoot -Parent
$OutRoot = Join-Path $Root 'artifacts\TARA-Link-RC'
$Stage = Join-Path $OutRoot ("tara-link-rc-$Version")
$Node = 'C:\Program Files\nodejs\node.exe'
$Npm = 'C:\Program Files\nodejs\npm.cmd'
if (-not (Test-Path $Node)) { $Node = (Get-Command node.exe).Source }
if (-not (Test-Path $Npm)) { $Npm = 'C:\Program Files\nodejs\npm.cmd' }
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
function Write-Utf8([string]$Path, [string]$Content) {
    New-Item -ItemType Directory -Path (Split-Path $Path -Parent) -Force | Out-Null
    [System.IO.File]::WriteAllText($Path, $Content, $Utf8NoBom)
}

if (Test-Path $Stage) { Remove-Item -Recurse -Force $Stage }
New-Item -ItemType Directory -Path $Stage -Force | Out-Null

if (-not $SkipBuild) {
    dotnet restore (Join-Path $Root 'TARA.slnx') --locked-mode | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'dotnet restore --locked-mode failed' }
    dotnet build (Join-Path $Root 'TARA.slnx') -c Release --no-restore -v minimal | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }
}

$publishProjects = @(
    @{ Name = 'management-api'; Project = 'src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj' },
    @{ Name = 'proxy-host'; Project = 'src\DataPlane\TARA.Proxy.Host\TARA.Proxy.Host.csproj' },
    @{ Name = 'node-agent'; Project = 'src\DataPlane\TARA.Node.Agent\TARA.Node.Agent.csproj' },
    @{ Name = 'gateway'; Project = 'src\DataPlane\TARA.Gateway\TARA.Gateway.csproj' }
)
foreach ($item in $publishProjects) {
    $dest = Join-Path $Stage ("bin\" + $item.Name)
    dotnet publish (Join-Path $Root $item.Project) -c Release --no-restore -o $dest | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "publish failed for $($item.Name)" }
    Get-ChildItem $dest -Filter 'appsettings*.json' -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
}

# Console static distribution
$consoleDir = Join-Path $Root 'src\TARA.Console'
if (-not $SkipConsole) {
    Push-Location $consoleDir
    try {
        & $Node 'node_modules/vite/bin/vite.js' build | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'console build failed' }
    }
    finally { Pop-Location }
}
if (Test-Path (Join-Path $consoleDir 'dist')) {
    Copy-Item (Join-Path $consoleDir 'dist') (Join-Path $Stage 'console') -Recurse -Force
    # Static template guide pages contain development/pilot example credentials; omit from production RC package.
    $guideDir = Join-Path $Stage 'console\guide'
    if (Test-Path $guideDir) { Remove-Item -Recurse -Force $guideDir }
}

# EF idempotent migration script (generated from model; not executed on any database)
$migrationsDir = Join-Path $Stage 'scripts'
New-Item -ItemType Directory -Path $migrationsDir -Force | Out-Null
dotnet ef migrations script --idempotent --project (Join-Path $Root 'src\ControlPlane\TARA.Persistence\TARA.Persistence.csproj') --startup-project (Join-Path $Root 'src\ControlPlane\TARA.Management.API\TARA.Management.API.csproj') --context TaraDbContext --no-build -o (Join-Path $migrationsDir 'tara-link-migrations-idempotent.sql') | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'EF migration script generation failed' }

# SDK local packages (no registry publication)
$sdkDir = Join-Path $Stage 'sdk'
New-Item -ItemType Directory -Path $sdkDir -Force | Out-Null
dotnet pack (Join-Path $Root 'src\Sdk\TARA.Link.Client\TARA.Link.Client.csproj') -c Release --no-restore -o $sdkDir -p:PackageVersion=$Version | Out-Null
if ($LASTEXITCODE -ne 0) { throw 'dotnet pack failed' }
$tsSdk = Join-Path $Root 'sdk\tara-link-js'
$tsc = Join-Path $Root 'src\TARA.Console\node_modules\typescript\bin\tsc'
& $Node $tsc -p (Join-Path $tsSdk 'tsconfig.json')
if ($LASTEXITCODE -ne 0) { throw 'TypeScript SDK build failed' }
Push-Location $tsSdk
try {
    $previousErrorAction = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { & $Npm pack --pack-destination $sdkDir 2>&1 | Out-Null; $npmCode = $LASTEXITCODE }
    finally { $ErrorActionPreference = $previousErrorAction }
    if ($npmCode -ne 0) { throw 'npm pack failed' }
}
finally { Pop-Location }

# Sanitized configuration templates (no real secrets, no development keys)
$configDir = Join-Path $Stage 'config-templates'
$mgmtTemplate = @'
{
  "ConnectionStrings": {
    "TARA_DB": "<CONNECTION_STRING_FROM_SECRET_STORE_OR_ENV>"
  },
  "Kestrel": {
    "Endpoints": {
      "Https": {
        "Url": "https://0.0.0.0:5116",
        "Certificate": { "Path": "<CERTIFICATE_PFX_PATH>", "Password": "<CERTIFICATE_PFX_PASSWORD_FROM_SECRET_STORE>" }
      }
    }
  },
  "Tara": {
    "Jwt": {
      "Issuer": "TARA",
      "Audience": "TARA.Console",
      "NodeAudience": "TARA.Node",
      "SigningKey": "<AT_LEAST_32_CHAR_SECRET_FROM_SECRET_STORE>",
      "ExpiresMinutes": 480,
      "NodeExpiresMinutes": 1440
    },
    "Oidc": { "Enabled": true, "Authority": "<OIDC_AUTHORITY>", "Audience": "<OIDC_AUDIENCE>" },
    "Integrations": {
      "RabbitMq": {
        "Enabled": false,
        "HostName": "<RABBITMQ_HOST>",
        "Port": 5672,
        "VirtualHost": "/",
        "UserName": "<RABBITMQ_USER>",
        "Password": "<RABBITMQ_PASSWORD_FROM_SECRET_STORE>",
        "Exchange": "tara.events",
        "ExchangeType": "topic",
        "RoutingKeyPrefix": "tara"
      },
      "Rasa": {
        "Enabled": false,
        "BaseUrl": "",
        "SendPath": "/api/v1/notifications/send",
        "TimeoutSeconds": 5,
        "AllowPrivateNetwork": false,
        "AllowedPrivateHosts": "",
        "ApiKey": "<RASA_API_KEY_FROM_SECRET_STORE_IF_ENABLED>"
      }
    },
    "Link": {
      "Enabled": false,
      "PublicScheme": "https",
      "Resolver": { "ApiKey": "<LINK_NODE_SHARED_KEY_FROM_SECRET_STORE>" },
      "Analytics": {
        "Enabled": true,
        "IngestApiKey": "<LINK_INGEST_KEY_FROM_SECRET_STORE>",
        "RollupsEnabled": true,
        "RabbitMq": { "Enabled": false }
      },
      "RateLimit": { "AllowFailOpen": false, "Distributed": { "Enabled": false } },
      "Routing": { "Enabled": false, "ExperimentsEnabled": false },
      "Health": { "Enabled": false, "ProbeWorkerEnabled": false },
      "Enterprise": {
        "Enabled": false,
        "PoliciesEnabled": false,
        "ApplicationsEnabled": false,
        "ApiConsumersEnabled": false,
        "WebhooksEnabled": false,
        "CampaignsEnabled": false,
        "ConversionsEnabled": false,
        "NotificationsEnabled": false,
        "ScheduledReportsEnabled": false,
        "DashboardEnabled": false,
        "AutomationEnabled": false
      },
      "Webhooks": {
        "SecretEncryptionKey": "<MIN_24_CHAR_SECRET_FROM_SECRET_STORE>",
        "SecretEncryptionKeyId": "v1",
        "SecretEncryptionPreviousKeys": "",
        "AllowPrivateNetworks": false,
        "WorkerIntervalSeconds": 2,
        "WorkerBatchSize": 20,
        "WorkerLeaseSeconds": 120,
        "CircuitBreakerFailures": 5,
        "CircuitBreakerSeconds": 30
      },
      "Notifications": { "WorkerIntervalSeconds": 2, "WorkerBatchSize": 20, "WorkerLeaseSeconds": 60 },
      "ScheduledReports": { "WorkerIntervalSeconds": 30, "WorkerBatchSize": 10, "WorkerLeaseSeconds": 180 },
      "Automation": {
        "WorkerIntervalSeconds": 300,
        "WorkerLeaseSeconds": 240,
        "ExpiringWindowHours": 72,
        "InactiveDays": 30,
        "ArchiveExpiredAfterDays": 0,
        "AutoQuarantineViolations": false
      },
      "Conversions": { "AttributionWindowDays": 30, "MaxPerVisitorPerHour": 60 }
    }
  }
}
'@
Write-Utf8 (Join-Path $configDir 'management-api.appsettings.template.json') $mgmtTemplate

$proxyTemplate = @'
{
  "Tara": {
    "Node": {
      "Enabled": true,
      "NodeId": "<NODE_GUID>",
      "ApiKey": "<NODE_API_KEY_FROM_SECRET_STORE>",
      "ManagementApiBaseUri": "https://<MANAGEMENT_API_HOST>:5116",
      "HeartbeatIntervalSeconds": 30,
      "SnapshotPollIntervalSeconds": 15
    },
    "CircuitBreaker": { "Enabled": true, "FailureThreshold": 3, "CooldownSeconds": 30 },
    "SafeRetry": { "Enabled": true, "MaxAttempts": 2 },
    "OutlierDetection": { "Enabled": true, "WindowSize": 10, "MinRequestCount": 5, "ErrorRateThreshold": 0.5, "MaxAverageLatencyMs": 0, "EjectionSeconds": 30 },
    "Limits": { "MaxRequestBodyBytes": 10485760, "MaxRequestHeadersTotalBytes": 32768, "RequestTimeoutSeconds": 120, "OutboundConnectTimeoutSeconds": 10 },
    "Link": {
      "ResolverEnabled": true,
      "Analytics": { "Enabled": true, "QueueCapacity": 10000, "BatchSize": 200, "FlushIntervalMs": 1000, "IngestionUrl": "https://<MANAGEMENT_API_HOST>:5116/api/v1/link-analytics/ingest", "IngestApiKey": "<LINK_INGEST_KEY_FROM_SECRET_STORE>", "NodeId": "<NODE_NAME>" },
      "RateLimit": { "Enabled": true, "DefaultRequestsPerMinute": 600, "DistributedEnabled": false, "AllowFailOpen": false },
      "Security": { "ManagementApiBaseUri": "https://<MANAGEMENT_API_HOST>:5116/", "NodeKey": "<LINK_NODE_SHARED_KEY_FROM_SECRET_STORE>", "GrantSigningKey": "<GRANT_SIGNING_KEY_FROM_SECRET_STORE>", "PasswordVerifyPerMinute": 10 },
      "GeoIp": { "Enabled": false },
      "Routing": { "Enabled": false, "TrustedNetworks": [] }
    }
  },
  "Kestrel": { "Endpoints": { "Https": { "Url": "https://0.0.0.0:443", "Certificate": { "Path": "<CERTIFICATE_PFX_PATH>", "Password": "<CERTIFICATE_PFX_PASSWORD_FROM_SECRET_STORE>" } } } },
  "ReverseProxy": { "Routes": {}, "Clusters": {} }
}
'@
Write-Utf8 (Join-Path $configDir 'proxy-host.appsettings.template.json') $proxyTemplate

$nodeAgentTemplate = @'
{
  "Tara": {
    "Node": {
      "Enabled": true,
      "NodeId": "<NODE_GUID>",
      "ApiKey": "<NODE_API_KEY_FROM_SECRET_STORE>",
      "ManagementApiBaseUri": "https://<MANAGEMENT_API_HOST>:5116",
      "HeartbeatIntervalSeconds": 30,
      "SnapshotPollIntervalSeconds": 15
    }
  }
}
'@
Write-Utf8 (Join-Path $configDir 'node-agent.appsettings.template.json') $nodeAgentTemplate

$flagReference = @'
# TARA Link Release Candidate Feature Flag Reference

All TARA Link flags default off. Enable only after staging validation and owner approval; values below are Production-safe defaults.

| Key | Default | Scope | Restart required | Notes |
| --- | --- | --- | --- | --- |
| Tara:Link:Enabled | false | Management API/Proxy | Yes | Master Link feature flag |
| Tara:Link:PublicScheme | https | Management API | Yes | Public short URL scheme |
| Tara:Link:ResolverEnabled | false | Proxy Host | Yes | Enables Link resolver middleware |
| Tara:Link:Analytics:Enabled | true (when enabled) | Management/Proxy | Yes | Existing analytics pipeline |
| Tara:Link:Routing:Enabled | false | Proxy/Management | Yes | L3 smart routing |
| Tara:Link:Routing:ExperimentsEnabled | false | Proxy/Management | Yes | L3 A/B experiments |
| Tara:Link:Health:Enabled / ProbeWorkerEnabled | false | Management/Proxy | Yes | L3 health checks/probe worker |
| Tara:Link:Enterprise:Enabled | false | Management | Yes | L4 master |
| Tara:Link:Enterprise:PoliciesEnabled | false | Management | Yes | L4 policies/quotas |
| Tara:Link:Enterprise:ApplicationsEnabled | false | Management | Yes | L4 applications/ownership |
| Tara:Link:Enterprise:ApiConsumersEnabled | false | Management | Yes | L4 API consumers / X-Tara-Api-Key |
| Tara:Link:Enterprise:WebhooksEnabled | false | Management | Yes | L4 webhooks/workers/fan-out |
| Tara:Link:Enterprise:CampaignsEnabled | false | Management | Yes | L4 campaigns/UTM |
| Tara:Link:Enterprise:ConversionsEnabled | false | Management | Yes | L4 goal conversions |
| Tara:Link:Enterprise:NotificationsEnabled | false | Management | Yes | L4 notifications/RASA boundary |
| Tara:Link:Enterprise:ScheduledReportsEnabled | false | Management | Yes | L4 scheduled reports |
| Tara:Link:Enterprise:DashboardEnabled | false | Management | Yes | L4 dashboard/usage |
| Tara:Link:Enterprise:AutomationEnabled | false | Management | Yes | L4 lifecycle automation |
| Tara:Link:Webhooks:SecretEncryptionKey | required when webhooks enabled | Management | Yes | Secret store min 24 chars; no default |
| Tara:Link:Webhooks:SecretEncryptionKeyId | v1 | Management | Yes | Key id written into v2 secret envelope |
| Tara:Link:Webhooks:SecretEncryptionPreviousKeys | empty | Management | Yes | Shared key ring for rotation `id=value;...` |
| Tara:Link:Webhooks:AllowPrivateNetworks | false | Management | Yes | Requires per-subscription flag + exact host allowlist when true |
| Tara:Integrations:Rasa:Enabled | false | Management | Yes | Real RASA HTTP adapter; false uses honest Simulated test double |
| Tara:Integrations:Rasa:BaseUrl | empty | Management | Yes | Required for real mode; SSRF validation enforced |
| Tara:Integrations:Rasa:AllowPrivateNetwork | false | Management | Yes | Explicit private network authorization; pair with AllowedPrivateHosts |
| Tara:Integrations:RabbitMq:Enabled | false | Management | Yes | Outbox broker publish; local lab uses stub |
'@
Write-Utf8 (Join-Path $configDir 'feature-flag-reference.md') $flagReference

# Release docs
$docsDir = Join-Path $Stage 'docs'
New-Item -ItemType Directory -Path $docsDir -Force | Out-Null
$docNames = @('RELEASE_NOTES.md','RELEASE_CANDIDATE_CHECKLIST.md','PRODUCTION_DEPLOYMENT_PLAN.md','ROLLBACK_PLAN.md','DISASTER_RECOVERY_PLAN.md','KNOWN_LIMITATIONS.md','CONFIGURATION_REFERENCE.md')
foreach ($name in $docNames) {
    $src = Join-Path $Root ('docs\TARA-Link\' + $name)
    if (Test-Path $src) { Copy-Item $src (Join-Path $docsDir $name) -Force }
}
if (Test-Path (Join-Path $Root 'docs\API\management-openapi.v1.json')) {
    New-Item -ItemType Directory -Path (Join-Path $Stage 'api') -Force | Out-Null
    Copy-Item (Join-Path $Root 'docs\API\management-openapi.v1.json') (Join-Path $Stage 'api\management-openapi.v1.json') -Force
}

# Version manifest + checksums
$commit = (git -C $Root rev-parse HEAD 2>$null)
$manifest = [ordered]@{
    product = 'TARA Link'
    release = 'Release Candidate'
    version = $Version
    commit = $commit
    generatedUtc = [DateTime]::UtcNow.ToString('yyyy-MM-ddTHH:mm:ssZ')
    framework = 'net10.0'
    components = @('management-api','proxy-host','node-agent','gateway','console','migrations','sdk-dotnet','sdk-typescript','config-templates','docs','api-openapi')
    secretsIncluded = $false
    productionInstalled = $false
}
Write-Utf8 (Join-Path $Stage 'version-manifest.json') ($manifest | ConvertTo-Json -Depth 5)
$sums = Get-ChildItem -Path $Stage -Recurse -File | Where-Object { $_.Name -ne 'SHA256SUMS.txt' -and $_.FullName -notlike '*\bin\*' -or $_.FullName -like '*\bin\*' } | ForEach-Object {
    $rel = $_.FullName.Substring($Stage.Length + 1).Replace('\','/')
    $hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $rel"
}
# Include every file including published binaries in checksum manifest (script under package excluded from package).
$allFiles = Get-ChildItem -Path $Stage -Recurse -File | Where-Object { $_.Name -ne 'SHA256SUMS.txt' }
$sums = $allFiles | ForEach-Object {
    $rel = $_.FullName.Substring($Stage.Length + 1).Replace('\','/')
    $hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $rel"
} | Sort-Object
Write-Utf8 (Join-Path $Stage 'SHA256SUMS.txt') (($sums -join "`n") + "`n")

Write-Host "Created $Stage"
Write-Host "Package checksums: $(Join-Path $Stage 'SHA256SUMS.txt')"
$zipPath = Join-Path $OutRoot ("tara-link-rc-$Version.zip")
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
Compress-Archive -Path $Stage -DestinationPath $zipPath -Force
$zipHash = (Get-FileHash $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
Write-Utf8 (Join-Path $OutRoot ("tara-link-rc-$Version.zip.sha256")) "$zipHash  tara-link-rc-$Version.zip`n"
Write-Host "Package archive: $zipPath ($zipHash)"
