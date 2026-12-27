# MVP Operational Backlog — Independent Release Validation Track

> Date: 2026-12-27  
> Scope: real-environment validation remaining after **MVP Development Acceptance**. This is an independent Release Validation Track, not an additional MVP development phase.  
> **Status rule:** every item below is **Pending**. No item may be marked Completed/Passed without real environment evidence attached to the release record.  
> All items are **Production Release Blockers**; none blocks the already-accepted MVP development baseline. QA/Pilot remain conditional.

## 1. Summary

| ID | Title | Depends On | Owner (Role) | Release Blocking | Status |
| --- | --- | --- | --- | --- | --- |
| LINK-OPS-001 | Staging Deployment | MVP Git Checkpoint approved; owner staging inputs | DevOps/Platform Lead | Yes | Pending |
| LINK-OPS-002 | SQL Server 2022 Migration | LINK-OPS-001 | DBA + Backend Lead | Yes | Pending |
| LINK-OPS-003 | DNS TXT Verification | LINK-OPS-001, LINK-OPS-004 (HTTPS/host) | Network/DNS Admin + Backend Lead | Yes | Pending |
| LINK-OPS-004 | TLS Validation | LINK-OPS-001 | Security Engineer + DevOps | Yes | Pending |
| LINK-OPS-005 | Trusted Proxy Validation | LINK-OPS-001, LINK-OPS-004 | Security Engineer + Network Admin | Yes | Pending |
| LINK-OPS-006 | Backup and Restore | LINK-OPS-001, LINK-OPS-002 | DBA + DevOps | Yes | Pending |
| LINK-OPS-007 | Multiple Physical/Virtual Node Validation | LINK-OPS-001, LINK-OPS-005 | DevOps + QA Engineer | Yes | Pending |
| LINK-OPS-008 | HTTPS Load Test | LINK-OPS-001, LINK-OPS-004, LINK-OPS-007 | Performance/QA Engineer | Yes | Pending |
| LINK-OPS-009 | Soak Test 24h | LINK-OPS-001, LINK-OPS-007, LINK-OPS-008 setup | Performance/QA Engineer + DevOps | Yes | Pending |
| LINK-OPS-010 | Production Rollback Drill | LINK-OPS-001, LINK-OPS-002, LINK-OPS-006 | Release Manager + DevOps + DBA | Yes | Pending |
| LINK-OPS-011 | Final Security Review | LINK-OPS-004..008, LINK-OPS-010 | Security Lead + Product/Architecture | Yes | Pending |

### Required Owner/Environment Inputs (blocking LINK-OPS-001)

`STAGING_DEPLOYMENT_PLAN.md` section 1 must be completed: server inventory/IPs/OS, staging domain + DNS/TTL access, TLS certificate source/SAN, SQL Server 2022 instance/DB/backup path, service accounts, secret-store mechanism, access path/window, optional RabbitMQ/observability. Secrets must be provisioned via approved secret store, never placed in this backlog/docs/chat.

---

## 2. Detailed Operational Items

### LINK-OPS-001 — Staging Deployment

- **Status:** Pending
- **Dependency:** Owner-approved MVP Git Checkpoint (`MVP_GIT_CHECKPOINT_PLAN.md`), owner staging inputs from `STAGING_DEPLOYMENT_PLAN.md`, approved maintenance window.
- **Owner:** DevOps/Platform Lead (accountable); Backend Lead (app config/migration), Network/Security (network/TLS).
- **Required Environment:** Windows Server 2022 staging hosts (Management API + Console), at least two Proxy Host nodes (VM/physical), SQL Server 2022, IIS 10, .NET 10 Runtime/ASP.NET Hosting Bundle, staging domain/subdomain, management subnet/firewall, optional RabbitMQ if approved (not required for L1).
- **Required Access:** Approved operator access to staging hosts (RDP/WinRM/Remote PowerShell or deployment pipeline), DNS/TTL control or DNS admin, TLS certificate import access, SQL deployment account, secret-store provisioning rights, IIS/service account privileges.
- **Execution Procedure:** Follow `STAGING_DEPLOYMENT_PLAN.md` sections 3–13: provision prerequisites/accounts/ACLs; install release artifacts; configure appsettings/env placeholders with secrets injected; configure IIS bindings/Trusted Proxy (`TRUSTED_PROXY_GUIDE.md`); keep `Tara:Link:Enabled=false` and `Tara:Link:ResolverEnabled=false` initially; start services; verify `/health/live` and `/health/ready` internally; verify baseline Console/YARP and metrics; record deployed versions/checksums; run controlled enablement sequence after LINK-OPS-002..005 as scheduled.
- **Acceptance Criteria:** All staging services running on approved hosts/ports with least-privilege accounts; internal health endpoints healthy; no direct public access to Management API/internal proxy ports or `/health/details`/`/metrics`; config/secret mechanism verified without exposing secrets; deployment log/timestamps recorded; environment available for later items.
- **Evidence:** Deployment log with timestamps/artifact hashes (no secrets), service/port/ACL listing, health probe outputs, config redacted excerpt, IIS binding summary, firewall rule verification, approved window record.
- **Release Blocking Status:** **Release Blocker (Production).**

