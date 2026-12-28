# Rollback Plan - TARA Link Release Candidate

> Local rollback tested only through specs/code; Production rollback drill Pending (`LINK-OPS-010`).

## 1. Rolling Back Feature Enablement (Preferred First Step)

1. Disable `Tara:Link:Enterprise:Enabled` and/or individual sub-flags (`PoliciesEnabled`, `ApplicationsEnabled`, `ApiConsumersEnabled`, `WebhooksEnabled`, `CampaignsEnabled`, `ConversionsEnabled`, `NotificationsEnabled`, `ScheduledReportsEnabled`, `DashboardEnabled`, `AutomationEnabled`) in Management API Production config; restart Management API (or reload per ops procedure).
2. Verify L4 API endpoints return feature-disabled behavior (404/403 as designed), L4 hosted workers stop (flags checked per cycle), and L1-L3 redirects/analytics/routing/sensitive links remain healthy.
3. Additive schema/migration can remain; no destructive down migration required for flag rollback. Existing L1-L4 data retained for audit/forensics.

## 2. Rolling Back Binaries/Config

1. Stop/swap Management API/Proxy Host/Node Agent/Gateway/Console to previous approved release folder/package from versioned deployment; keep RC package for forensics.
2. Restore previous config files from backup; verify secrets referenced from secret store; start and health-check.
3. Proxy LKG/snapshot rollback: use existing publish/rollback endpoint or restore previous immutable snapshot/LKG folder from backup only with approved procedure; verify checksum and redirects. Do not place LKG in repo sandbox.

## 3. Rolling Back Schema / Data

- Do **not** run destructive down migrations or manually drop L4 tables in Production without DBA/owner approval and verified backup.
- If migration introduced a version mismatch or filtered unique index issue: restore DB from pre-upgrade backup per `DISASTER_RECOVERY_PLAN.md`; keep old binaries/config restored.
- Pre-upgrade duplicate delivery check prevents filtered unique index migration failure; if discovered during precheck, defer upgrade/remediate duplicates with owner approval.

## 4. Security Incident Rollback

- Suspected API key exposure: rotate consumer key (immediate old-key invalidation) or revoke; check usage/audit; rotate JWT/node/RASA secrets per secret procedure.
- Suspected webhook secret exposure: rotate subscription secret and update receiver; optionally rotate webhook encryption key ring using previous-key config + re-encrypt procedure (Pending drill).
- Suspected outbound SSRF/misconfiguration: disable webhook/RASA features/flags (`WebhooksEnabled=false`, `Rasa:Enabled=false`), restrict `AllowPrivateNetworks`, inspect delivery logs.
- Do not delete logs/audit evidence; preserve chain-of-custody.

## 5. Verification After Rollback

- `/health/live` & `/health/ready`, login/OIDC, L1 link redirect, L2 sensitive link behavior, L3 routing/rollback, L4 endpoints disabled state, worker logs no errors, no duplicate/locked job accumulation.
- Record timeline, evidence, owner/security notification; update incident/backlog.

## 6. Pending

Actual Production rollback rehearsal (`LINK-OPS-010`), real SQL backup/restore (`LINK-OPS-006`), key rotation drills, broker/Redis rollback procedures. Local unit/E2E/HA lab rollback (snapshot rollback) passed only as functional evidence.
