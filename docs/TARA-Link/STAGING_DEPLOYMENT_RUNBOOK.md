# Staging Deployment Runbook - TARA Link 1.0.0-rc.1

> Date: 2026-12-28 | Baseline frozen RC.1 (`7f393f1`, archive SHA-256 `cafc31ba11c141e4dd3ecd7478505ed025c5f864f8cfc823901b6f247467a85b`)
> **Execution status: NOT EXECUTED.** This runbook is prepared for owner-approved Staging execution only. Do not deploy to Production or change external systems. No real secrets in files/commands; replace placeholders via secret manager/vault references.
> Every step has a **Stop Condition** (halt and rollback/report) and **Rollback** action.

## 0. Startup Order & Dependency Matrix

| # | Step | Depends On | Host / Owner | Stop Condition | Rollback |
| --- | --- | --- | --- | --- | --- |
| 1 | Environment Preflight | Owner inputs/approvals | Ops/Platform | Any prerequisite/firewall/DNS/time-sync missing or Production overlap | Halt, no changes |
| 2 | Package Integrity Verification | Step 1 | Release/Ops | Hash/checksum/manifest/template/secret scan mismatch | Halt, re-fetch verified RC package |
| 3 | Runtime Validation | Step 2 | Ops | .NET 10 runtime/IIS/DB/Redis/RabbitMQ client/OS patch missing | Halt/install approved prerequisites |
| 4 | IIS Configuration | Step 3 | Ops/IIS Admin | Bad app pool/binding/ACL/ANCM config | Restore previous IIS config backup/remove new sites |
| 5 | Database Backup | Step 1,3,4 | DBA | Backup failed/unverified/no restore path | Halt before migration |
| 6 | Migration Validation | Step 5 | DBA/Backend | Precheck duplicates/script failure/broken transaction/health | Restore DB backup; keep service stopped |
| 7 | Management API Deployment | Steps 4,6 | Ops | Health/startup/auth/DB config failure | Disable/stop new site; restore prior binaries/config |
| 8 | Console Deployment | Step 7 | Ops | Static app error/wrong API URL/CSP/auth login failure | Restore prior Console dist/config |
| 9 | Data Plane Deployment (Proxy A/B) | Step 7,8 | Ops/Network | Node TLS/IIS/startup/LKG load failure | Stop Proxy A/B; restore prior binaries/LKG/config |
| 10 | Node Agent Deployment | Step 9 | Ops | Node auth/heartbeat/LKG poll/cert failure | Stop Node Agent; restore prior binaries/config |
| 11 | Worker Configuration | Steps 7,9,10 | Backend/Ops | Worker disabled window invalid/lease backlog/DB errors | Stop Management API or disable worker flags; restore previous config |
| 12 | Redis Configuration | Steps 3,7,11 | Ops/Platform | Connection/TLS/auth/failure test fails or sensitive-link behavior wrong | Disable Redis-dependent features/flags; restore previous Redis config |
| 13 | RabbitMQ Configuration | Steps 3,7,11 | Ops/Integration | Connection/vhost/auth/publish/consume/DLQ failure | Set `RabbitMq:Enabled=false`; stop/restore config; keep stub/disabled |
| 14 | DNS Configuration | Steps 4,9,12,13 | Network/DNS | Wrong zone/TTL/propagation/TXT fail | Revert DNS records/TTL; keep short domain disabled |
| 15 | TLS Binding | Steps 4,9,14 | Security/Ops | Cert chain/SAN/expiry/TLS<1.2/HTTPS fail | Restore previous binding/cert; disable new site |
| 16 | Secret Provisioning | Steps 2,4,7,15 | Security/Ops | Missing/wrong secret reference/ACL/secret in logs | Revert config references/restart prior version; rotate exposed secret |
| 17 | Health Checks | Steps 7-16 | Ops/QA | `/health/live` or `/health/ready` fails or dependencies unhealthy | Stop new sites/traffic; restore previous state; investigate |
| 18 | Snapshot Publishing | Step 17,9,10 | QA/Backend | Validation/publish/LKG checksum/node propagation fails | Rollback to previous snapshot version/LKG; keep resolver off |
| 19 | Feature Flag Activation | Steps 17,18 and validations as applicable | Release/Owner | Health/latency/errors/interop regression during staged enablement | Disable newly enabled flag(s), restart API/Proxy; keep schema |
| 20 | Smoke Testing | Step 19 | QA | Any required smoke scenario fails/security leak/error rate threshold | Disable flags/traffic, rollback snapshot/binaries per incident |
| 21 | Operational Acceptance | Steps 20 + Validation Plan | Owner/QA/Ops/Security | Missing evidence/blocking checklist item | Keep Staging blocked/Pending; do not declare acceptance |

