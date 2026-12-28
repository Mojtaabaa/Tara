# Operational Acceptance Checklist - TARA Link 1.0.0-rc.1

> Date: 2026-12-28 | Baseline frozen RC.1 (`7f393f1`; archive SHA-256 `cafc31ba...`).
> **Status rule:** all 24 items below are **Pending**. No item may be marked Completed/Passed without real Staging evidence attached to the release record. Local RC tests/labs are supporting evidence only and do not satisfy these operational items.
> **Blocking rule:** Yes = Production Release Blocker unless owner explicitly scopes feature off; conditional items remain blocking for any enabled feature. No deployment/access was executed in this mission.

## 1. Master Status Table

| ID | Title | Owner (Proposed) | Depends On | Release Blocking | Actual Status |
| --- | --- | --- | --- | --- | --- |
| LINK-OPS-001 | Staging Deployment | DevOps/Platform Lead | Owner inputs/approvals | Yes | Pending |
| LINK-OPS-002 | SQL Server 2022 Migration Validation | DBA + Backend Lead | 001 | Yes | Pending |
| LINK-OPS-003 | Real DNS TXT Validation | Network/DNS Admin + Backend Lead | 001,004 | Yes | Pending |
| LINK-OPS-004 | Real TLS Validation | Security Engineer + DevOps | 001 | Yes | Pending |
| LINK-OPS-005 | Trusted Proxy Validation | Security Engineer + Network Admin | 001,004 | Yes | Pending |
| LINK-OPS-006 | Backup and Restore Drill | DBA + DevOps | 001,002 | Yes | Pending |
| LINK-OPS-007 | Real Multi-Node HA | DevOps + QA Engineer | 001,005 | Yes | Pending |
| LINK-OPS-008 | HTTPS Fixed-Rate Load Testing | Performance/QA Engineer | 001,004,007 | Yes | Pending |
| LINK-OPS-009 | 24-Hour Soak Testing | Performance/QA + DevOps | 001,007,008 setup | Yes | Pending |
| LINK-OPS-010 | Production Rollback Drill | Release Manager + DevOps + DBA | 001,002,006 | Yes | Pending |
| LINK-OPS-011 | Independent Security Review | Security Lead + Product/Architecture | 004..008,010 | Yes | Pending |
| LINK-L4-OPS-001 | Real RASA Integration | Integration Lead + Security | 001,004 + contract/creds | Conditional (if notifications enabled) | Pending |
| LINK-L4-OPS-002 | Real RabbitMQ Integration | DevOps + Integration Lead | 001,006,007 | Conditional (if broker enabled) | Pending |
| LINK-L4-OPS-003 | Redis Failover Validation | DevOps + Security | 001,007 | Conditional (if Redis features/limiter) | Pending |
| LINK-L4-OPS-004 | External Webhook Delivery | Security + Integration Lead | 001,004 | Yes | Pending |
| LINK-L4-OPS-005 | Secret Manager Integration | Security + DevOps | 001, vault access | Yes | Pending |
| LINK-L4-OPS-006 | Webhook Secret Rotation Drill | Security + Operations | L4-OPS-004,005 | Yes for webhooks | Pending |
| LINK-L4-OPS-007 | API Consumer Credential Rotation Drill | Integration + Security | 001 | Yes for API consumers | Pending |
| LINK-L4-OPS-008 | Scheduled Report Delivery | Operations + Integration | L4-OPS-001,009 | Conditional (if reports enabled) | Pending |
| LINK-L4-OPS-009 | Notification Delivery | Integration + Operations | L4-OPS-001,005 | Conditional (if notifications enabled) | Pending |
| LINK-L4-OPS-010 | Multi-Node Worker Execution | DevOps + Backend Lead | 001,002,007,006,008 | Yes | Pending |
| LINK-L4-OPS-011 | API Consumer Integration with Enterprise Systems | Integration + Security | L4-OPS-007 | Conditional (if integration in scope) | Pending |
| LINK-L4-OPS-012 | GeoIP Data Source Validation | Backend + Security/Privacy | 001, data source/license | Conditional (if GeoIP enabled) | Pending |
| LINK-L4-OPS-013 | Disaster Recovery Validation | Release Manager + DBA + DevOps | 001,002,006,010 | Yes | Pending |