### LINK-OPS-002 — SQL Server 2022 Migration

- **Status:** Pending
- **Dependency:** LINK-OPS-001; approved backup of staging/pre-migration DB; additive migration `20261227124409_P10_LinkManagement`.
- **Owner:** DBA (accountable); Backend/Persistence Lead (migration verification).
- **Required Environment:** SQL Server 2022 staging instance reachable from Management API; database `TARA_Link_Staging` (or approved name); backup path; connection via Windows integrated/SQL auth with least privilege; `Encrypt=True;TrustServerCertificate=False` in production-like staging.
- **Required Access:** SQL DBA login with db_owner/migration rights on staging DB (not Production), backup share access, Management API deploy/start access, ability to run `sqlcmd`/EF commands.
- **Execution Procedure:** Take pre-migration full backup and verify restore path; start Management API (applies EF migrations) or run approved migration bundle; verify `__EFMigrationsHistory` contains `20261227124409_P10_LinkManagement`; verify `links` schema tables/indexes (`Domains`, `DomainVerifications`, `Links`, `Destinations`, `Categories`, `Tags`, `TagMappings`, `Settings`, `TenantPolicies`, `UsageCounters`, `ClickEvents`, `IdempotencyKeys` and unique indexes); run smoke create/read/update via staging API with Feature Flag on in controlled window; test rollback plan (feature flag off/schema retain + backup restore in isolated DB) per runbook.
- **Acceptance Criteria:** Migration applies idempotently/cleanly on SQL Server 2022; backup/restore of pre-migration DB validated; schema/indexes/constraints match model; API smoke operations succeed; no migration errors in logs; rollback procedure documented and tested in isolated restore.
- **Evidence:** Backup/restore log, migration history query output, schema/index listing, smoke API responses (redacted), error-log review, rollback validation output.
- **Release Blocking Status:** **Release Blocker (Production).**

### LINK-OPS-003 — DNS TXT Verification

- **Status:** Pending
- **Dependency:** LINK-OPS-001; staging short domain; Management API Feature Flag enabled for controlled validation; TXT token from domain create.
- **Owner:** Network/DNS Admin (accountable); Backend Lead (domain verification).
- **Required Environment:** Authoritative DNS zone for `go-staging.<corp-domain>` with TTL 300 (or approved), resolver access; Management API staging; HTTPS endpoint not strictly required for TXT but domain must be staging-owned.
- **Required Access:** DNS zone edit/publish access (or DNS change ticket), DNS query tooling, Management API admin/OIDC access, access to `scripts/Validate-TaraLinkDnsTls.ps1`.
- **Execution Procedure:** Create short domain in staging via UI/API (`Tara:Link:Enabled=true` approved window); copy `verificationRecordName` (`_tara-link.<host>`) and `verificationToken`; publish TXT record `"<token>"`; verify propagation with `Resolve-DnsName`/public/internal resolvers; call domain verify method `DnsTxt`; verify `verificationStatus=Verified`, `dnsStatus=Ok`, `lastDnsCheckedUtc`, audit/outbox; test failure cases (wrong token/NXDOMAIN/removed TXT recheck keeps verification but records dns status per L1 semantics without token rotation); use `Validate-TaraLinkDnsTls.ps1 -SkipTls`/full script as appropriate and save JSON.
- **Acceptance Criteria:** TXT record resolves from approved resolvers within TTL; domain transitions to Verified via DnsTxt (not AdminApproval bypass); failure status path records non-Ok DNS status without false verify; verification token not leaked in logs/evidence.
- **Evidence:** `artifacts/dns-tls-*.json` from validation script, DNS query output(s), Management API domain DTO without secrets (redacted token if needed), audit/activity log entries, failure-case results.
- **Release Blocking Status:** **Release Blocker (Production).**

