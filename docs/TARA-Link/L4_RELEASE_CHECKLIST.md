# L4 Release Checklist - TARA Link Enterprise Integration & Automation

> Date: 2026-12-28
> Branch: `feature/tara-link-l4` (local commits only; no push/merge/tag/Production/external system change).
> Overall release decision: **Local development ready for owner review; NOT Production Ready; Staging Validation Pending.**

## 1. Development / Local Verification Gate

| Item | Status | Evidence |
| --- | --- | --- |
| L4 backlog mapping and scope extension documented | Done | `L4_IMPLEMENTATION_PLAN.md`, `PRODUCT_BACKLOG.md` (LINK-L4-001..018) |
| Solution builds in Release | Done | `dotnet build TARA.slnx -c Release` 0 errors |
| Unit/API/OpenAPI tests | Done | 208 passed / 0 failed / 0 skipped |
| Proxy/PoC integration tests | Done | 33 passed +1 skip / 3 passed +2 skip |
| L4 Playwright real browser E2E | Done (local) | 2 passed / 0 failed |
| L1/L2/L3 regression E2E | Done (local, standalone suites) | L1 3/3, L2 3/3, L3 2/2 |
| Console production build | Done | vite build pass, 253 precache entries |
| SDK builds/tests | Done (local) | .NET 3 tests; TS tsc + 3 tests; not published |
| OpenAPI snapshot re-export + contract test | Done | `docs/API/management-openapi.v1.json`, contract snapshot test pass |
| Vulnerability scan | Done | clean (`dotnet list ... --vulnerable --include-transitive`) |
| EF migration consistency | Done (local) | `20261228062624_L4_Enterprise`; no pending model changes |
| New packages approval | Not Applicable | No new packages added (existing central refs only) |
| Secrets/artifacts hygiene | Done (local) | no raw secrets in code/config; artifacts ignored; no dist/node_modules/lkg committed |
| L4 documentation set | Done | 16 mandatory docs + ADR-LINK-15/16 + updates to existing docs |

## 2. Staging Validation Gate (Required Before Production)

| Item | Status | Notes |
| --- | --- | --- |
| Staging deployment topology/ports/firewall/TLS/DNS | Pending | `LINK-OPS` + `STAGING_DEPLOYMENT_PLAN.md` |
| Apply migration on real SQL Server 2022 + backup/restore test | Pending | Do not claim from in-memory/LocalDB tests |
| Real Redis/RabbitMQ lab (outbox broker delivery) | Pending | Local uses `LoggingIntegrationBroker` stub |
| Real RASA endpoint/contract/credentials/delivery E2E | Pending | Adapter + test double only; `Simulated` not `Sent` |
| External webhook receiver lab (TLS, egress, retries, DLQ, replay) | Pending | Local loopback only |
| Multi-node Management API quota/rate/worker leasing validation | Pending | Known process-local/single-instance limitation |
| Secret manager integration + rotation drills (API keys, webhook encryption key, RASA creds) | Pending | Procedures documented, not executed |
| HTTPS load/soak (24h), DR/failover, observability/PRTG alerts | Pending | `LINK-OPS-001..011` |
| Staging feature-flag enablement + rollback rehearsal | Pending | Flags default off; Production unchanged |
| Independent security review / pen test of L4 | Pending | Local review in `L4_SECURITY_REVIEW.md`; no independent sign-off |

## 3. Production Deployment Checklist (Do Not Execute Without Approval)

- [ ] Owner/architect/security approval recorded (Git PR review, change ticket, rollback plan).
- [ ] Staging gate items above completed and evidenced.
- [ ] Backup verified; additive migration applied in controlled window; rollback = disable flags (schema retained).
- [ ] Secret store values provisioned: `Tara:Link:Webhooks:SecretEncryptionKey` (>=24 chars), DB/API/RASA credentials; no secrets in appsettings.
- [ ] Production flags enabled deliberately per capability after verification: `Tara:Link:Enterprise:Enabled` + sub-flags; keep RASA `Enabled=false` until real integration accepted; `AllowPrivateNetworks` false unless explicitly approved with host allowlists.
- [ ] Workers monitored (webhook/notification/scheduled report/automation/outbox); alert thresholds/runbook assigned (PRTG/ops).
- [ ] API consumers created via UI/API with least scopes/CIDR/expiry; raw keys stored in secret manager; rotation schedule agreed.
- [ ] Webhook subscriptions configured with HTTPS endpoints, verified signatures, receiver dedupe/±300s timestamp rejection; test send + DLQ/replay drill.
- [ ] Post-deploy smoke: dashboard, policy/usage, API key auth, test webhook, conversion record, report run/download, rollback flag toggle test.

## 4. Rollback

1. Disable `Tara:Link:Enterprise:Enabled` (or sub-flags) and restart Management API; verify L4 endpoints/workers stop and L1-L3 redirects/analytics remain healthy.
2. Restore previous Management API/Console build if needed; keep additive schema (no destructive down migration required).
3. Rotate/revoke any credentials suspected exposed; use existing snapshot rollback only if link/routing config changed (publish pipeline).
4. Record incident/audit and notify owner.

## 5. Honest Statement

Local tests and real-browser E2E provide local evidence only. They do **not** demonstrate Staging Validated or Production Ready status. Real RASA/RabbitMQ/external webhooks, multi-node behavior, DR, rotation drills, load/soak, and independent security review remain Pending/Blocked operational items.