## 2. Detailed Operational Items (Required Fields)

### LINK-OPS-001 - Staging Deployment
- **Owner/Prerequisites/Deps:** DevOps/Platform Lead; approved owner checklist + completed `STAGING_INFRASTRUCTURE_REQUIREMENTS.md`; depends none (entry gate).
- **Servers/Access:** All Staging hosts per `STAGING_ARCHITECTURE.md`; admin/VPN/bastion, IIS/OS/DB/network/secret-store/backup/monitoring access (least privilege).
- **Execution/Commands:** Follow `STAGING_DEPLOYMENT_RUNBOOK.md` steps 1-18 (preflight, package verify via `scripts\Test-TaraLinkRcPackage.ps1`, runtime/IIS, backup, migration, Management API, Console, Data Plane nodes, Node Agent, workers, Redis, RabbitMQ, DNS, TLS, secrets, health, snapshot smoke) with flags controlled. No Production changes.
- **Acceptance/Evidence:** Isolated Staging deployed with healthy API/Console/Proxy A/B; package hash/checksums verified; health/metrics/login/smoke evidence; config/secret references documented; no secrets in logs/artifacts.
- **Rollback:** Stop/remove new sites or restore prior Staging version/config; restore DB backup if changed; revert DNS/TLS/IIS changes; keep flags off.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-OPS-002 - SQL Server 2022 Migration Validation
- **Owner/Prereqs/Deps:** DBA + Backend Lead; L1+L4/RC migrations including `20261228112531_RC_DistributedCoordination`; depends 001 + verified backup.
- **Servers/Access:** Staging SQL Server 2022 Enterprise instance/DB; DBA login/backup/restore permissions; no Production DB access.
- **Execution/Commands:** Backup DB; run duplicate delivery precheck SQL (see `FINAL_DATABASE_REVIEW.md`); apply `scripts\tara-link-migrations-idempotent.sql` via `sqlcmd` with secret-injected auth; verify `__EFMigrationsHistory`, schema/indexes/data integrity/query performance; test rollback/restore.
- **Acceptance/Evidence:** Migration succeeds on SQL Server 2022 without data loss/corruption; idempotent re-run safe; app health/smoke pass; backup restore to clean DB verified; evidence SQL logs/row counts/query plans.
- **Rollback:** Stop services/traffic; restore pre-migration DB backup; deploy prior binaries/config if needed; no destructive manual downgrade.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-OPS-003 - Real DNS TXT Validation
- **Owner/Prereqs/Deps:** Network/DNS Admin + Backend Lead; staging short domain + TXT change access; depends 001/004 (HTTPS host for verification).
- **Servers/Access:** Staging DNS zone, approved resolvers, short domain, Management API/domain feature enabled controlled.
- **Execution/Commands:** Create domain via UI/API; publish `_tara-link.<host>` TXT token; verify via `Resolve-DnsName`/approved resolvers; call verify `DnsTxt`; test wrong token/NXDOMAIN/removal recheck; use `scripts\Validate-TaraLinkDnsTls.ps1 -SkipTls` as appropriate.
- **Acceptance/Evidence:** TXT resolves from approved resolvers within TTL; domain Verified via DnsTxt (not AdminApproval bypass); failure status recorded accurately without false verify; token not leaked in evidence/logs.
- **Rollback:** Remove/revert staging TXT/domain records; keep feature/domain disabled; no Production DNS change.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-OPS-004 - Real TLS Validation
- **Owner/Prereqs/Deps:** Security Engineer + DevOps; Staging TLS certs/bindings for short domain/API/Console; depends 001.
- **Servers/Access:** Staging edge/IIS/VIP cert store; TLS test host; no public management exposure.
- **Execution/Commands:** Validate chain/trust/SAN/host/expiry/protocol >=1.2/key strength; verify HTTPS redirect/API/Console; run `Validate-TaraLinkDnsTls.ps1 -Domain <host> -TlsHost <host> -TlsPort 443 -HttpPath /health/ready ...` as applicable; verify `/metrics`/`/health/details` inaccessible from public/client network; check security headers/HSTS/cache-control no-store.
- **Acceptance/Evidence:** Valid cert trusted by clients; HTTPS works and HTTP behavior per policy; private endpoints not publicly accessible; JSON/scan/cert chain/redacted thumbprint evidence.
- **Rollback:** Restore previous IIS/VIP binding/cert; disable site/edge if TLS invalid.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-OPS-005 - Trusted Proxy Validation
- **Owner/Prereqs/Deps:** Security Engineer + Network Admin; approved edge/VIP/forwarded-header topology; depends 001/004.
- **Servers/Access:** Edge/VIP/IIS/API/Proxy config access; test clients for spoofed headers.
- **Execution/Commands:** Configure trusted proxies/forwarded headers per `TRUSTED_PROXY_GUIDE.md`; test real client IP propagation, spoofed `X-Forwarded-For`/Host injection, hop count, rate/allowlist behavior, tenant/IP allowlist enforcement; verify management endpoints not bypassed via header.
- **Acceptance/Evidence:** Forwarded header algorithm rejects/ignores untrusted values; correct client IP/rate/allowlist behavior; host header validation per policy; evidence requests/responses/logs.
- **Rollback:** Restore previous proxy/IIS/forwarded-header config; disable edge path if misconfigured.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-OPS-006 - Backup and Restore Drill
- **Owner/Prereqs/Deps:** DBA + DevOps; verified Staging SQL/LKG/config backup paths and restore permissions; depends 001/002.
- **Servers/Access:** Staging DB/backup storage/LKG/config folders/secret-store recovery procedure; restore target.
- **Execution/Commands:** Execute full backup; restore to clean DB/server; restore LKG/snapshot/config per `DISASTER_RECOVERY_PLAN.md`; validate integrity/health/smoke/audit counts; record RPO/RTO; repeat restore verification.
- **Acceptance/Evidence:** Backup restorable with data/audit/schema intact; services/redirects/critical flows recover; RPO/RTO measured and owner-approved.
- **Rollback:** Use original Staging DB/files if restore target invalid; do not overwrite Production; retain backups.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-OPS-007 - Real Multi-Node HA
- **Owner/Prereqs/Deps:** DevOps + QA Engineer; >=2 independent Data Plane nodes + Node Agent + Management API on separate VMs/hosts; depends 001/005.
- **Servers/Access:** Staging Node A/B, Edge/VIP, Management API, SQL; host console/metrics/log access; allowed failure injection window.
- **Execution/Commands:** Publish/update/rollback snapshots to both nodes; verify checksums/LKG; kill/restart one node, Edge failover, isolate Control Plane; test invalid/corrupt snapshot rejection/LKG recovery; verify redirects continue and catch-up; document per-node L3 counter limitation.
- **Acceptance/Evidence:** Node failure/Control Plane outage handled per design; both nodes serve correct snapshot/LKG/rollback; no traffic/data corruption; logs/metrics/timelines.
- **Rollback:** Stop failure injection; restore nodes/snapshots prior version; disable resolver/traffic if needed.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-OPS-008 - HTTPS Fixed-Rate Load Testing
- **Owner/Prereqs/Deps:** Performance/QA Engineer; independent load generator host + Staging HTTPS topology; depends 001/004/007; see `PERFORMANCE_QUALIFICATION_PLAN.md`.
- **Servers/Access:** Staging Edge/Proxy/API/DB/Redis/RabbitMQ/monitoring + separate generator; approved test window; no Production/external load.
- **Execution/Commands:** Run P-01..P-12 profiles with independent generator (100/500/1000/2000; 5000 only with approval); record offered/actual/P50/P95/P99/max/errors/dropped/CPU/RAM/GC/ThreadPool/queue/SQL/Redis/network/metrics per phase.
- **Acceptance/Evidence:** Meets owner-approved `PROPOSED_SLO.md` objectives for required profiles; no unbounded growth/connection leak; generator/server separated; 2000 RPS analysis/decision; results JSON/CSV/logs committed to release evidence.
- **Rollback:** Stop load/cleanup synthetic data; restore Staging config/data if changed; no Production changes.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-OPS-009 - 24-Hour Soak Testing
- **Owner/Prereqs/Deps:** Performance/QA + DevOps; stable Staging setup from 008; depends 001/007/008 setup.
- **Servers/Access:** Same Staging topology + monitoring/log retention; 24h approved window.
- **Execution/Commands:** Run approved steady load (initial 1000 RPS or lower agreed) for 24h; optionally periodic control-plane updates; monitor memory/GC/handles/queues/DB growth/errors/latency/worker health; record observations (`Record-SoakObservation.ps1`/adapted).
- **Acceptance/Evidence:** Stable latency/error within approved SLO; no unbounded memory/queue/handle/connection growth; no leaks/corruption; full 24h timeline/metrics.
- **Rollback:** Stop load; restore/clean Staging if degradation; document defects/thresholds.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-OPS-010 - Production Rollback Drill
- **Owner/Prereqs/Deps:** Release Manager + DevOps + DBA; installed Staging version + previous approved version/config/DB backup; depends 001/002/006.
- **Servers/Access:** Staging IIS/API/Proxy/Console/DB/secret-store access; maintenance window.
- **Execution/Commands:** Rehearse `ROLLBACK_PLAN.md`: disable flags/restart; rollback binaries/config/Console; snapshot/LKG rollback; DB restore if applicable; verify health/smoke; measure duration; record any gaps in docs/scripts.
- **Acceptance/Evidence:** Rollback restores previous healthy state/data/redirects without secrets leakage or broken config; timed/recorded procedure; owner sign-off.
- **Rollback:** If rollback fails, escalate/restore backup and keep Staging blocked; no Production action.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-OPS-011 - Independent Security Review
- **Owner/Prereqs/Deps:** Security Lead + Product/Architecture; independent reviewer/pen-test; depends 004..008,010 evidence.
- **Servers/Access:** Staging test accounts/endpoints/synthetic data + code/package/architecture docs; controlled test scope/authorization.
- **Execution/Commands:** Independent review/pen-test of L1-L4/Staging: auth/JWT/OIDC/mTLS, RBAC/tenant isolation, API keys, webhooks/HMAC/SSRF, sensitive links, Redis/SQL fail-closed, secrets storage/redaction, headers/CORS/CSRF, uploads/exports/QR, rate limits, dependency/license/secret scan, cloud/infra config; triage findings.
- **Acceptance/Evidence:** No open Critical/High; findings resolved or owner-waived with risk acceptance; signed report/retest evidence; vulnerability/secret scans current.
- **Rollback:** N/A for review; if finding critical, disable feature/flags or rollback deployment per incident.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-L4-OPS-001 - Real RASA Integration
- **Owner/Prereqs/Deps:** Integration Lead + Security; approved RASA Sandbox contract/endpoint/credentials/network; depends LINK-OPS-001/004.
- **Servers/Access:** Staging RASA endpoint/secret-store entry, Management API config, network allowlist; no Production RASA/customer data.
- **Execution/Commands:** Confirm contract/auth; set `Tara:Integrations:Rasa:Enabled=true`, BaseUrl, ApiKey via secret store (+ private allowlist only if approved); create rules/trigger events; verify real `Sent`/`rasa-http`/messageId, timeout/retry/dedup/DLQ/failure mapping; confirm test double off and no secrets in logs.
- **Acceptance/Evidence:** Real RASA accepts/returns messageId; statuses/retries/dedup correct; SSRF policy/allowlist validated; redacted request/response/provider receipts/staging logs; owner sign-off.
- **Rollback:** Set `Rasa:Enabled=false`/restore test-double disabled config; restart Management API; revert allowlist; keep notifications disabled if needed.
- **Blocking/Status:** Conditional blocker if notifications enabled; **Pending**.