### LINK-OPS-004 — TLS Validation

- **Status:** Pending
- **Dependency:** LINK-OPS-001; TLS certificate/binding for staging short-link host (and Console/API host if applicable).
- **Owner:** Security Engineer (acceptance); DevOps/Network Admin (binding/certificate).
- **Required Environment:** Windows Server 2022/IIS 10/VIP staging with HTTPS binding; trusted certificate (internal/public CA) with SAN for staging host; management-network-only health probes; internal CA trust on test client if private CA.
- **Required Access:** Certificate import/store access (LocalMachine\My), IIS/VIP binding configuration access, test client with trust chain access, script execution/report capture.
- **Execution Procedure:** Validate certificate chain/trust/store, SAN/host match, expiry ≥14 days (staging alert threshold), key size/TLS protocol ≥1.2; verify HTTPS binding for short-link host and Console/API; run `scripts/Validate-TaraLinkDnsTls.ps1 -Domain <staging-host> -ExpectedToken <token> -TlsHost <staging-host> -TlsPort 443 -HttpPath /health/ready -ExpectedHttpStatus 200 -OutputJson artifacts/dns-tls-<host>.json` (health path only reachable from management network or use approved internal probe endpoint; do not expose health details publicly just to pass); verify real HTTPS short-link 302 redirect, disabled domain behavior (410/404 per policy), invalid Host header falls through/not redirected, HSTS/security headers/cache-control `no-store`; confirm `/health/details` and `/metrics` inaccessible from public/client network.
- **Acceptance Criteria:** TLS handshake trusted with expected SAN/chain/expiry/protocol; no certificate warning; HTTPS redirect and error pages function; internal-only health/metrics confirmed blocked externally; evidence JSON produced; no certificate private key/secret stored in docs.
- **Evidence:** `artifacts/dns-tls-*.json`, certificate SAN/issuer/expiry evidence (thumbprint/redacted), HTTPS redirect/status outputs, external-access-denied evidence for `/health/details`/`/metrics`.
- **Release Blocking Status:** **Release Blocker (Production).**

### LINK-OPS-005 — Trusted Proxy Validation

- **Status:** Pending
- **Dependency:** LINK-OPS-001, LINK-OPS-004; approved topology (IIS/VIP/Cloudflare/multi-hop) and firewall allowlist.
- **Owner:** Security Engineer (acceptance); Network/Platform Admin (proxy/IIS/VIP config).
- **Required Environment:** Real staging ingress chain (IIS/VIP/reverse proxy/optional Cloudflare) with ability to send test requests from approved client IPs and simulate untrusted peer/direct-origin attempts; Proxy Host configured per `TRUSTED_PROXY_GUIDE.md`.
- **Required Access:** Proxy/IIS/VIP config access, staging firewall changes, approved test client/network sources, Proxy Host logs/metrics access (redacted), ability to temporarily change staging `Tara:ForwardedHeaders` and restart Proxy.
- **Execution Procedure:** Start from fail-closed default (`Enabled=false`) and verify spoofed `X-Forwarded-For/Proto/Host`, `X-Real-IP`, `Forwarded` from direct client/official path are not trusted; configure actual proxy IP/CIDR + `ForwardLimit` matching hop count; restart Proxy; verify through trusted proxy client IP resolves correctly (rate-limit/analytics/visitor behavior or approved diagnostic evidence; do not expose public debug endpoint), untrusted direct peer is stripped, multi-hop chain with spoofed leftmost entry is ignored, invalid/wildcard config fails closed with warning log, direct-origin firewall bypass blocked; verify Management API behavior/limitation documented; restore intended config; capture logs/metrics.
- **Acceptance Criteria:** Only configured trusted proxies are honored; spoofed headers never alter client IP/scheme/host; forwarded peer chain validated with configured ForwardLimit; invalid config fail-closed; client IP behavior validated for rate limiter/analytics without public IP exposure; no regression to normal redirects.
- **Evidence:** Topology/config excerpt (redacted), test matrix results (direct/trusted/untrusted/multi-hop/invalid), relevant Proxy log excerpts (redacted), firewall/direct-access test evidence, recorded `Tara:ForwardedHeaders` final config/restart record.
- **Release Blocking Status:** **Release Blocker (Production).**

