# Staging Deployment Plan — TARA Link L1.2

> Date: 2026-12-27  
> Status: **Plan prepared; execution PENDING staging environment access/details**  
> Scope: staging only — no Production changes or secret values are included in this document.

## 1. Required Information from Project Owner (blocking staging execution)

Before deploying, provide the following non-secret values (secrets should be provisioned directly into the approved secret store by the owner, never sent in repository/docs):

| Item | Needed from owner |
| --- | --- |
| Server inventory | Hostnames/FQDNs and management IPs for Server 1 (Management API + Console), Server 2 and Server 3 (Proxy Host A/B), optional SQL/RabbitMQ hosts; OS edition/build; admin/ops access path |
| Staging domain | Parent domain and short-link hostname(s), e.g. `go-staging.<company-domain>`; DNS zone provider and whether TTL can be set to 300 for TXT/A records; DNS server addresses in network |
| Network/IP plan | Management subnet/VLAN CIDR, proxy egress IPs, VIP/LB IP if any, IIS/VIP hops for `Tara:ForwardedHeaders` (`TRUSTED_PROXY_GUIDE.md`) |
| TLS certificate | Certificate source (internal CA / public CA), SAN requirements, PFX/Windows store import owner, renewal owner; no PFX passwords in docs/chat |
| SQL Server | Staging SQL Server 2022 instance/FQDN, instance port, database name (e.g. `TARA_Link_Staging`), migration/service account login method (Windows integrated vs SQL auth), backup location |
| Service accounts | Named gMSA or domain service accounts for Management API, Proxy Host nodes, IIS AppPool/Console; ACL owner for install folder + `lkg` directories |
| Secrets | Secret store/mechanism (Windows Credential Manager/DPAPI, environment injection, vault) and owner for: SQL connection string/password if SQL auth, `Tara:Jwt:SigningKey`, node API keys (two nodes), analytics ingestion key, RabbitMQ credentials if enabled |
| RabbitMQ (optional) | Staging broker host, vhost, TLS/AMQP port, whether analytics ingestion should be enabled in L1 staging; default plan is HTTP ingestion to Management API (RabbitMQ is L2) |
| Observability | PRTG/OTel collector/Prometheus endpoint owners, alert recipient, log path/retention policy |
| Maintenance window | Date/time for deploy, validation, rollback drill |
| Access method | How operators will run scripts/SSH/Remote PowerShell on staging; whether the workspace host can reach staging APIs/DB |

## 2. Reference Topology

```text
Internet/User (or staging test client)
        │ HTTPS 443 (public/DNS; staging may be internal-DMZ only)
        ▼
IIS 10 / VIP TLS termination (Windows Server 2022)  ── optional trusted proxy hop
        │ HTTP (private/loopback) + X-Forwarded-* (trusted only)
        ├── Proxy Host A (TARA.Proxy.Host, Node Agent)  : internal port 5181
        └── Proxy Host B (TARA.Proxy.Host, Node Agent)  : internal port 5182
                 │ HTTPS/HTTP Node sync + heartbeat
                 ▼
        Management API (TARA.Management.API) on Server 1 : internal 5116
                 │
                 ├── SQL Server 2022 (TARA_Link_Staging)
                 ├── Console static build served by IIS on Server 1 (HTTPS 443/8443 internal)
                 └── Analytics ingestion endpoint (same Management API, key-auth, network restricted)

Staging test client: DNS-resolved short domain, HTTPS 443, two proxies behind VIP/IIS pool.
```

- Feature flags in staging: start with `Tara:Link:Enabled=false`, `Tara:Link:ResolverEnabled=false`; enable only during the controlled validation window after baseline health checks.
- Minimum two Data Plane Proxy Host processes/nodes (on two hosts or at minimum two isolated service instances during lab; real multi-host is required for official HA sign-off).

## 3. Prerequisites