### LINK-L4-OPS-002 - Real RabbitMQ Integration
- **Owner/Prereqs/Deps:** DevOps + Integration Lead; Staging RabbitMQ vhost/credentials/topology; depends LINK-OPS-001/006/007.
- **Servers/Access:** Staging RabbitMQ + management UI (restricted) + secret store; Management API/outbox access.
- **Execution/Commands:** Set `Tara:Integrations:RabbitMq:Enabled=true` with secret-store creds; verify actual publish/confirm/consume; test duplicate/consumer restart/broker outage/retry/DLQ/queue growth/backpressure/recovery; inspect outbox SentUtc/attempts; verify redirect hot path unaffected.
- **Acceptance/Evidence:** Real broker publish/consume metrics, retry/DLQ/outage/recovery logs, outbox stats; at-least-once semantics documented; no secret leak.
- **Rollback:** Set Enabled=false/restore config; stop broker connection; do not purge broker queues/data without approval; outbox remains retryable.
- **Blocking/Status:** Conditional blocker if broker outbox mode enabled; **Pending**.

### LINK-L4-OPS-003 - Redis Failover Validation
- **Owner/Prereqs/Deps:** DevOps + Security; Staging Redis/HA with credentials/network; depends LINK-OPS-001/007; any distributed limiter requires ADR/approval (not implemented in RC.1).
- **Servers/Access:** Staging Redis nodes, Management API/Proxy, monitoring/logs; failure injection window.
- **Execution/Commands:** Real connection/TLS/auth/cache invalidation/expiry; simulate outage/reconnect/failover; verify L2 sensitive links fail closed and ordinary redirects continue; if distributed rate limiter later approved, validate atomic/multi-node behavior; document per-node limiter limitation in RC.1.
- **Acceptance/Evidence:** Failover/outage/recovery timeline, redirect/sensitive-link behavior, Redis metrics/logs; no fail-open sensitive link; owner decision on distributed limiter.
- **Rollback:** Restore Redis config/topology; disable Redis-dependent optional features; keep L2 fail-closed semantics.
- **Blocking/Status:** Conditional blocker if Redis features/sensitive links/distributed limiter required; **Pending**.

