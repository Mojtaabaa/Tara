# Staging Validation Plan - TARA Link 1.0.0-rc.1

> Date: 2026-12-28 | Baseline frozen RC.1 (`7f393f1`, package SHA-256 `cafc31ba...`) | Status: **Ready to Execute After Owner Approval; Not Executed**.
> Every scenario requires real Staging evidence; local test/lab results in `FINAL_*`/`DISTRIBUTED_*`/`SDK_VALIDATION_REPORT` do not satisfy Staging validation. No scenario is marked Passed until evidence is attached to `OPERATIONAL_ACCEPTANCE_CHECKLIST.md`.

## 1. Execution Preconditions

- Owner approvals (`OWNER_APPROVAL_CHECKLIST.md`), completed infrastructure inputs, isolated Staging topology (`STAGING_ARCHITECTURE.md`), package integrity verified (`Test-TaraLinkRcPackage.ps1`), runbook steps 1-18 complete with all Link/L4/RASA/RabbitMQ flags off except controlled baseline enablement.
- Synthetic staging data only: staging environment/tenants/domain/link slugs; no customer data or Production secrets.
- Evidence directory/process per organization (e.g., `evidence/` controlled storage; redact secrets/tokens/PII).
- Known RC.1 test flakiness `RC1-TS-01..03` (`TEST_STABILITY_REPORT.md`): record retries/flakes honestly; do not hide/skip; if deterministic gate required, deploy approved `1.0.0-rc.2` after changelog/version bump.

## 2. Functional Validation Matrix