1. Windows Server 2022 (patched) with IIS 10 role (Console + optional reverse proxy/ARR) and Windows Service support.
2. .NET 10 Runtime + ASP.NET Core 10 Hosting Bundle on every server (`dotnet --list-runtimes` shows `Microsoft.AspNetCore.App 10.0.x` and `Microsoft.NETCore.App 10.0.x`).
3. SQL Server 2022 reachable from Management API; database creation permission for deployment account; backup path with enough retention.
4. Release artifacts built from approved commit (current L1/L1.1/L1.2 working tree changes must be committed/tagged only after owner approval):
   - `TARA.Management.API` publish/build output.
   - `TARA.Proxy.Host` publish/build output (includes `TARA.Node.Agent`, `TARA.LinkResolver`, `TARA.Runtime.Configuration`, `TARA.Gateway`, etc.).
   - Console `dist/` from `npm.cmd run build`.
   - Database migration assembly `TARA.Persistence` via Management API startup/EF migration bundle.
5. Directory layout (example, adjust to approved install root):
   - `D:\TARA\Management\` — Management API binaries + `appsettings.json` / `appsettings.Staging.json` (no secrets if secret store injection used).
   - `D:\TARA\Proxy\` — Proxy Host binaries + appsettings + writable `TARA.Proxy.Host\lkg\` (or central `TARA_SANDBOX_ROOT` per service account with ACL).
   - `D:\TARA\Console\` — Console static files.
   - Logs outside web root, e.g. `D:\TARA\Logs\` with restricted ACL.
6. Service accounts with least privilege: Management API (read/write install config if reloadOnChange, `lkg` write if using local LKG), Proxy Host (read install, `lkg` read/write for Node Agent, registry/event log), IIS AppPool (read Console static files, outbound to Management API only). No interactive admin.
7. TLS certificate installed in LocalMachine\My for short-link host and Console/management host; private key ACL restricted to service account.
8. Firewall rules (see section 5) and DNS records (section 6) approved.
9. Secret provisioning completed by owner (JWT signing key ≥32 chars random, node API keys unique per node, analytics ingestion key random, DB connection string); no secret in Git/docs/chat.
10. Allowed maintenance window and rollback contact.

## 4. Services, Ports and Processes

| Service | Process/Unit | Staging port(s) | Notes |
| --- | --- | --- | --- |
| TARA Management API | `TARA.Management.API.dll` (Windows Service or IIS/Kestrel host wrapper) | Internal 5116 HTTPS or HTTP behind IIS 443 | `/health/live`, `/health/ready`, `/health/details` (Viewer auth); `/metrics` Viewer auth; OpenAPI only in Development or protected staging flag |
| TARA Proxy Host A | `TARA.Proxy.Host.dll` service instance A | Internal 5181 | Node Agent enabled; Link Resolver enabled only when flag on |
| TARA Proxy Host B | `TARA.Proxy.Host.dll` service instance B | Internal 5182 | Separate NodeId + API key + separate `TARA_SANDBOX_ROOT`/LKG dir |
| TARA Console | Static build under IIS site | Internal/staging HTTPS 443 | API base configured to Management API; no secrets in static files |
| SQL Server 2022 | `MSSQLSERVER`/named instance | 1433 (or instance port) | Staging database, TDE/backups per policy |
| RabbitMQ (optional) | Broker | 5671 TLS / 5672 internal | Only if approved; L1 analytics uses HTTP ingestion, RabbitMQ is L2 |
| PRTG/OTel collector (existing) | Monitoring service | 4317/4318 or pull | Scrape `/metrics`, `/health/ready`; alert routing |

## 5. Firewall Rules (Staging)

| Source | Destination | Port/Protocol | Purpose |
| --- | --- | --- | --- |
| Staging test clients (restricted test subnet) | IIS/VIP 443 | TCP 443 | HTTPS short link + Console/API via IIS |
| IIS/VIP host(s) | Proxy Host A/B internal IPs | TCP 5181/5182 | Reverse proxy to Data Plane only |
| Proxy Host A/B | Management API | TCP 5116 (HTTPS in production-like staging) | Node login/snapshot/heartbeat/ack; analytics ingestion if enabled |
| Management API | SQL Server | TCP 1433 (or instance port) | EF migrations + runtime DB |
| Management API/Proxy Hosts | SQL Server (Proxy does not access SQL directly; no rule needed) | none | Data Plane reads LKG only; no DB access |
| Management API/Proxy Hosts | RabbitMQ (if enabled L2; not needed L1) | 5671 | only if approved later |
| Ops/monitoring subnet | Management API `/health/*`, `/metrics`, proxy `/metrics` | 5116, 5181, 5182 internal | Health/metrics restricted to management network |
| Ops/backup server | SQL Server backup share | SMB 445 / backup agent | Backup/restore |
| Internet/public | Management API internal port, Proxy internal ports, SQL, RabbitMQ | **BLOCKED** | Never expose Management API/Proxy internal ports directly; only IIS/VIP 443 public |

Ensure outbound restrictions; only allow required destinations.

## 6. DNS Records (Staging Domain)

Use staging-specific parent domain (never Production):

| Record | Type | Value | TTL | Purpose |
| --- | --- | --- | --- | --- |
| `go-staging.<corp-domain>` | A/CNAME | IIS/VIP staging IP/FQDN | 300 | Short link host |
| `_tara-link.go-staging.<corp-domain>` | TXT | `tara-link-verify-<token>` (from TARA domain DTO after creation) | 300 | DNS TXT ownership challenge |
| `tara-console-staging.<corp-domain>` | A/CNAME | IIS/VIP staging IP/FQDN | 300 | Console/API UI (if separate host binding) |
| `tara-api-staging.<corp-domain>` | A/CNAME | IIS/VIP staging IP/FQDN (internal DNS preferred) | 300 | Management API base through IIS |

Do not create wildcard `*.corp-domain` pointing to staging. Keep internal health endpoint `https://go-staging.<corp-domain>/health/ready` either mapped only on management network/ACL or blocked at IIS/VIP from public clients; do not expose detailed health (`/health/details` is authenticated Viewer/Admin and must remain internal).

## 7. IIS Bindings & TLS

1. Create staging site/application pool for Console (No Managed Code, dedicated identity, HTTPS 443 host binding `tara-console-staging.<corp-domain>`).
2. Create staging short-link site/reverse proxy binding (HTTPS 443 `go-staging.<corp-domain>`) forwarding to Proxy Host A/B pool (ARR/URL Rewrite or VIP L7). If IIS is used as reverse proxy:
   - Preserve Host/Proto (set `X-Forwarded-Host`, `X-Forwarded-Proto=https`, and overwrite/safely append `X-Forwarded-For` with client IP).
   - Do not expose Proxy Host 5181/5182 directly.
   - Configure TLS binding with certificate whose SAN includes `go-staging.<corp-domain>` (and Console/API host if shared).
3. Management API host binding only on internal/management network or IIS auth/IP restriction; do not publish `/openapi` or `/health/details` publicly.
4. TLS certificate requirements: RSA/ECDSA ≥2048/256, SAN matches host, valid chain to trusted root, validity ≥30 days for staging (≥14 days check alert), TLS 1.2+ (prefer TLS 1.3), private key ACL to service account/system only. HSTS only after validation if policy requires (proxy resolver error pages/redirects currently set `Cache-Control: no-store`; check existing TLS/security headers policy).
5. Enable IIS request filtering/logging; disable directory browsing; request body limits match app (`Limits:MaxRequestBodyBytes` default 10MB per existing config; Link API body limits configured in app).

## 8. Service Accounts & ACLs

| Account | Purpose | Required rights |
| --- | --- | --- |
| `svc-tara-mgmt-stg` | Management API service | Log on as service; read/execute app dir; read appsettings; write logs if file sink; write `lkg` only if Management LKG writes to shared dir; SQL login/db_owner or migration + runtime roles as approved |
| `svc-tara-proxy-stg-a` / `-b` | Proxy Host Node A/B | Log on as service; read app dir; read/write own `TARA.Proxy.Host\lkg`; no SQL access; no admin |
| `svc-tara-console-stg` | IIS AppPool | Read Console static files; no write; outbound HTTPS to Management API |
| Deployment/ops account | Deploy scripts/migrations | Remote deploy path, service restart approval; no interactive app secret read |

Never reuse Production accounts/keys/certs. No LocalSystem unless owner explicitly approves with compensating controls.

## 9. Configuration & Environment Variables (No Real Secrets)

Use appsettings.Staging.json + environment variable overrides (environment wins over JSON since L1.1 fix); put secrets in approved secret store / environment injection, never in files under source control or docs.

### 9.1 Management API (staging placeholders)

```json
{
  "ConnectionStrings": {
    "TARA_DB": "Server=<STAGING_SQL_FQDN>;Database=TARA_Link_Staging;Encrypt=True;TrustServerCertificate=False;Integrated Security=True"
  },
  "Tara": {
    "Link": {
      "Enabled": false,
      "PublicScheme": "https",
      "Analytics": {
        "Enabled": true,
        "QueueCapacity": 10000,
        "BatchSize": 200,
        "FlushIntervalMs": 1000,
        "IngestApiKey": "<INJECT_FROM_SECRET_STORE>"
      },
      "Security": { "RequireProductionApproval": true }
    },
    "Publish": { "RequireProductionApproval": true },
    "Jwt": {
      "Issuer": "TARA",
      "Audience": "TARA.Console",
      "NodeAudience": "TARA.Node",
      "SigningKey": "<INJECT_FROM_SECRET_STORE_MIN_32_CHARS>"
    },
    "DevAuth": { "Enabled": false, "Users": [], "Nodes": [] },
    "Oidc": { "Enabled": true, "Authority": "<STAGING_IDP_AUTHORITY>", "ClientId": "<STAGING_OIDC_CLIENT>" },
    "Integrations": { "RabbitMq": { "Enabled": false } }
  }
}
```

- Staging auth: use OIDC or approved staging identity mechanism; do not enable dev auth users in a shared staging environment without owner approval.
- `Tara:Link:Enabled=false` initially; only enable with owner approval for validation window and disable after if required.
- Production approval behavior: existing `Tara:Publish:RequireProductionApproval` and `Tara:Link:Security:RequireProductionApproval` remain true in staging unless owner explicitly approves test bypass; non-production staging env is `IsProduction=false` in DB so approval gate may not trigger, but keep flags true as defense-in-depth.

### 9.2 Proxy Host A/B (staging placeholders)

```json
{
  "Tara": {
    "Node": {
      "Enabled": true,
      "NodeId": "<REGISTERED_NODE_A_GUID>",
      "ApiKey": "<INJECT_NODE_A_KEY>",
      "ManagementApiBaseUri": "https://tara-api-staging.<corp-domain>",
      "HeartbeatIntervalSeconds": 30,
      "SnapshotPollIntervalSeconds": 15,
      "UseMutualTls": true,
      "ClientCertificateThumbprint": "<NODE_A_CERT_THUMBPRINT>"
    },
    "Link": {
      "ResolverEnabled": false,
      "PublicScheme": "https",
      "Analytics": {
        "Enabled": true,
        "QueueCapacity": 10000,
        "BatchSize": 200,
        "FlushIntervalMs": 1000,
        "IngestionUrl": "https://tara-api-staging.<corp-domain>/api/v1/link-analytics/ingest",
        "IngestApiKey": "<INJECT_INGEST_KEY>",
        "NodeId": "proxy-stg-a"
      },
      "RateLimit": { "Enabled": true, "DefaultRequestsPerMinute": 600 }
    },
    "ForwardedHeaders": {
      "Enabled": true,
      "KnownProxies": ["<IIS_OR_VIP_IP>"],
      "KnownNetworks": ["<IIS_OR_VIP_CIDR>"],
      "ForwardLimit": 1,
      "AcceptXForwardedFor": true,
      "AcceptXForwardedProto": true,
      "AcceptXForwardedHost": true
    }
  }
}
```

Node B uses distinct `NodeId`/`ApiKey`/`ClientCertificateThumbprint`, `NodeId` log label `proxy-stg-b`, separate LKG directory under its own service account sandbox root. Use `Tara:ForwardedHeaders` only for actual topology (see `TRUSTED_PROXY_GUIDE.md`); remove `KnownNetworks` example if using exact IP.

### 9.3 Console

- Build with Management API base URL for staging; serve over HTTPS; no secrets in JS/env. Use environment variable at build time only for public API base URL.

## 10. Database Migration & Validation

1. Before deployment: SQL backup of staging DB (if exists) and record restore point.
2. Apply migrations by starting Management API (starts `ApplyMigrationsAndSeedDevelopmentAsync` only seeds when Development; staging environment name `Staging` -> migrations only, no dev seed) or run EF migration bundle with approved account.
3. Verify migration `20261227124409_P10_LinkManagement` is applied and schema `links` tables/indexes exist (including unique host/slug indexes and filtered unique indexes).
4. Verify environment rows exist. For staging create dedicated non-production environment record via approved seed/admin process; do not use Development ID `11111111-...1101` in Production; staging can use dedicated GUID and register Node A/B via `POST /api/v1/environments/{env}/nodes` (admin/OIDC role).
5. Migration validation checks: `dotnet ef migrations list`/SQL history row, DBCC/table count, verify no error logs; rollback plan keep schema + feature flags or restore backup (L1 migration is additive; schema rollback requires backup restore per runbook).

## 11. Feature Flags & Rollout Sequence

1. Deploy binaries/config with `Tara:Link:Enabled=false` and `Tara:Link:ResolverEnabled=false`; restart services.
2. Verify `/health/live` and `/health/ready` on Management API and both Proxy nodes; `snapshotValid` false/0 with resolver disabled is expected (Link readiness healthy when disabled).
3. Run baseline YARP/console smoke and metrics scrape; record baseline.
4. Enable `Tara:Link:Enabled=true` on Management API (and Console capabilities); verify API link endpoints and UI (no domains/links yet).
5. Configure domain `go-staging.<corp-domain>` in Link Management; publish TXT `_tara-link.<host>` and verify via UI/API (`DnsTxt`) or documented AdminApproval only if DNS unavailable (staging policy). Check `VerificationStatus=Verified`, `DnsStatus=Ok`.
6. Register Node A and B (`EnvironmentNodesController.Register`, set mTLS certificate thumbprint if using mTLS) and ensure Node Agent heartbeat Online; publish a test link snapshot with resolver disabled first? Publish snapshot (nested `links.json` written to LKG), verify proxy `/health/details` resolver disabled; then enable `Tara:Link:ResolverEnabled=true` on both Proxy nodes and restart (or config rollout) -> verify `/health/ready` and redirect.
7. Enable HTTPS binding/TLS for short domain, run DNS/TLS validation script (`scripts/Validate-TaraLinkDnsTls.ps1`) and real link redirect tests, disabled domain test, invalid Host header test.
8. Run multi-node publish/rollback, control-plane outage, node failure/restart, invalid snapshot rejection, and load/soak as per reports.
9. After validation, keep feature flags as approved by owner (disable if staging not in active use).

## 12. Health Checks, Monitoring & Logs

- Management API: `/health/live` (liveness), `/health/ready` (DB readiness), `/health/details` (Viewer auth: Link enabled/analytics config flags), `/metrics` (Viewer auth).
- Proxy Host: `/health/live` (process), `/health/ready` (Link resolver snapshot valid + LKG readiness + drain state; in Development bypasses LKG readiness check, but staging uses `Staging` environment so production-like LKG readiness applies), `/health/details` (anonymous in current L1 code! **Staging must block `/health/details` from public through IIS/VIP/firewall**; it exposes resolver snapshot version/queue depth, not secrets/stack traces; requirement says internal health only on management network), `/metrics` (anonymous on Proxy currently; block externally).
- Scrape `/metrics`: `tara_link_requests_total`, `tara_link_redirects_total`, `tara_link_errors_total`, `tara_link_rate_limited_total`, `tara_link_analytics_queue_depth`, `tara_link_analytics_events_dropped_total`, `dotnet_process_cpu_time_seconds_total`, `dotnet_process_memory_working_set_bytes`, `dotnet_gc_collections_total`, `dotnet_thread_pool_thread_count_total`, Kestrel/ASP.NET request duration, etc.
- Logs: Management API + Proxy Host Serilog console/file per service wrapper; ensure logs stored outside web root, redaction active (`SensitiveDataRedactor`), retention per policy. No secrets in logs.
- Alerts: readiness failure, node offline > 90s, snapshot invalid/version lag, error/latency spikes, 429 spikes (remember per-node limit), analytics queue growth/drops, certificate expiry <14 days, SQL backup failure.

## 13. Backup & Restore

- SQL: full backup before deploy + scheduled daily full + log backups per staging policy; backup files encrypted/restricted; test restore to isolated DB at least once.
- LKG: back up both nodes' `TARA.Proxy.Host\lkg\` (versioned `snapshot.v{N}.json`, `active.json`, `links.json`, `gateway.json`); manifest points to active snapshot; restore last known good.
- Config/secrets: configuration backup excludes secrets; secrets backed up by owner's secret-store process.
- Restore drill: restore SQL staging DB backup to isolated DB, start Management API connected to restored DB, verify active version and publish/rollback; restore LKG folder for one proxy and verify it boots and serves from LKG with control plane down.

## 14. Rollback Plan

| Scenario | Rollback action | Validation |
| --- | --- | --- |
| Feature regression | Set `Tara:Link:ResolverEnabled=false` then `Tara:Link:Enabled=false`; restart Proxy/Management services | Link routes no longer intercept; `/link-capabilities` enabled=false; console hides Link menu; Management link endpoints 404 |
| Bad staging config | Revert staging appsettings/env vars; restart services | `/health/ready` 200; config checks |
| Bad configuration snapshot | `POST /api/v1/environments/{env}/publish/rollback/{previousVersion}` as Admin or restore LKG backup; verify Node sync/ETag version | Proxy `/health/details` snapshotVersion previous; redirect smoke |
| Failed migration/DB issue | Restore pre-deploy SQL backup to clean DB; redeploy previous binaries; keep feature flags off | Migrations list matches baseline, health ready |
| Proxy node failure | Stop affected node service; keep node B behind VIP/IIS pool; replace/restart; Node Agent pulls latest snapshot from control plane or LKG | N-1 traffic; node returns Online |

Document exact rollback command/change ticket for staging in deployment record; no Production action from this plan without separate approval.

## 15. Staging Validation Evidence Checklist

- [ ] Deployment execution log with timestamps, versions, accounts (no secrets)
- [ ] `/health/live`, `/health/ready` on all services (internal only)
- [ ] Real DNS TXT verification output JSON (`DNS_TLS_VALIDATION_REPORT.md` evidence)
- [ ] TLS certificate chain/SAN/expiry output JSON (`Validate-TaraLinkDnsTls.ps1`)
- [ ] Real HTTPS short link 302 redirect + disabled domain behavior + invalid Host behavior
- [ ] Multi-node Node Agent sync: version/ETag consistency and LKG versions
- [ ] Constant arrival rate load results (100/500/1000/2000/5000 RPS where environment capacity; warmup/steady/cooldown)
- [ ] 24 h soak JSONL observations + summary (actual start/end/duration/sample count)
- [ ] Backup/restore drill log
- [ ] Migration validation log
- [ ] Monitoring/alert verification (PRTG/OTel/Prometheus)
- [ ] Rollback drill evidence

## 16. Current Status

**Staging deployment execution is Pending** because the required server/domain/TLS/SQL/access information above has not been provided in this environment. All repository-side preparation (trusted proxy config, OpenAPI contract, snapshot/LKG hardening, scripts, reports) is complete; no Production setting was changed.