### LINK-OPS-006 — Backup and Restore

- **Status:** Pending
- **Dependency:** LINK-OPS-001, LINK-OPS-002; approved backup retention/encryption policy.
- **Owner:** DBA (SQL backup/restore); DevOps (LKG/config backups); Release Manager (drill acceptance).
- **Required Environment:** SQL Server 2022 staging + isolated restore database/server; backup share with restricted ACL; staging node `TARA.Proxy.Host\lkg` directories; configuration/secret-store backup process; approved maintenance window.
- **Required Access:** SQL backup/restore rights, backup storage access, staging node file ACL (read/restore), secret-store backup admin (no secret export to docs), isolated restore environment.
- **Execution Procedure:** Run pre-deploy/regular SQL full + log backups; verify backup files/encryption/retention; back up both nodes' LKG (`active.json`, referenced `snapshot.v*.json`/`snapshot.json`, `links.json`, `gateway.json`); back up configuration (without exposing secrets) and ensure secrets recovery process exists; restore SQL backup to isolated staging DB, start Management API against restored DB, verify active version/publish/rollback; restore LKG folder on isolated/stopped proxy node, start with control plane stopped, verify `Loaded YARP config from LKG version N` and redirect smoke; document RTO/RPO observed and gaps.
- **Acceptance Criteria:** SQL backup restores cleanly and application health/migrations/requests work; LKG restore yields valid snapshot/redirect with control plane unavailable; backup artifacts contain no plaintext secrets in logs/docs; restore steps reproducible; RTO/RPO recorded.
- **Evidence:** Backup/restore logs/timestamps, checksums/backup metadata, restored DB health/smoke output, restored LKG boot log/smoke output, RTO/RPO record, security/ACL confirmation.
- **Release Blocking Status:** **Release Blocker (Production).**

### LINK-OPS-007 — Multiple Physical/Virtual Node Validation

- **Status:** Pending
- **Dependency:** LINK-OPS-001, LINK-OPS-005; two or more real Proxy Host nodes on separate VMs/physical hosts; registered Node IDs + credentials/mTLS certs; VIP/IIS load balancing to nodes.
- **Owner:** DevOps/Platform Engineer (environment/topology); QA Engineer (test execution/evidence); Backend Lead (Node sync behavior).
- **Required Environment:** Management API + SQL Server 2022 + at least two independent Proxy Host nodes (separate hosts/VMs, separate `TARA_SANDBOX_ROOT`/LKG directories) behind staging VIP/IIS load balancer; HTTPS; Node Agent mTLS or JWT per approved config (mTLS preferred); control-plane stop/restart capability; DNS/hosts mapping to VIP.
- **Required Access:** Service control/start/stop on all nodes, Management API admin + Node registration/certificate binding access, VIP/IIS health/config access, temp file/log collection on nodes (redacted).
- **Execution Procedure:** Register Node A/B in staging environment; bind mTLS thumbprints if used; enable Node Agent/Resolver; publish snapshot; verify both nodes Online and `snapshotVersion`/`snapshotValid`/LKG `active.json`/`links.json` match published version; test update, disable, enable, rollback versions; verify traffic through VIP reaches both nodes and serves updated config; test control-plane outage (stop Management API) while nodes continue serving LKG; restart one node without control plane and verify LKG boot; test corrupt `links.json` rejection preserving previous valid snapshot; stop one node and verify N-1 traffic via VIP; restart node and verify catch-up via snapshot poll/ETag; verify ETag version semantics for link-only publish and rollback.
- **Acceptance Criteria:** At least two physical/VM nodes independently run and serve; publish/update/rollback propagates within approved SLA; control-plane outage keeps redirects working from LKG; node failure/restart handled via VIP; invalid snapshot rejected fail-closed without service corruption; LKG versions consistent; no single-point claim beyond documented topology.
- **Evidence:** Node inventory/hostnames/ports, Node list/heartbeat/applied-version API output, traffic-routing proof (VIP logs or per-node request logs), publication/rollback/outage test timestamps/results, LKG/health details excerpts, failure/recovery evidence.
- **Release Blocking Status:** **Release Blocker (Production).**

### LINK-OPS-008 — HTTPS Load Test