| ID | Scenario | Procedure (Staging) | Acceptance Criteria | Required Evidence | Blocking |
| --- | --- | --- | --- | --- | --- |
| F-01 | Full L1-L4 Regression (API + UI) | Run staging-adapted regression suite/manual smoke against Staging API/Console/Proxy; synthetic data; flags enabled per approved activation plan | All mandatory L1-L4 workflows pass; no unexpected 5xx/console/page errors; known flake policy documented | Test run logs/results, screenshots (redacted), health/metrics | Yes |
| F-02 | Domain Verification | Create staging short domain; configure real DNS TXT; verify via DnsTxt; test wrong token/NXDOMAIN/removal; verify state/audit | TXT resolves from approved resolvers; verified status only with real token; failures recorded without false verify; token not leaked | DNS query output, API/UI evidence, audit | Yes (`LINK-OPS-003`) |
| F-03 | Link Creation/Lifecycle | Create/edit/disable/enable/delete/restore/purge/duplicate with ETag/Idempotency; tenant isolation; quota checks | Correct statuses/ETags/idempotency; tombstone/purge policy; audit; no cross-tenant access | API outputs, audit/DB evidence | Yes |
| F-04 | Redirect & Hot Path | Publish snapshot; redirect synthetic domain through Edge->Proxy A/B; test 301/302/303/307/308, query policy, disabled/expired/not-found/503 pages | Correct redirect/status; snapshot served; fail-closed 503 when no eligible destination; no SQL/Redis/RabbitMQ dependency on ordinary redirect | curl outputs/headers, proxy logs/metrics | Yes |
| F-05 | Secure Links (L2) | Password-protected, single-use, limited-use concurrent requests, schedule, revocation, HEAD/prefetch; Redis available/unavailable; SQL available/unavailable behavior | Password hash/verify/brute-force protection; atomic usage limit exactly; no replay/double spend; Redis outage fail-closed for sensitive links; SQL remains source of truth | API/redirect evidence, SQL usage rows, Redis/SQL failure test outputs | Yes |
| F-06 | QR | Generate PNG/SVG/logo/templates/download; scan with real mobile/decoder(s) across sizes/URLs including known RC.1 edge sizes (512 etc.); verify formula/payload safety | Scans reliably across approved sizes; SVG contains only short URL; permissions enforced; note RC.1 `RC1-TS-01` size risk and record if using rc.1 vs rc.2 | PNG/SVG samples, decoder/scanner outputs, permission evidence | Yes (QR release scope) |
| F-07 | Analytics | Generate redirect/click traffic; verify ingestion/dedup/rollups/advanced analytics/exports/retention; CSV/XLSX sanitization | Events counted per spec; no double-count; tenant/dimension filters; export permissions/sanitization; retention worker valid | Ingestion logs, analytics API/UI evidence, export samples | Yes |
| F-08 | Smart Routing / Rules / Simulator / Health | Publish destinations/rules/algorithms/experiments/health policies; test simulator (zero writes); live proxy routing, failover/503, A/B split/conversion, health probe/manual override | Same shared engine decisions simulator vs proxy; rules precede experiments; failover/503; stable hash; experiments analytics honest; probe safety | API/config/simulator outputs, proxy redirects, traces, health history | Yes (L3 scope) |
| F-09 | Campaigns / UTM / Conversions | Create campaign/UTM/attach links; preview/apply preserving query; record conversions/idempotency/attribution; campaign analytics | Lifecycle transitions correct; UTM correct; conversion idempotency/attribution/late/anti-abuse; conversion rate Not Available without denominator | API/UI outputs, conversion rows, report | Yes |
| F-10 | Webhooks | Create subscription HTTPS (staging receiver); verify HMAC/timestamp/dedupe; trigger events; simulate timeout/5xx/429/DLQ/replay; rotate secret; SSRF tests | Valid signatures/receiver dedupe; retries/circuit/DLQ/replay/audit; rotation works; SSRF blocked; redaction | Receiver logs, delivery history/stats, rotation/SSRF evidence | Yes (if enabled) |
| F-11 | Notification Rules / RASA | Create rules/channels/recipients; trigger events; verify dedup/cooldown/retries; with approved RASA Sandbox verify real `Sent`/provider ids; otherwise test double `Simulated` only | Real RASA delivery/status if enabled; no false Sent from test double; bounded retries/DLQ; no PII/secrets | Notification history/provider receipts, RASA logs | Yes if notifications enabled (`LINK-L4-OPS-001/009`) |
| F-12 | Scheduled Reports | Create scopes/frequencies/channels/formats; manual/scheduled runs; download CSV/XLSX; Rasa channel delivery; permissions/pause/delete | Accurate/sanitized content; schedule runs once/lease; view vs export permissions; delivery receipt | Run history/download samples, scheduler logs, delivery evidence | Yes if enabled (`LINK-L4-OPS-008`) |
| F-13 | API Consumers / Policies / Quotas / Dashboard | Create policy/tenant override/quota limits/apps/ownership/API consumers; test scopes/IP/expiry/rotate/revoke/usage/401/403/409/429; enterprise dashboard | Effective policy non-weakening; hard quotas across multi-host; API key lifecycle; tenant isolation; dashboard metrics correct | API/UI evidence, DB/audit, multi-host outputs | Yes |
| F-14 | SDK Integration | Use `.NET` and TypeScript SDKs from separate client host against Staging API (not in-process); create/read/update/disable/ETag/idempotency/pagination/error/rate-limit/cancellation; scoped API consumer | SDKs work over HTTPS/Staging; errors mapped; no secret logging; local package artifacts verified | Client logs/samples, API audit, package hashes | Yes |

## 3. Infrastructure Validation Matrix

