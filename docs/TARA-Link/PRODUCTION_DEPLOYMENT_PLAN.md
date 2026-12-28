# Production Deployment Plan - TARA Link RC (Draft, Do Not Execute Without Approval)

> Objective target: Windows Server 2022+, IIS 10 + .NET 10 Hosting Bundle (framework-dependent), SQL Server 2022 Enterprise, Redis, RabbitMQ, existing JWT/OIDC/mTLS, Vue console served by existing TARA Console host, TLS certificates. **This plan was not executed; no Production/Staging access used.**

## 1. Preconditions / Owner Inputs

- Owner/architect/security approval and change ticket with rollback plan.
- Staging gate (`RELEASE_CANDIDATE_CHECKLIST.md`) completed and evidenced.
- SQL Server 2022 connection string/DB account with least privileges; backup verified; DBA approval.
- Certificate PFX + password in secret store; existing OIDC/authority/audience; node/mTLS identities and keys provisioned (not in templates).
- RabbitMQ (if enabling real outbox broker) and Redis endpoints/credentials; RASA endpoint/contract/credentials (if enabling real notification) — all Pending validation.
- Secret store path/procedure for JWT signing key, Link node/ingest keys, Webhook encryption key ring, API/RabbitMQ/RASA secrets; never place real secrets in JSON committed/package templates.
- Maintenance window and monitoring/PRTG contact.

## 2. Topology

- Management API (Control Plane) instances behind IIS/HTTPS (one or more; multi-node requires RC claims/leases; SQL Server shared; real multi-host validation Pending).
- Proxy Host/Data Plane instances with Node Agent, LKG directory ACL restricted, HTTPS listener and resolver; snapshots published via existing pipeline.
- Console static dist deployed to existing Console host (IIS/static), API base URL wired.
- Background workers are hosted services inside Management API process (webhook/notification/report/automation/outbox/bulk/probe/retention/rollup). Ensure Management API `TARA_SANDBOX_ROOT`/config folder points to deployed config directory containing Production `appsettings.Production.json` (not Development/package templates directly).
- SQL Server DB `TARA_DB` (or configured name), schema `config`, `links`, `gateway`, `integrations`, `deployment`, `audit` etc via EF migrations.
- Redis/RabbitMQ only if approved; ordinary redirects do not require them; sensitive links L2 fail-closed behavior remains.

## 3. Configuration Keys and Requirements

All keys are documented in the RC package `config-templates/feature-flag-reference.md` and `docs/CONFIGURATION_REFERENCE.md`. Summary table (full source `/docs/TARA-Link/CONFIGURATION_REFERENCE.md`):
- Required sensitive: `ConnectionStrings:TARA_DB`, `Tara:Jwt:SigningKey` (>=32 chars), node/ingest shared keys, `Tara:Link:Webhooks:SecretEncryptionKey` (>=24 chars when webhooks enabled; `SecretEncryptionKeyId`, `SecretEncryptionPreviousKeys` for key ring), RASA API key if enabled, RabbitMQ password if enabled.
- Feature flags all default false; Production flags remain off until owner approval per capability.
- Validation: Kestrel HTTPS cert path/PFX password, public scheme, OIDC settings, link resolver/node keys, worker intervals/lease seconds, `AllowPrivateNetworks` false unless approved with per-subscription exact allowlists/RASA allowlist.
- Restart required for configuration/flag changes (ASP.NET config reload may apply some, treat all as restart-required for safety/worker changes).

## 4. Deployment Steps (Future Approved Execution)

1. Backup SQL DB (full + verify restore point) and Proxy LKG/config.
2. Run pre-upgrade duplicate delivery check (see `FINAL_DATABASE_REVIEW.md`), apply idempotent migration script `scripts/tara-link-migrations-idempotent.sql` (backup/transaction verify); confirm `__EFMigrationsHistory` includes all migrations and `has-pending` not possible in production binary; smoke `/health/live` & `/health/ready`.
3. Deploy binaries to versioned release folders (Management API/Proxy/Node Agent/Gateway); deploy Console dist; update IIS bindings/app pools with .NET 10 Hosting Bundle; preserve existing config directories, place sanitized templates configured with secret-store references via environment/override, ACL secrets.
4. Start Management API (flags still off), verify health, login/OIDC, existing L1/L2/L3 endpoints/redirects unchanged.
5. Enable flags in controlled order after approval: `Tara:Link:Enabled` / resolver existing, then L4 master + capabilities one by one (policies/applications/consumers/webhooks/campaigns/conversions/notifications/scheduledReports/dashboard/automation) with smoke checks; enable real RASA/RabbitMQ only after signed-off integration validation. Keep `AllowPrivateNetworks=false` and `Rasa:Enabled=false` unless explicitly approved.
6. Configure API consumers/webhooks/reports via UI/API using least scopes/CIDR/expiry; verify test webhook/HMAC, DLQ/replay, usage/quota, dashboard.
7. Run monitoring/PRTG checks, worker lease/claim health, backup schedule; record evidence.

## 5. Post-Deploy Smoke

- L1-L4 critical flows per E2E report (domain/link/redirect, password/single-use, routing/rollback, policy/quota, API key, test webhook, conversion, report CSV, dashboard).
- Check logs for errors/secrets (none), `/health`, metrics, outbox/worker backlog, SQL locks/deadlocks, Redis/RabbitMQ health (if enabled).
- Verify production flags in intended state and rollback command ready.

## 6. Rollback

See `ROLLBACK_PLAN.md`: disable L4 flags/restart Management API first; keep additive schema; restore prior binaries/Console/config if needed; restore DB/LKG only per approved rollback plan; never destructive down migration without backup/approval.

## 7. Out of Scope / Pending

Actual Production/Staging execution, SQL Server 2022 upgrade rehearsal, real TLS/DNS/IIS validation, secret rotation drill, load/soak/DR, real RASA/RabbitMQ/Redis/external webhook integration, PRTG/GeoIP integration, independent security/accessibility sign-off. All Pending.