- **Status:** Pending
- **Dependency:** LINK-OPS-001, LINK-OPS-004, LINK-OPS-007; approved staging load generator capacity and target thresholds; `PERFORMANCE_TEST_REPORT.md` local baseline and Performance Backlog.
- **Owner:** Performance/QA Engineer (accountable); DevOps (environment/metrics); Backend Lead (bottleneck analysis).
- **Required Environment:** Staging deployment over HTTPS with real SQL Server, 1-node and 2-node topologies, VIP/IIS, analytics on/off, metrics scraping; separate load generator host(s) (k6 or Node constant-rate client); comparison against baseline YARP traffic with Link disabled/enabled; approved test destination(s) owned/authorized by organization.
- **Required Access:** Load generator execution host(s) with network access to staging VIP/Proxy, Management API admin token for controlled publish-during-load, monitoring/metrics endpoints (internal), logs collection, approved test window.
- **Execution Procedure:** Warm up; run constant arrival rate open-loop profiles at 100, 500, 1000, 2000, 5000 RPS (as environment capacity allows; do not substitute concurrency/VUs for fixed rate); phases warmup/steady/cooldown; scenarios: single node, two nodes, HTTPS, analytics on/off, normal YARP traffic baseline vs Link-enabled, publish snapshot during load; capture target/achieved RPS, dropped iterations, P50/P95/P99/max latency, error rate, CPU/RAM/GC/ThreadPool/network/socket metrics, analytics queue depth/events dropped, publish outcome; profile load generator CPU/socket capacity simultaneously; investigate 2000/5000 saturation with list in Performance Backlog; **do not change Runtime/Kestrel config until real bottleneck is identified and approved**.
- **Acceptance Criteria:** All required profiles executed with real evidence; no unexpected errors/drops within approved thresholds; P95/P99 compared to baseline with documented regression conclusion; load generator capacity not the unknown bottleneck (measured); bottlenecks identified with evidence/remediation plan; 5000 RPS executed only if environment capacity supports it else documented capacity limit and approved scale target; results recorded as staging evidence, not local extrapolation.
- **Evidence:** Result JSON per profile, generator logs/config, proxy/host metrics/CPU/RAM/GC/threadpool/network timelines, analytics queue/drop output, publish-during-load result, baseline comparison table, bottleneck analysis memo, approved thresholds.
- **Release Blocking Status:** **Release Blocker (Production).**

### LINK-OPS-009 — Soak Test 24h

- **Status:** Pending
- **Dependency:** LINK-OPS-001, LINK-OPS-007, stable staging configuration (and preferably LINK-OPS-008 baseline); approved monitoring/Scheduled Task/background execution.
- **Owner:** Performance/QA Engineer (execution/report); DevOps (stable staging/background task/monitoring); DBA (DB growth metrics).
- **Required Environment:** Stable staging with SQL Server 2022, HTTPS/VIP/two nodes (or approved topology), analytics enabled/disabled as approved, durable monitoring/alerting, persistent logs/observations; real SQL analytics growth monitoring; overnight/weekend window.
- **Required Access:** Staging run/start permissions for background or Scheduled Task, monitoring access, logs/JSONL collection, SQL space/growth query access.
- **Execution Procedure:** Verify baseline health/versions; launch soak as independent background process or Scheduled Task using `scripts/Run-TaraLinkL1Soak.ps1 -SkipBuild -Hours 24 -SampleSeconds 60` (or staging-adapted invocation); monitor at T+0, +4, +8, +12, +16, +20, +24 (existing `Record-SoakObservation.ps1`/`Start-PilotSoakWindow.ps1` patterns may be aligned); track memory RSS/growth, handles, connections, GC, thread pool, CPU, error rate, redirect/API latency, snapshot watcher/version validity, analytics queue/depth/events dropped, analytics DB growth, cache growth where exposed; capture actual start/end UTC, duration ≥24 h, sample count; review logs/alerts; record incident/restarts if any.
- **Acceptance Criteria:** Actual run duration ≥24 h with continuous samples; zero unexpected failed health/redirect samples or documented approved exceptions; no unbounded memory/handle/thread/GC growth; no queue leak/unexpected event loss; snapshot watcher stable with valid snapshot; DB growth within approved projection; no unexplained 5xx/errors; evidence complete with start/end/duration/samples.
- **Evidence:** `soak-summary-*.json`, `soak-observations-*.jsonl`, management/proxy logs, metrics/CPU/RAM/GC/threadpool/queue/DB growth graphs/tables, start/end timestamps and actual duration, incident notes if any.
- **Release Blocking Status:** **Release Blocker (Production).** Short validation runs (e.g., 15 s/30 s) do not satisfy this item.