### LINK-L4-OPS-004 - External Webhook Delivery
- **Owner/Prereqs/Deps:** Security + Integration Lead; approved staging/external HTTPS receiver, TLS/egress/firewall, subscription secret exchange; depends LINK-OPS-001/004.
- **Servers/Access:** Receiver endpoint/cert, Staging API/worker egress, secret store; no unapproved private-network access.
- **Execution/Commands:** Create HTTPS subscription; verify HMAC/timestamp/dedupe; inject timeout/5xx/429/connection drop/DLQ/manual replay; rotate subscription secret; test SSRF (loopback/private/IPv6-mapped/metadata/DNS rebinding/redirect) rejects; verify redaction/no payload secrets.
- **Acceptance/Evidence:** Receiver-side signature verification/dedupe logs; delivery history/stats/DLQ/replay/audit; rotation/SSRF/failure evidence; no secrets logged.
- **Rollback:** Disable/pause/delete subscription; set `WebhooksEnabled=false` if systemic; restore previous config; audit/list deliveries.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-L4-OPS-005 - Secret Manager Integration
- **Owner/Prereqs/Deps:** Security + DevOps; approved vault/secret store identities/ACLs/policy; depends LINK-OPS-001.
- **Servers/Access:** Secret manager + service identities + staging hosts; authorized security operator.
- **Execution/Commands:** Store all secrets listed in `STAGING_INFRASTRUCTURE_REQUIREMENTS.md` (DB/JWT/OIDC/node/ingest/webhook key ring/RabbitMQ/RASA/TLS/service accounts) in vault; inject runtime via config override/env; verify ACL/audit/rotation/restart; scan logs/artifacts/package for secrets.
- **Acceptance/Evidence:** No real secret in repo/config files/package; runtime retrieval proof/redacted audit; ACL/rotation/restart tests; secret scan clean.
- **Rollback:** Revert config/injection references to previous working version; rotate any exposed secret; never commit values.
- **Blocking/Status:** **Release Blocker**; **Pending**.