Detailed function/security/resilience validation continues in `STAGING_VALIDATION_PLAN.md`; performance in `PERFORMANCE_QUALIFICATION_PLAN.md`.

## 1. Environment Preflight

- Confirm owner approvals in `OWNER_APPROVAL_CHECKLIST.md`; Staging isolated from Production (DNS/DB/Redis/RabbitMQ/certs/service accounts/secrets/backups).
- Confirm all `STAGING_INFRASTRUCTURE_REQUIREMENTS.md` items filled, named owners assigned, firewall/DNS/TLS/VIP/secrets/backup/logging/monitoring ready.
- Verify NTP/time sync across hosts, disk space, OS patches, IIS/.NET 10 Hosting Bundle.
- **Stop/Rollback:** any missing item → stop; no changes made.

## 2. Package Integrity Verification

- Copy frozen archive to restricted deploy share; verify:
```powershell
Get-FileHash .\tara-link-rc-1.0.0-rc.1.zip -Algorithm SHA256
# Expected: cafc31ba11c141e4dd3ecd7478505ed025c5f864f8cfc823901b6f247467a85b
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Test-TaraLinkRcPackage.ps1
```
- Confirm manifest commit `7f393f1`, 663 checksum entries 0 mismatches, templates placeholders, no appsettings in bins, secret scan clean.
- **Stop/Rollback:** mismatch → do not deploy; replace with verified archive.

## 3. Runtime Validation

- On IIS hosts: `dotnet --list-runtimes` shows `Microsoft.AspNetCore.App 10.x`; `dotnet --info`; IIS 10 installed; ANCM present.
- Validate SQL client connectivity to staging SQL 2022 with approved service account (secret injected by operator); Redis/RabbitMQ clients per approved topology; certificate chain/clock.
- **Stop/Rollback:** install approved prerequisites or halt; no app deployment until pass.

## 4. IIS Configuration

- Create/reuse staging sites/app pools per `STAGING_INFRASTRUCTURE_REQUIREMENTS.md` (Management API, Console, Proxy Host A/B) with restricted physical paths, HTTPS bindings, host headers, no public management exposure.
- Backup existing `applicationHost.config`/site config before changes.
- **Stop/Rollback:** restore IIS config backup and remove newly created sites/pools.

## 5. Database Backup

- DBA takes full backup of staging DB (if upgrading existing) to approved off-host encrypted path; verify backup/restore procedure available.
- Fresh Staging DB: record instance/DB name/connection string reference and baseline empty state; backup strategy active.
- **Stop/Rollback:** backup fails/not restorable → halt before migration.

## 6. Migration Validation

- Precheck duplicate non-replay deliveries (if existing DB):
```sql
SELECT SubscriptionId, EventId, COUNT(*)
FROM links.WebhookDeliveries
WHERE ReplayOfDeliveryId IS NULL
GROUP BY SubscriptionId, EventId
HAVING COUNT(*) > 1;
```
- Apply idempotent migration via sqlcmd (credentials via operator secret injection / integrated auth example; DB name placeholder):
```powershell
sqlcmd -S "<SQL_HOST>,<PORT>" -d "<STAGING_DB>" -E -b -i .\scripts\tara-link-migrations-idempotent.sql
```
- Verify `__EFMigrationsHistory` includes `20261228112531_RC_DistributedCoordination`; run read-only schema checks/queries; confirm no secret/migration failure.
- **Stop/Rollback:** failure → stop; restore DB backup per `DISASTER_RECOVERY_PLAN.md`; keep sites stopped.

## 7. Management API Deployment

