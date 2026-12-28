# Final Security Review - TARA Link Release Candidate

> Date: 2026-12-28
> Scope: L1-L4 + RC hardening in `C:\Projects\Tara-link-rc` (base `12e4981`, RC branch). Evidence: code review, unit/SQL/lab/E2E tests, scans. Independent penetration test/staging security sign-off remains Pending.

## 1. Executive Security Status

- **Critical findings:** 0 open in local reviewed scope.
- **High findings:** 0 open code findings after RC fixes; 2 High findings identified during review and resolved (see below); external/operational items remain Pending/Blocked (not code findings).
- **Residual risk:** independent security review, real RASA/RabbitMQ/external webhook staging, secret-manager/rotation drills, distributed rate-limit design and infrastructure validation remain Pending (`LINK-OPS-011` etc.). This review is not a substitute for independent sign-off.

## 2. Findings and Resolutions

| ID | Severity | Component / File | Description | Resolution / Evidence | Status |
| --- | --- | --- | --- | --- | --- |
| SEC-RC-01 | High | `LinkEnterprisePolicyService`, `LinksController`, `LinkDomainsController`, `LinkWebhookService`, `LinkApiConsumerService`, `LinkCampaignService` | Hard quotas used process-local gates/non-transactional counts -> race across Management API replicas | SQL Server `sp_getapplock` inside transaction around quota/create/counter/auth/conversion mutations; InMemory fallback only for tests. `LinkRcCoordinationTests` + two-process lab (`Run-TaraLinkRcLab.ps1`) passed link/webhook/domain/consumer quota concurrency | Resolved (local/test) |
| SEC-RC-02 | High | `LinkL4Workers`, `OutboxDispatcherHostedService`, `LinkWebhookService`, `LinkNotificationService`, `LinkScheduledReportService`, `LinkImportExportService`, `LinkDestinationHealthProbeService`, `LinkJobHostedService`, `LinkAnalyticsRetentionHostedService` | Workers lacked atomic claims/leases; duplicate processing/corruption risk across nodes; stale worker could overwrite | Row claims (`ClaimedBy/Token/Until`, concurrency token), `WorkerLeases` table with renewal/expiry, stale worker fencing; fan-out failure retry fix; 2-process lab 9/9 checks + SQL fencing/lease tests | Resolved (local/test) |
| SEC-RC-03 | High | `LinkEnterpriseDashboardService`, `LinkL4Controllers` | `inactive-links` ignored tenant scope; dashboard/usage aggregates not tenant-filtered; tenant-scoped caller could invoke env-wide automation if granted permission | Inactive links use scoped links; usage/analytics aggregate filters by tenant; automation run rejects tenant-scoped access; code inspected and covered by existing tenant isolation/UI tests | Resolved (code; regression tests run) |
| SEC-RC-04 | High | `LinkNotificationService.ConfigurableRasaNotificationClient` | Real RASA HTTP adapter lacked shared SSRF IP policy/DNS pinning/response bounds | Uses `LinkAddressPolicy`/DNS resolution, rejects metadata/private by default, pinned `ConnectCallback`, no redirects, bounded response/timeout; Rasa test blocks loopback/metadata; real RASA still disabled/Pending | Resolved (code/test) |
| SEC-RC-05 | High | `LinkSecretProtector` | Single encryption key; changing key made stored webhook secrets undecryptable | Key-id envelope `v2|keyId|...`, `SecretEncryptionKeyId`, `SecretEncryptionPreviousKeys` ring, legacy fallback, `Reencrypt` helper; key-ring rotation/legacy test passes | Resolved (code/test); secret-manager/drill Pending |
| SEC-RC-06 | Medium | `LinkWebhookService.SendTestAsync` | Synchronous test delivery could race background worker claiming same delivery row | Test delivery created with own short lease/token; cleared after send; concurrency token protects | Resolved (code) |
| SEC-RC-07 | Medium | `LinkWebhookService.FanoutFromOutboxAsync` / DB | No DB uniqueness for non-replay delivery per subscription/event; worker fanout test race | Filtered unique index added (migration); outbox claim ensures single fanout; duplicates would surface as DbUpdateException/retry | Resolved (local); upgrade precheck in DB review |
| SEC-RC-08 | Medium | `LinkCampaignService.RecordConversionAsync` | Idempotency/visitor-rate checks non-transactional across processes | SQL app lock keyed by env/external id/idempotency/visitor key; calls serialized; existing idempotency tests pass | Resolved (local) |
| SEC-RC-09 | Medium | `OutboxDispatcherHostedService` | Broker send success marked outbox sent even if webhook/notification fan-out threw, losing async events | Track `fanoutOk`; retry on fan-out failure; idempotent fan-out prevented duplicates | Resolved (code) |
| SEC-RC-10 | Medium | `LinkApiConsumerService` | 4-byte key prefix collision risk | Prefix increased to 8 random bytes (16 hex); SHA-256 hash/storage rationale documented (256-bit random secret); constant-time compare | Resolved (code) |
| SEC-RC-11 | Medium | `LinksController` | Per-minute link counter used outcome tenant while quota gate/check used request tenant; replay counted | Aligned counter tenant to request scope; only non-replayed creates increment | Resolved (code) |
| SEC-RC-12 | Medium | `LinkL4Workers` lifecycle/health/rollup/retention | Duplicate cross-node cycles | Lease service per environment/destination/global operations; renewal/expiry; lab/reported | Resolved (code/partial local) |
| SEC-RC-13 | Medium | E2E `link-l3.spec.ts` | Shared-DB combined run failure due ambiguous health locator | Scoped locator by seeded link title; combined 10-test E2E run passes (see regression report) | Resolved (test) |
| SEC-RC-14 | Low | `LinkApiConsumerAuthenticationMiddleware` | Header consumer id response/info disclosure | Only internal GUID exposed; no secret/hash; authenticated path; acceptable | Accepted |
| SEC-RC-15 | Low | `LinkEnterpriseDashboardService` | Report/delivery cleanup missing | Documented operational limitation; no auto-purge | Pending ops |
| SEC-RC-16 | Medium (ops) | Rate limiting | Global per-node in-memory rate limiter; Redis distributed limiter absent | Classified as Per-Node Rate Limit, not Hard Quota; consumer quota DB-serialized; Redis lab/ADR Pending | Pending (`LINK-OPS`/owner) |
| SEC-RC-17 | Medium (ops) | External integrations | Real RASA/RabbitMQ/external webhooks not validated | Disabled by default; test double/stub labelled; staging/contracts Pending | Pending/Blocked by environment |