### LINK-L4-OPS-006 - Webhook Secret Rotation Drill
- **Owner/Prereqs/Deps:** Security + Operations; Staging subscription/receiver, key ring config, secret manager; depends LINK-L4-OPS-004/005.
- **Servers/Access:** Staging Management API nodes, secret manager, receiver, maintenance window.
- **Execution/Commands:** Rotate subscription secret via API/UI; update receiver; verify old signature rejected/new accepted; rotate `SecretEncryptionKey` with new `SecretEncryptionKeyId` + old in `SecretEncryptionPreviousKeys` on all nodes; verify old ciphertext decrypts; run `Reencrypt` maintenance procedure (approved tool/procedure); restart nodes and verify.
- **Acceptance/Evidence:** Signature before/after, decrypt/restart logs, key-id config evidence, audit; no secret leakage.
- **Rollback:** Restore prior key ring/secret config if receiver compatibility issue; old key contained in previous-key ring during transition; never delete old key until re-encryption verified.
- **Blocking/Status:** Blocker for webhook production enablement; **Pending** (only local key-ring unit test exists).

### LINK-L4-OPS-007 - API Consumer Credential Rotation Drill
- **Owner/Prereqs/Deps:** Integration Lead + Security; Staging API consumer/client harness/secret manager; depends LINK-OPS-001.
- **Servers/Access:** Staging Management API + secret manager + enterprise/test client.
- **Execution/Commands:** Create consumer with least scopes/CIDR/expiry; verify one-time secret; rotate via API/UI update client/secret store; verify old key 401/new key 200 immediately; deactivate/reactivate/revoke; test expired/IP-denied; review usage/audit.
- **Acceptance/Evidence:** Redacted statuses/timings, audit/usage rows, secret-store update evidence, revocation output; no secret in logs/DB/events.
- **Rollback:** Issue new credential/rotate back to old stored secret if needed; revoke compromised key; preserve audit.
- **Blocking/Status:** Blocker for API consumer production enablement; **Pending** (local API/E2E rotation checks only).