- Extract verified package `bin/management-api` to versioned folder (e.g., `D:\TARA\Staging\management-api\1.0.0-rc.1`); configure IIS site/app pool per approved topology; place sanitized config outside package using `TARA_CONFIG_OVERRIDE`/approved Production-like config with secret-store injection; base `appsettings.json` publisher only references sandbox config directory (do not copy Development config/secrets).
- Ensure all Link/L4/RASA/RabbitMQ flags off initially; `Tara:UseInMemoryDatabase=false`; `ConnectionStrings:TARA_DB` points to staging DB via secret store.
- Start site; verify `/health/live` and `/health/ready` from management network (not public); collect logs.
- **Stop/Rollback:** stop site/app pool; restore previous version/config; keep DB migration additive (no destructive down).

## 8. Console Deployment

- Copy package `console` dist to Console site folder (no source/maps/secrets); verify SPA loads, API base URL points to Staging Management API over HTTPS, CSP/headers via existing host; login via OIDC/approved auth.
- **Stop/Rollback:** restore previous Console dist; keep API running if healthy.

## 9. Data Plane Deployment (Node A & Node B)

- Extract `bin/proxy-host` to versioned folder on each independent Data Plane host; configure IIS/YARP/HTTPS listener with staging cert; configure `Tara:Node`/`Tara:Link:ResolverEnabled=false` initially? (Resolver disabled until snapshot smoke); set node IDs/keys from secret store, Management API HTTPS URL, LKG path ACL restricted.
- Verify Node Agent binaries optional separate step; Proxy Host process/IIS starts; health/readiness local only.
- **Stop/Rollback:** stop sites/revert config; restore previous LKG/binaries if upgrading.

## 10. Node Agent Deployment

- Deploy `bin/node-agent` (if used as Windows service/process per environment) with node ID/key/Management API URI from secret store; verify heartbeat/node registration and snapshot poll only; LKG directory ACL for service account.
- **Stop/Rollback:** stop Node Agent; revert config/binaries; no traffic until healthy.

## 11. Worker Configuration

- Workers embedded in Management API (outbox/webhook/notification/scheduled report/automation/destination probe/analytics rollup/retention/bulk jobs). Configure worker intervals/lease seconds from `CONFIGURATION_REFERENCE.md`; keep feature flags off until validation; ensure SQL/Redis/RabbitMQ connectivity if respective workers enabled; monitor logs/claims/leases.
- **Stop/Rollback:** disable worker feature flags/stop Management API; restore prior config.

## 12. Redis Configuration

- Configure Staging Redis endpoint/TLS/auth via secret store in Management/Proxy config; verify connectivity/cache/rate-limit/sensitive-link fail-closed tests per `STAGING_VALIDATION_PLAN.md`; keep `Tara:Link:RateLimit:Distributed:Enabled=false` (no distributed limiter in RC.1; Redis outage must not stop ordinary redirects).
- **Stop/Rollback:** restore prior Redis config; disable any newly enabled Redis-dependent features; ordinary redirect unaffected.

## 13. RabbitMQ Configuration

- Configure Staging AMQP endpoint/vhost/exchange/queue policy via secret store; `Tara:Integrations:RabbitMq:Enabled=false` until owner-approved RabbitMQ validation window; when enabled test publish/confirm/consume/retry/DLQ/outage. Never share Production vhost.
- **Stop/Rollback:** set Enabled=false/restore previous config; stop broker connection; outbox remains DB-persisted and retry/deferred; no destructive queue purge without approval.

## 14. DNS Configuration

- Create staging short-link zone/record -> VIP/edge; configure TXT verification token via API after controlled enablement (DNS TXT validation `LINK-OPS-003`); verify propagation from approved resolvers.
- **Stop/Rollback:** remove/revert staging DNS records; keep resolver disabled; no Production DNS touch.

## 15. TLS Binding

- Import/bind staging certificate in IIS/VIP; validate chain/SAN/expiry/TLS>=1.2/HTTPS redirect; private keys non-exportable/ACL; run `Validate-TaraLinkDnsTls.ps1` when domain ready.
- **Stop/Rollback:** restore prior binding/certificate; disable site/edge if TLS invalid.

## 16. Secret Provisioning