## 3. Authentication/Authorization and Isolation Verification

- JWT/OIDC/mTLS/Node key flows unchanged. L4 `X-Tara-Api-Key` middleware runs after JWT auth; only accepts `tara_l4_<prefix>.<secret>`, hashes secret SHA-256, constant-time compare, active/non-expired/non-revoked/IP allowlist; environment claim enforced; scope claims only permissions assigned; tenant key resolved to tenant scope.
- API key entropy: 32 random bytes (256-bit) base64url; SHA-256 unsalted hash storage is acceptable for high-entropy random keys (not password hashing); rotation immediate old-key invalidation; revoke irreversible; E2E verifies old key 401/new key 200.
- Password/single-use L2 behavior: reviewed unaffected; SQL-backed atomic consumption tests pass; no hot-path dependency added by L4/RC.
- Object/tenant isolation: API controllers/service `Find`/`ScopeLinks` filters reviewed; RC fixed inactive/dashboard aggregates/automation; viewer/tenant restrictions E2E pass.
- Purge authorization existing L1 policy preserved; L4 does not add destructive auto-purge.

## 4. Secrets and Sensitive Data

- Webhook master key config required (>=24 chars, no default); secret only returned once/encrypted at rest; key ring avoids key-change data loss; no secret in events/payloads/DB hashes/logs/DTOs/snapshots/UI lists/package templates (placeholder only).
- API consumer secret one-time; hashes only; SDK/logging tests assert key not in exception message.
- Redaction list covers password/hash/secret/token/credential/authorization/cookie/apiKey/webhookSecret/query/rawQuery in fan-out; notification uses summaries/ref IDs; conversion stores SHA-256 visitor hash only.
- Package templates sanitized; local dev sandbox secrets are dev-only test values clearly marked; Production files untouched by RC (package contains templates only). Secret scan performed (see build report).

## 5. Additional Checks

- SQL injection: EF parameterized queries/LINQ; raw SQL only fixed internal table names (`LinkWorkClaim`/coordination) with parameterized values; no user string concatenation into SQL.
- XSS/CSRF: existing Console/API bearer/JWT+CORS architecture unchanged; L4 Vue templates use text interpolation (no v-html with untrusted data); API JSON.
- Open redirect misuse: L4 UTM builder returns URL preview only; existing link destination validation/policy and snapshot resolver unchanged.
- CSV/XLSX injection: existing spreadsheet sanitization reused for campaign/scheduled report exports.
- File upload/oversize: existing L2 bulk file limits/validation unchanged; L4 report/download scoped.
- Replay/signature/event poisoning: HMAC canonical timestamp+eventId+payload, receiver dedupe guidance, timestamp ±300s; fan-out redaction; at-least-once documented (not exactly-once).
- Conversion fraud: per-visitor hourly cap + idempotency/external ID; visitor hash only.
- Notification flood: rule dedupe/cooldown windows, retry bounded, dead-letter; recipient refs limited 20.
- Dependency scan: clean (no vulnerable packages reported); license review reported in build report; new packages none.
- SSRF matrix: shared `LinkAddressPolicy` tests/default blocks loopback/private/link-local/metadata/IPv4-mapped IPv6; explicit private requires config+exact allowlist; pinned IP; no auto-redirects; TLS validation not disabled. RASA adapter now uses same shared policy; webhook loopback allowlist validated E2E; destination health probe uses its own equivalent validation (existing L3, reviewed).

## 6. Required Before Production

1. Independent security review/pen test + sign-off (`LINK-OPS-011`).
2. Staging secret-manager integration + key rotation drills (API consumer, webhook key ring, RASA creds, JWT signing).
3. Real RASA/RabbitMQ/external webhook/TLS egress validation.
4. Redis distributed rate-limit decision/ADR + failover validation if global client rate limiting is required.
5. Staging SQL Server 2022 migration/backup/restore/DR, multi-node worker/lease load validation, 24h soak.
6. Confirm filtered unique delivery index pre-upgrade duplicate query on any existing L4 data.