### LINK-L4-OPS-008 - Scheduled Report Delivery
- **Owner/Prereqs/Deps:** Operations + Integration Lead; Staging report definitions, storage/recipients/notification path; depends LINK-L4-OPS-001/009.
- **Servers/Access:** Staging Management API/workers DB storage, notification channel, timezone/time-sync monitored.
- **Execution/Commands:** Create Daily/Weekly/Monthly/Custom Environment/Tenant/Campaign CSV/XLSX reports; verify scheduler/manual run/download, sanitization, permissions, Rasa channel real delivery or bounded failure; test worker restart/lease renewal/retention behavior.
- **Acceptance/Evidence:** Run history/content samples/downloads, scheduler/worker logs, delivery receipts/failure evidence; no duplicates/corruption.
- **Rollback:** Disable/pause/delete reports; set ScheduledReportsEnabled=false if systemic; restore prior config; existing runs retained.
- **Blocking/Status:** Conditional blocker if scheduled reports enabled; **Pending** (local CSV + test double only).

### LINK-L4-OPS-009 - Notification Delivery
- **Owner/Prereqs/Deps:** Integration + Operations; Staging notification rules/recipients + real RASA/email/SMS provider; depends LINK-L4-OPS-001/005.
- **Servers/Access:** Staging Management API/worker + provider endpoint/credentials/monitoring.
- **Execution/Commands:** Create rules event/channel/severity/recipients; trigger events; verify real delivery/status/provider message id; test dedupe/cooldown/retry/timeout/provider failure/DLQ; verify no raw PII/secrets; confirm test double only gives Simulated not Sent.
- **Acceptance/Evidence:** Provider receipts/status, failure/DLQ/retry evidence, rule/event audit, redacted logs; no false Sent.
- **Rollback:** Set `NotificationsEnabled=false`/disable rules; restore config; provider delivery cannot be unsent—document; keep audit.
- **Blocking/Status:** Conditional blocker if notifications enabled; **Pending** (local test double only).

### LINK-L4-OPS-010 - Multi-Node Worker Execution
- **Owner/Prereqs/Deps:** DevOps + Backend Lead; >=2 Staging Management API hosts sharing SQL Server 2022; depends LINK-OPS-001/002/007/006/008.
- **Servers/Access:** Two+ Management API hosts, SQL Server, optional broker/Redis, clock monitoring; worker logs/metrics access.
- **Execution/Commands:** Deploy workers enabled; run concurrent quota creates + outbox/webhook/notification/report/bulk job/automation/probe workloads; inject process crash/restart/lease expiry/clock skew/DB outage/graceful shutdown; verify claims/leases/fencing/renewal, no duplicate destructive effects, recovery, redirects unaffected.
- **Acceptance/Evidence:** Multi-host logs/DB claim/lease snapshots/concurrent outputs/outage timelines; quota boundaries hold; no corruption; known at-least-once semantics documented.
- **Rollback:** Stop extra hosts/workers; set flags/workers off; restore previous config/binaries; clear expired leases via app behavior, no manual DB hacks without approval.
- **Blocking/Status:** **Release Blocker**; **Pending** (local 2-process LocalDB lab 9/9 only).