| ID | Scenario | Procedure | Acceptance / Evidence | Blocking |
| --- | --- | --- | --- | --- |
| I-01 | SQL Server 2022 Migration | Backup -> precheck duplicate query -> apply idempotent script -> verify migrations history/schema/data/app health; backup restore test | Migration succeeds transactionally on real SQL Server 2022; no data loss; restore verified; pending model absent (RC package) | Yes (`LINK-OPS-002/006`) |
| I-02 | Redis Connectivity | Real connection/auth/TLS/cache/expiry/invalidation; multi-node behavior; outage/recovery/failover | Operations/cache behavior correct; ordinary redirect unaffected in outage; sensitive links fail-closed; failover documented | Yes (`LINK-L4-OPS-003`) |
| I-03 | RabbitMQ Delivery | Real publish/confirmation/consume/duplicate/consumer restart/broker outage/retry/DLQ/queue growth/backpressure | Events delivered idempotently/at-least-once documented; retry/DLQ/outage recovery; outbox status; redirect unaffected | Yes if enabled (`LINK-L4-OPS-002`) |
| I-04 | DNS TXT | Real staging short domain TXT verification with approved resolvers/TTL; failure cases | `F-02` criteria; real resolver output | Yes (`LINK-OPS-003`) |
| I-05 | TLS Validation | Certificate chain/SAN/expiry/protocol>=1.2/key; HTTPS short-link and API/Console; CSP/HSTS/headers; health/metrics not public | TLS valid; no cert validation bypass; private endpoints not exposed | Yes (`LINK-OPS-004`) |
| I-06 | Trusted Proxy | Validate forwarded headers/IP/CIDR chain from edge through Proxy/API; spoofed X-Forwarded-For rejection; rate/allowlist behavior | Client IP/trusted proxy semantics correct; spoofing ignored/rejected; documented topology | Yes (`LINK-OPS-005`) |
| I-07 | Multi-Node Synchronization | Publish/update/rollback snapshots with two Proxy Nodes/Node Agents; node failure/restart/LKG load/catch-up/checksum | Both nodes serve published snapshot; LKG/rollback/invalid snapshot rejection; per-node L3 counter limitation documented | Yes (`LINK-OPS-007`) |
| I-08 | Worker Coordination | Two+ Management API hosts sharing SQL DB; trigger outbox/webhook/notification/reports/bulk/automation/probe; crash/restart/lease expiry/clock skew | No duplicate destructive processing; claims/leases/fencing work across hosts; redirect unaffected; logs/metrics | Yes (`LINK-L4-OPS-010`) |
| I-09 | Quota Enforcement | Concurrent link/domain/webhook/API consumer/conversion requests across 2+ API hosts; quota boundaries; SQL rollback; API restart | Only allowed count succeeds; conflicts 409/429; rollback/restart consistency; no overrun | Yes |
| I-10 | Backup and Restore | SQL backup/restore to clean DB; LKG/snapshot/config backup; service accounts/secrets restore; verify smoke | Restored Staging works; RPO/RTO approved; data/audit intact; documented | Yes (`LINK-OPS-006`/`LINK-L4-OPS-013`) |

## 4. Resilience Validation Matrix

| ID | Scenario | Procedure | Acceptance / Evidence | Blocking |
| --- | --- | --- | --- | --- |
| R-01 | Control Plane Failure | Stop/isolate Management API during load; verify existing Proxy redirects continue; recover API; verify catch-up | Redirects continue from loaded snapshot; management endpoints unavailable as expected; recovery/no data corruption | Yes |
| R-02 | Data Plane Failure | Stop/fail Node A; verify Node B serves; restart Node A; verify LKG/catch-up | Zero/minimal disruption per SLO; node restarts/catches up; no bad snapshot accepted | Yes |
| R-03 | Worker Failure | Kill Management API/worker process mid-outbox/delivery; restart; verify leases expire/reclaim/fencing | No duplicate destructive effects; pending retries complete; stale result rejected; documented at-least-once delivery | Yes |
| R-04 | SQL Failure | Simulate SQL outage/recovery (approved maintenance/failover); verify redirect hot path continues; management/worker behavior fail-safe | Ordinary redirects unaffected (snapshot in memory); sensitive links fail-closed per L2; workers retry/recover; no data loss | Yes |
| R-05 | Redis Failure | Stop/failover Redis; verify ordinary redirects unaffected; sensitive links fail closed; reconnect/cache recover | Per `I-02`/`F-05`; sensitive links never fail open | Yes if Redis features/sensitive links used |
| R-06 | RabbitMQ Failure | Stop broker/block connection; verify outbox deferred/retry; restart/recover; verify no lost event/duplicate policy | Outbox retries/DLQ; redirects unaffected; recovery confirmed | Yes if enabled |
| R-07 | LKG Recovery | Corrupt/missing current snapshot; restart node; verify valid LKG load/reject corrupt/checksum | Node serves LKG; invalid/checksum mismatch rejected; alert/evidence | Yes |
| R-08 | Snapshot Rollback | Publish vN/vN+1; rollback to vN; verify both nodes/LKG/version/checksum consistency | Both nodes serve vN; checksum/manifest consistent; rollback does not break files | Yes |
| R-09 | Backup and Restore | Execute backup/restore drill per `DISASTER_RECOVERY_PLAN.md`; measure RPO/RTO; restore services | Services/data/redirects/sensitive links restored; RPO/RTO met/approved; gaps tracked | Yes (`LINK-L4-OPS-013`) |