### LINK-OPS-010 — Production Rollback Drill

- **Status:** Pending
- **Dependency:** LINK-OPS-001, LINK-OPS-002, LINK-OPS-006; approved rollback runbook and staging/production-like deployment; previous artifact/LKG compatibility plan.
- **Owner:** Release Manager (drill coordination); DevOps (services/LKG), DBA (DB restore), Backend Lead (publish/rollback verification).
- **Required Environment:** Staging (or approved production-like isolated environment) with current and previous release artifacts/configuration, CPU/snapshot versions, SQL backup, LKG backup, maintenance window, ability to disable flags/restart services/rollback configuration/SQL restore.
- **Required Access:** Service/config deployment rights, Management API admin token for publish/rollback, SQL restore rights, LKG file restore access, maintenance-window approval, log/metrics access.
- **Execution Procedure:** Exercise and time: (a) feature-flag kill switch `ResolverEnabled=false`/`Enabled=false` + restart; (b) configuration rollback via `POST /publish/rollback/{previousVersion}` with node propagation and LKG verification; (c) binary rollback to previous approved build, including LKG format compatibility (`snapshot.vN.json` vs legacy `snapshot.json` caveat from `PHASE_L1_2_REPORT.md`) and Trusted Proxy config behavior; (d) SQL backup restore to pre-migration/known-good state in isolated/approved drill environment; verify health, redirect smoke tests, audit logs, no secret exposure; record RTO/RPO and issues; update `DEPLOYMENT_GUIDE.md`/`OPERATIONS_RUNBOOK.md` if gaps found.
- **Acceptance Criteria:** Each rollback path executed and documented with timings/results; feature flag rollback works; publish rollback restores previous destination on all nodes; binary rollback compatibility handled/documented; SQL restore procedure validated; no Production change outside approved staging/drill; RTO/RPO within approved targets or remediation plan accepted.
- **Evidence:** Drill plan/timestamps, command/output logs (redacted), node health/version/redirect after each path, SQL restore evidence, RTO/RPO measurements, issues/action log.
- **Release Blocking Status:** **Release Blocker (Production).**

### LINK-OPS-011 — Final Security Review

- **Status:** Pending
- **Dependency:** LINK-OPS-004, LINK-OPS-005, LINK-OPS-006, LINK-OPS-007, LINK-OPS-008, LINK-OPS-010; all prior evidence available; dependency scan/secrets review current.
- **Owner:** Security Lead (accountable); Architecture/Backend Lead, DevOps, Product Owner (risk acceptance).
- **Required Environment:** Access to staging evidence/artifacts, code/commit baseline (approved MVP Git checkpoint), threat model/architecture docs, dependency scan output, staging configuration (redacted), incident/audit logs; independent reviewer/pentest if required by policy.
- **Required Access:** Repository read access at approved checkpoint, staging read/log/metrics access (management network), security scanning tools, evidence repository, approval authority.
- **Execution Procedure:** Review `SECURITY_THREAT_MODEL.md` against implemented L1/L1.1/L1.2 controls and staging config; verify RBAC/permissions/tenant & environment isolation; Host/Forwarded-header spoofing; rate limiter policy and global limitation decision; URL/SSRF/redirect/CSP/security headers; audit/redaction/no secrets in logs/docs/snapshots; dependency scan/license; snapshot/rollback integrity and Node auth/TLS/mTLS; staging network exposure (`/health/details`, `/metrics`, Management API); backup/secret handling; penetration test/DAST decision and execution if required; document residual risks/risk acceptance with owner; verify no L2 code in MVP checkpoint; produce signed security review decision.
- **Acceptance Criteria:** All high/critical findings remediated or formally accepted with compensating controls; residual risks documented with owners/expiry; staging configuration validated against guide/plan; no real secrets exposed; dependency audit clean; Production security sign-off recorded or explicit blockers listed; independent test requirement decided/executed per policy.
- **Evidence:** Signed `SECURITY_REVALIDATION_REPORT` addendum/final security report, finding list with severity/status/owner, risk acceptance record, dependency scan output, configuration/network verification, penetration test/DAST report or documented decision.
- **Release Blocking Status:** **Release Blocker (Production).**