### LINK-L4-OPS-011 - API Consumer Integration with Enterprise Systems
- **Owner/Prereqs/Deps:** Integration Lead + Security; owner-selected enterprise system(s) staging test access/credentials; depends LINK-L4-OPS-007 + SDK validation.
- **Servers/Access:** Staging TARA API/SDK + approved enterprise system test endpoint (no changes to external system repositories/environments without approval).
- **Execution/Commands:** Integrate selected system(s) (JAM/LMS/TMS/RAAVI/CDN or other approved) via REST/`.NET`/TS SDK using scoped API consumer; verify create/read/update/idempotency/webhook/events/rate limit/error contract; document use case/contract/auth/scopes/sample/rollback per `ENTERPRISE_INTEGRATION_PILOT_PLAN.md`.
- **Acceptance/Evidence:** Approved integration passes against Staging with least scope/IP/expiry/rotation; signature/idempotency/errors verified; audit/usage/logs/owner approval; external system unchanged outside approved change.
- **Rollback:** Disable/revoke consumer; restore previous integration config; notify integration owner; external changes only per approved external rollback.
- **Blocking/Status:** Conditional blocker if enterprise integration in release scope; **Pending** (JAM/LMS/TMS/RAAVI/CDN adapters not implemented; pilot plan only).

### LINK-L4-OPS-012 - GeoIP Data Source Validation
- **Owner/Prereqs/Deps:** Backend + Security/Privacy; approved GeoIP data source/license/update path + privacy approval; depends LINK-OPS-001.
- **Servers/Access:** Staging GeoIP DB/service/data, staging hosts, privacy/security reviewer.
- **Execution/Commands:** Enable GeoIp with approved data; validate country/region accuracy samples, license/update cadence, privacy/minimisation/retention, unknown country/missing DB/failure behavior, routing/analytics impact/load; verify no raw IP leak in logs/exports beyond policy.
- **Acceptance/Evidence:** Accuracy/license/update/privacy approvals; failure tests degrade safely; data/evidence report.
- **Rollback:** Disable `GeoIp:Enabled`; restore previous config/data; keep ordinary redirects unaffected.
- **Blocking/Status:** Conditional blocker if GeoIP enabled; **Pending** (GeoIP disabled locally).

### LINK-L4-OPS-013 - Disaster Recovery Validation
- **Owner/Prereqs/Deps:** Release Manager + DBA + DevOps; approved RPO/RTO/backup policy + staging backup/restore path; depends LINK-OPS-001/002/006/010.
- **Servers/Access:** Staging DB/backup/LKG/snapshot/secret-store recovery + hosts; authorized DR window.
- **Execution/Commands:** Execute `DISASTER_RECOVERY_PLAN.md` scenarios: SQL restore clean DB, Control Plane restore/flags rollback, Proxy LKG restore/republish, broker/Redis outage/recovery, secret recovery/key ring, verification/duplicate precheck/health/smoke; measure RPO/RTO; record gaps.
- **Acceptance/Evidence:** Approved RPO/RTO met; data/services/redirects/sensitive links restored; no secret leak; repeatable; backup/restore logs/timings, validation outputs, owner sign-off.
- **Rollback:** If drill fails, keep Staging blocked; restore original state/backup; document/retest; no Production action.
- **Blocking/Status:** **Release Blocker**; **Pending**.

## 3. Evidence Record Template (Per Item)

```
Item ID:
Executor / Owner:
Date/Time UTC:
Environment / Hosts / Package SHA-256:
Prerequisites & Access confirmed:
Commands / Procedure executed:
Raw evidence location(s) (redacted, no secrets):
Acceptance criteria result (Pass/Fail/Blocked):
Defects/Findings & links:
Rollback performed/verified:
Owner sign-off:
Actual Status (Pending/In Progress/Completed/Blocked):
```
No item completed until evidence reviewed by owner/QA/security/ops as applicable.