## 5. Security Validation Matrix

| ID | Scenario | Procedure | Acceptance / Evidence | Blocking |
| --- | --- | --- | --- | --- |
| S-01 | Cross-Tenant Access | Create two synthetic tenants/envs/users/consumers; attempt IDOR/list/update/delete/ownership/conversion/report/webhook/policy access across tenants/scopes | No cross-tenant/environment data access/mutation; 403/404 per policy; audit | Yes |
| S-02 | API Key Rotation | Rotate/deactivate/reactivate/revoke/expired/IP-denied consumer; verify old key 401 new 200; usage/quota/audit | Immediate old-key invalidation; scope/env/tenant/IP enforcement; no raw secret in logs/DB/events | Yes (`LINK-L4-OPS-007`) |
| S-03 | Webhook Secret Rotation | Rotate subscription secret + key ring rotation/reencrypt across nodes/restarts; verify old/new signatures/decrypt | Rotation works; old secret rejected; stored secrets decrypt across restart; no secret exposure | Yes (`LINK-L4-OPS-006`) |
| S-04 | Secret Manager | Confirm all secrets injected from approved vault; restart/deploy; secret scan logs/artifacts; ACL/rotation test | No real secrets in repo/config/package/logs; ACL/rotation verified; audit evidence | Yes (`LINK-L4-OPS-005`) |
| S-05 | SSRF / Outbound Security | Test webhook/RASA/probe with loopback/private/IPv6 mapped/link-local/metadata/DNS rebinding/redirect/invalid TLS/malformed URL/large response/timeouts | Blocked by default; explicit private requires config+exact allowlist; pinned IP/no redirects/TLS validation enforced; no credential leak | Yes |
| S-06 | Replay / Signature / Event Protection | Replay webhook/notification/outbox event; invalid signature/timestamp; duplicate delivery; tamper payload; fanout failure/retry | Signature/timestamp/dedupe behavior; at-least-once documented; redaction; no duplicate destructive effect | Yes |
| S-07 | Rate Limiting / Quotas | Burst/normal load per consumer/user/IP; per-node vs policy quota; 429 Retry-After; multi-host consumer quota; Redis unavailable | Boundaries enforced as classified; Retry-After/error contract; no bypass; known per-node global limiter limitation documented/owner decided | Yes |
| S-08 | Independent Security Review | Engage independent security/pen-test review of L1-L4/Staging; include authz, secrets, SSRF, webhooks, API keys, tenant isolation, sensitive links, headers | No open Critical/High; findings resolved/waived by owner; sign-off evidence | Yes (`LINK-OPS-011`) |
| S-09 | Sensitive Data / Secret Leak Scan | Scan logs/audit/analytics/outbox/webhook history/snapshot/LKG/OpenAPI/exports/package/SDK logs for passwords/hashes/API keys/webhook secrets/tokens/PII | No sensitive data leakage; redaction verified; no secrets in artifacts | Yes |
| S-10 | SQLi/XSS/CSRF/Open Redirect/CSV/File Upload | Targeted negative tests on Staging APIs/UI/uploads/exports; headers/CORS/CSRF per architecture; formula injection; oversize files | No exploitable injection/misuse; validation/rate/resource bounds; safe export/upload; documented | Yes |

## 6. Evidence & Reporting

- Record every scenario: date/time UTC, executor, environment/host/IP, test data IDs (synthetic), commands/steps, raw outputs (redacted), pass/fail, defects/flakes, rollback executed.
- Map each scenario to `LINK-OPS-001..011` and `LINK-L4-OPS-001..013` in `OPERATIONAL_ACCEPTANCE_CHECKLIST.md`; attach evidence path/change record.
- Failures/blockers must be recorded honestly; no scenario marked Completed without real Staging evidence.
- Performance qualification separate: `PERFORMANCE_QUALIFICATION_PLAN.md` and `PROPOSED_SLO.md`.