- Using approved secret manager, provision keys from map in `STAGING_INFRASTRUCTURE_REQUIREMENTS.md` (DB/JWT/OIDC/node/ingest/RabbitMQ/RASA/webhook key ring/TLS/service accounts). Never place values in repo/docs/chat/package.
- Validate services start using references; secret scan logs/artifacts; verify no secret printed; ACL restricted.
- **Stop/Rollback:** fix injection/restart; if exposure suspected rotate immediately and rollback config/credentials.

## 17. Health Checks

```powershell
Invoke-WebRequest "https://<MGMT_HOST>/health/live" -UseBasicParsing
Invoke-WebRequest "https://<MGMT_HOST>/health/ready" -UseBasicParsing
Invoke-WebRequest "https://<PROXY_HOST>/health/live" -UseBasicParsing
```
- Verify SQL/Redis/RabbitMQ health (when enabled), Node heartbeats, LKG present, monitoring green; health endpoints not public.
- **Stop/Rollback:** fix/stop affected service; restore previous state; no traffic until healthy.

## 18. Snapshot Publishing

- After controlled enablement of Link/resolver and domain/link seed (synthetic staging data), validate/publish snapshot via Management API/UI; confirm immutable snapshot version/checksum and Node Agent sync to both Proxy nodes; verify LKG fallback by restart; rollback test version.
- **Stop/Rollback:** use existing publish/rollback endpoint or restore previous LKG/snapshot version; keep resolver disabled if validation fails.

## 19. Feature Flag Activation

- Enable in staged order with smoke/health between steps (owner-approved window):
  1. `Tara:Link:Enabled` + resolver (`ResolverEnabled`) baseline L1; verify redirect.
  2. L2 features (QR/password/usage/access/bot/bulk) as approved.
  3. L3 routing/experiments/health per approved scope.
  4. L4 master `Tara:Link:Enterprise:Enabled` then `PoliciesEnabled`, `ApplicationsEnabled`, `ApiConsumersEnabled`, `WebhooksEnabled`, `CampaignsEnabled`, `ConversionsEnabled`, `NotificationsEnabled`, `ScheduledReportsEnabled`, `DashboardEnabled`, `AutomationEnabled` individually as approved; RASA/RabbitMQ real modes only after their Staging validations.
- Do not enable `RateLimit:Distributed` or `Webhooks:AllowPrivateNetworks`/`Rasa:AllowPrivateNetwork` without explicit approved allowlists.
- **Stop/Rollback:** disable most recently enabled flag(s), restart Management API/Proxy; additive schema retained; document cause.

## 20. Smoke Testing

- Run L1-L4 smoke/regression subset and `STAGING_VALIDATION_PLAN.md` functional cases; verify login/OIDC, link redirect, secure link, routing, campaign/webhook/notification/report/dashboard, SDK; check logs/metrics/errors and secret redaction.
- **Stop/Rollback:** any blocking smoke failure → disable flags/route traffic off; rollback snapshot/binaries/config per incident.

## 21. Operational Acceptance

- Assemble evidence per `OPERATIONAL_ACCEPTANCE_CHECKLIST.md`/`LINK-OPS`/`LINK-L4-OPS`; owner/QA/Ops/Security sign-off. Only real Staging evidence can mark items Completed.
- **Stop/Rollback:** incomplete/blocking items remain Pending; Staging acceptance not granted; no Production promotion.

## Appendix A - Controlled Helper Scripts (Prepared, Local Read-Only Only)

- `scripts/Test-TaraLinkRcPackage.ps1` — read-only package integrity/secret-template verification (executed locally on frozen package; PASSED).
- Existing repository scripts to run during approved Staging only: `scripts/Validate-TaraLinkDnsTls.ps1` (DNS/TLS), `scripts/Run-TaraLinkL1HaLab.ps1`-equivalent lab patterns adapted for Staging multi-host, `scripts/Run-TaraLinkL1RateTest.ps1`/`link-constant-rate-client.mjs` (local lab reference only; Staging must use independent load generator per `PERFORMANCE_QUALIFICATION_PLAN.md`).
- No Staging deployment/Jira/PRTG/RASA/external-system change is made by this freeze mission.