---

## 3. Performance Backlog

### 3.1 Local Fixed-Rate Results (Recorded Evidence — Not Production Capacity)

Source: `PERFORMANCE_TEST_REPORT.md`, `artifacts/TARA-Link-Load/rate-*.json`. Open-loop constant arrival rate with warmup/steady/cooldown; local single Windows host loopback HTTP; no TLS/SQL/VIP/multi-host.

| Profile | Target RPS | Achieved RPS | P95 | P99 | Errors / Dropped | Status / Interpretation |
| --- | --- | --- | --- | --- | --- | --- |
| Link 1-node 100 RPS | 100 | 100 | 3.60 ms | 12.21 ms | 0 / 0 | Healthy local baseline |
| Link 1-node 500 RPS | 500 | 500 | 4.60 ms | 7.86 ms | 0 / 0 | Healthy local baseline |
| Link 1-node 1000 RPS | 1000 | 1000 | 9.90 ms | 14.65 ms | 0 / 0 | Healthy local linear region |
| Link 1-node 1000 RPS + Analytics | 1000 | 1000 | 19.58 ms | 57.30 ms | 0 / 0 | Analytics dispatcher fix verified; queue 218→0, 0 event drops |
| Link 1-node 2000 RPS | 2000 | 2000 | **2657.57 ms** | 2830.17 ms | 0 / 0 | **Local saturation/queueing** at ~2.1 s P50; not acceptable capacity evidence |
| Link 1-node 5000 RPS local attempt | 5000 | 4114 (incl. failures) | 12048 ms | 12086 ms | 93.46% / 4429 dropped | **Failed locally** (18,471 timeouts, 467 ECONNREFUSED); local host capacity exceeded, not valid capacity result |

Other recorded local profiles: 500 RPS two-node P95 5.29 ms; 500 RPS publish-during-load P95 5.53 ms (publish 200/v2 in 119 ms); 500 RPS mixed Link+YARP P95 9.91 ms; YARP baseline vs Link-enabled 500 RPS P95 16.13 vs 12.44 ms (no regression within noise).

**Hard rule:** These local results must not be reported as definitive Production capacity. Production sign-off requires `LINK-OPS-008`/`LINK-OPS-009` real staging evidence. **No Runtime or Kestrel configuration may be changed without first identifying the real bottleneck with evidence.**

### 3.2 Bottleneck Investigation Work Items

| Factor | Evidence / Measurement Needed | Current Local Observation | Required Investigation | Owner / Link |
| --- | --- | --- | --- | --- |
| Load Generator Capacity | Generator CPU, event-loop lag, scheduler drift, socket usage, process count; separate host | Node client and target shared one host at 2000/5000 RPS; generator may contribute to saturation | Run generator on separate host; measure client CPU/event-loop; validate target schedule vs achieved; use k6 or multi-process generator for 5k | Performance/QA → LINK-OPS-008 |
| CPU Saturation | Per-core/total CPU of load generator, Proxy, destination, SQL; process CPU delta | Proxy CPU delta rose ~4 s (100) → 14.5 s (1000) → 20–22 s (2000/5000); shared-host total not isolated | Isolate components on hosts; capture per-process/per-core timelines during steady state | DevOps/Performance → LINK-OPS-008 |
| Thread Pool Starvation | `dotnet_thread_pool_thread_count_total`, queue length, injection rate; starvation counters | Thread-pool threads rose 5→14 (1000), 5→20 (2000), work-item growth high; no queue length at 1000 | Capture thread-pool queue/injection under 2000/5000 on staging; correlate latency spikes | Backend/Performance → LINK-OPS-008 |
| Connection Limits | Kestrel max concurrent connections/upgrades, active connections, Node agent maxSockets, IIS/VIP limits | 5000 attempt saw timeouts and ECONNREFUSED; active connections limited to keep-alive agents; local socket/backlog not profiled | Measure connections/backlog at proxy/generator; review Kestrel/IIS/VIP limits without changing until measured | Platform/Performance → LINK-OPS-008 |
| Network Socket Limits | Ephemeral port exhaustion/TIME_WAIT, TCP retransmits, loopback backlog, NIC queues | Loopback shared host; 5000 RPS had ECONNREFUSED; host adapter counters recorded but host-wide | Use separate hosts/NIC, capture `netstat`/ports/socket errors/TCP stats; verify ephemeral port ranges | Network/Performance → LINK-OPS-008 |
| Kestrel Configuration | Kestrel limits (connections, request headers/body, HTTP/1.1 vs HTTP/2), transport options | No Kestrel tuning performed; local server accepted queued workload at 2000 with high latency | Baseline config first; change only after profiling proves limit; A/B on staging | Backend/DevOps → LINK-OPS-008 |
| HTTP Connection Reuse | Keep-alive rate, new vs reused connections, agent maxSockets, connection lifetime | Node clients use keep-alive; max-sockets/inflight cap not fully profiled; 2000 backlog suggests queueing | Count reused/closed connections; test HTTP/1.1 keep-alive settings and load-generator pooling | Performance → LINK-OPS-008 |
| Logging Overhead | Serilog level/config, per-request middleware logging, YARP info logs, console vs async file sink | Local runs use Development console logging (Information); potential significant overhead at 2k/5k | Compare logging levels/async sink/file vs console under same load; isolate log I/O cost | Backend/DevOps → LINK-OPS-008 |
| Analytics Dispatcher | Queue depth, events dropped, flush batch/interval, ingestion latency | Fixed idle-only delay: 500 RPS queue 288→0, 1000 RPS 218→0, 0 dropped; pre-fix capped ~200 events/s | Re-test with high-rate analytics on staging; measure ingestion DB/queue backpressure and drop policy at 2k/5k | Backend/Performance → LINK-OPS-008/009 |
| GC | `dotnet_gc_collections_total`, GC heap allocated, pause time, gen2/LOH, server/workstation GC | Collections rose 3→18 (500), 3→36 (1000), ~17–20 at 2000/5000; heap/working set rose to 265 MB (2000), 581 MB (5000); not proven root cause | Capture GC pause/alloc timelines with runtime counters/events under baseline vs load; evaluate GC mode only after evidence | Backend/Performance → LINK-OPS-008 |
| Memory Allocation | Working set/private memory, allocations/request, LOH, pool rented bytes | Proxy RSS ~95–97 MB at 100–1000; 265 MB at 2000; 581 MB at 5000; 500 RPS analytics 119 MB | Profile allocation hot paths (`LinkResolverMiddleware`, YARP, JSON/serialization, logging); check leak vs queue growth | Backend/Performance → LINK-OPS-008 |
| Kernel Scheduling | Host CPU contention, priority/affinity, loopback/network stack, hypervisor/vCPU steal | Single-host shared generator+proxy+destination; Windows scheduling/loopback contention probable but unproven | Separate roles across hosts/VMs; capture CPU steal/DPC/interrupts and sched latency; document environment | DevOps/Performance → LINK-OPS-008 |

### 3.3 Performance Backlog Items

| ID | Item | Dependency | Owner | Acceptance / Evidence | Release Blocking |
| --- | --- | --- | --- | --- | --- |
| LINK-PERF-001 | Staging fixed-rate baseline & bottleneck profiling (all factors above) | LINK-OPS-008 | Performance/QA + Backend/DevOps | Measured per-factor evidence, identified bottleneck(s), documented analysis; local results compared, no unsupported capacity claim | Yes (Production) |
| LINK-PERF-002 | Runtime/Kestrel/config tuning **only after** LINK-PERF-001 identifies real bottleneck | LINK-PERF-001 | Backend/DevOps | Change approval + before/after evidence showing improvement without regression; no blind tuning | Yes (Production) |
| LINK-PERF-003 | Verify Analytics/RabbitMQ/Redis (L2) load behavior on staging | LINK-PERF-001, L2 implementation gate | Performance/QA + Backend | Queue/drop/backpressure/throughput evidence under L2 transports; redirect latency unaffected | Yes (L2 release/Production) |

### 3.4 Performance Exit Criteria

- `LINK-OPS-008` and `LINK-PERF-001` complete with real staging metrics and bottleneck analysis.
- Approved SLO/thresholds met for target profiles, or explicit Product/Engineering acceptance of scale limits with documented capacity.
- No unproven Runtime/Kestrel/GC changes in MVP checkpoint or Production release.
- Local loopback data kept as development baseline only; never labeled Production capacity.
