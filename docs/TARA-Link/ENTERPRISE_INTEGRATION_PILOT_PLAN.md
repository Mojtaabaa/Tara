# Enterprise Integration Pilot Plan - TARA Link 1.0.0-rc.1

> Date: 2026-12-28 | Status: **Design/Plan Only; Not Executed; No External System Changes**.
> Pilot target: RASA first (notification integration), then one owner-selected enterprise system using TARA Link REST API/SDKs. No repository/environment changes to any external system are made or authorized by this document.

## 1. Pilot Principles / Guardrails

- Real Staging credentials/contracts must be approved and stored in secret manager; never in docs/chat/repo.
- Use synthetic Staging data; no Production/customer data or Production RASA/external endpoints.
- API consumers use least-privilege scopes, environment/tenant scoping, optional IP CIDR/expiry; secret stored in secret manager; rotation immediate; no raw secret in browser bundles/logs.
- Outbound calls from TARA must use existing SSRF/TLS controls; external systems call TARA via HTTPS/JWT/OIDC or scoped `X-Tara-Api-Key`.
- Rollback always possible by disabling integration flags/revoking consumer/restoring previous config; external system rollback only through approved external change process.
- RC.1 known QR/test flakiness and Pending real RASA/RabbitMQ/Redis apply; see `KNOWN_LIMITATIONS.md`, `TEST_STABILITY_REPORT.md`.

## 2. Pilot 1: RASA Notification Integration (First Priority)

| Item | Plan |
| --- | --- |
| Use Cases | Link lifecycle/security/health/quota/campaign events -> Email/SMS/Notification via RASA rules; scheduled report delivery via Rasa channel; recipient references only (no raw PII in rule config) |
| Contract Requirements | Confirm RASA endpoint, method/path (`Tara:Integrations:Rasa:SendPath` default `/api/v1/notifications/send`), auth header/key (`X-TARA-RASA-API-KEY` current adapter contract), request JSON (`channel`, `recipientRef`, `templateRef`, `subject`, `body`, `severity`, `metadata`), success 2xx response with `messageId` (optional), error status/body mapping, timeout, rate limits, idempotency/dedup expectations, provider callbacks (if any; currently Pending design) |
| Auth Requirements | TLS HTTPS (valid cert); API key/token via secret manager `Tara:Integrations:Rasa:ApiKey`; private network only if explicitly approved with `AllowPrivateNetwork=true` + exact `AllowedPrivateHosts`; current adapter enforces shared SSRF policy/pinned DNS/no redirects/bounded response |
| Permission Scope | TARA side: `links.integrations.manage` for rules, `links.view` dashboard; feature `Tara:Link:Enterprise:NotificationsEnabled`; rule EventType `tara.link.*`/`*`; recipients references only. RASA side: minimal service identity allowed only send endpoint/templates used |
| Sample Implementation | Staging config template key names only (`Tara:Integrations:Rasa:Enabled/BaseUrl/ApiKey` via vault); sample rule JSON (email to `ops-oncall`, event `tara.link.destination.health.unhealthy`, template `health-unhealthy-v1`, dedup/cooldown); optional `.NET`/TS SDK call to create rule/read notification status; test event trigger via link/health/destination event; verify `Sent`/`rasa-http`/provider messageId vs `Simulated`/`rasa-testdouble` distinction |
| Acceptance Criteria | Contract/auth confirmed with RASA Sandbox; real delivery succeeds/returns messageId; notification history shows `Sent` provider `rasa-http`; failures/timeout map/retry/DLQ bounded; dedup/cooldown honored; SSRF/secret redaction/no PII leak verified; owner sign-off evidence (`LINK-L4-OPS-001/009`) |
| Rollback Strategy | Set `Tara:Integrations:Rasa:Enabled=false` (fallback test double or disable notifications feature flag), restart Management API; revert allowlist/secret reference; disable/pause rules; preserve notification history/audit; rotate API key if exposed |

### RASA Pilot Execution Steps (After Approval)
1. Owner provides RASA Sandbox contract/endpoint/secret-store reference/network allowlist (no values in chat).
2. Security/Integration review contract + auth + data minimization; document response/error mapping and whether provider idempotency/callback exists.
3. Lab-compatible connectivity test from Management API host; confirm SSRF policy public/private approval.
4. Configure via secret manager; run `F-11`/`LINK-L4-OPS-001/009` scenarios; record redacted request/response, provider messageId, failure/retry/dedup.
5. If gaps (real contract mismatch/auth callback), update adapter only in next RC/version with changelog; do not patch frozen RC.1.

## 3. Pilot 2: Owner-Selected Enterprise System (API Consumer + SDK)

Candidate use case: enterprise application creates/updates links, receives lifecycle events via webhook, tracks campaigns/conversions, exports reports.

| Aspect | Requirements |
| --- | --- |
| Selection | Owner chooses one of JAM/TMS/LMS/RAAVI/CDN or another approved system; confirm environment/contact/scope |
| Contract | TARA OpenAPI (`docs/API/management-openapi.v1.json`) core endpoints; existing `/api/v1/environments/{env}/links`, domains, analytics/export, campaigns/conversions, webhooks, policies/dashboard; event envelope/catalog (`EVENT_CATALOG.md`); ProblemDetails/ETag/Idempotency contract |
| Auth | API consumer `X-Tara-Api-Key` (scopes/CIDR/expiry/rotation) or OIDC/JWT delegated user/session per enterprise pattern; external system must keep key server-side (never browser) |
| Permissions | Least scopes: e.g., `links.view`, `links.create`, `links.update`, `links.analytics.view`, `links.campaigns.manage` (only if needed); no admin/tenants/integrations/webhooks manage unless required; tenant/environment scoping verified |
| SDK/Sample | Use `.NET TARA.Link.Client` (`AddTaraLinkClient` options + typed methods) or `tara-link-js` server-side in enterprise BFF; sample create-link with `Idempotency-Key`, update with ETag/If-Match, webhook receiver HMAC verification/dedupe/timestamp check, conversion record idempotency, pagination/error mapping; sample code only in TARA docs/sample, no external repo changes |
| Acceptance Criteria | Pilot flow succeeds in Staging over HTTPS using scoped credential; idempotency/ETag/error contract verified; webhook signature/dedupe verified; rate/quota behavior tested; rotation/revoke tested; audit/usage captured; no external system changes beyond approved integration config; owner sign-off (`LINK-L4-OPS-011`) |
| Rollback | Revoke/rotate API consumer immediately; disable webhook subscription/pause; restore previous enterprise config via owner external process; TARA flags unaffected/disable feature if systemic; audit preserved |

## 4. System-Specific Integration Designs (Use Cases / Contracts / Auth / Scopes / Sample / Acceptance / Rollback)

> All are design-only; no adapter implementation exists in RC.1 for JAM/LMS/TMS/RAAVI/CDN beyond REST API/SDKs and webhook/events. `LINK-L4-007/009/010` remain Pending; no external repo/system changes.

### JAM (Enterprise Application Mapping Candidate)
- **Use Cases:** create campaign/link bundles for app releases; webhook lifecycle notifications; reporting export.
- **Contract Requirements:** OpenAPI link/campaign/webhook/report endpoints; event catalog `tara.link.created/updated/deleted/campaign.*`; idempotency/ETag; ProblemDetails.
- **Auth:** server-to-server API consumer key via secret manager or OIDC client credential mapped to JWT; HTTPS only.
- **Permission Scope:** proposed least scopes `links.view`, `links.create`, `links.update`, `links.campaigns.manage`, `links.analytics.view` (owner confirm; no admin scopes).
- **Sample Implementation:** `.NET SDK` worker creates/updates links with idempotency/ETag; Node/TS BFF receives webhook verifies HMAC/dedupe; report download via API/export.
- **Acceptance Criteria:** pilot flow in Staging, scoped auth/IP/expiry/rotation, webhook/event validation, error/rate handling, audit/usage evidence.
- **Rollback Strategy:** revoke/rotate consumer; pause/delete subscription; disable integration in JAM via owner change process; TARA flags can remain.

### TMS (Training/Transport/Task Management Candidate)
- **Use Cases:** generate short links for training campaigns/tasks; track conversions/UTM; scheduled report delivery/export.
- **Contract:** link CRUD/idempotency/ETag, UTM preview/apply/campaign attach, conversion recording, webhook events, scheduled report CSV/XLSX/export.
- **Auth:** OIDC/JWT user delegation or API consumer; secrets vaulted; webhook HMAC verification.
- **Permission Scope:** proposed `links.view/create/update`, `links.campaigns.manage`, `links.analytics.view/export` only if needed; recipient references in notification rules.
- **Sample Implementation:** `.NET SDK` campaign/UTM/conversion + webhook receiver sample; CSV scheduled report retrieval.
- **Acceptance Criteria:** UTM/conversion attribution/idempotency, report delivery/export permission, webhook signature/dedupe, rotation/revoke, Staging evidence.
- **Rollback:** revoke consumer/pause webhook/disable scheduled reports/restore TMS config via approved change; audit preserved.

### LMS (Learning Management System Candidate)
- **Use Cases:** short links to courses/resources per cohort/campaign; QR for classroom materials; completion conversions via LMS callback -> TARA conversion API; password/single-use/limited-use secure links; reports.
- **Contract:** link/QR/security settings API, campaigns/UTM, conversions, webhook events, analytics export; QR SVG/PNG download; note RC.1 QR PNG edge risk `RC1-TS-01`, prefer SVG/rc.2.
- **Auth:** API consumer least scopes or OIDC; LMS-to-TARA conversion callback authenticated; webhook HMAC.
- **Permission Scope:** proposed `links.view/create/update`, `links.qrcode.generate`? (existing permission `links.qrcode.generate`), `links.campaigns.manage`, `links.analytics.view`; no admin.
- **Sample Implementation:** `.NET`/TS SDK create links/QR download; conversion POST with externalConversionId/idempotency; receiver verifies HMAC; export CSV.
- **Acceptance Criteria:** secure link rules/QR scanning, conversion idempotency/anti-abuse, permission/tenant scope, report export, rotation/revoke evidence.
- **Rollback:** revoke consumer, disable cascade/webhook, restore LMS integration config via owner; pause campaigns/reports; audit preserved.

### RAAVI (Signed Authorization/Content Delivery Candidate)
- **Use Cases:** signed AuthZ for access to content/downloads / link-associated resources (L4-009); link creation/campaign tagging by content ID; access decision events.
- **Contract Requirements (Design):** dedicated signed AuthZ integration (not implemented in RC.1): TARA link/destination/access policy contract + RAAVI authorization decision API/client credentials/signed token validation; event contract for authorization/usage; time-bound signed URL/token format; replay/idempotency; no secrets in URLs/logs.
- **Auth:** mTLS/OAuth client credentials/service token per RAAVI standard; TARA API consumer for management; signed URL/token short TTL with nonce/audience/issuer validation.
- **Permission Scope:** proposed `links.view`, optional link/campaign management + dedicated future AuthZ integration scope; no broad admin.
- **Sample Implementation (Future):** adapter interface `IRaaviAuthorizationClient` (design only), signed request/response samples in docs, webhook/audit events; no code changes in RC.1/external repos.
- **Acceptance Criteria:** signed authorization validates audience/issuer/TTL/nonce, denies unauthorized/replayed, logs redacted audit, failure fails closed, Staging integration + security review.
- **Rollback:** disable integration flag/config, revoke client credentials, restore prior authZ behavior; no changes to RAAVI repo; owner-coordinated external rollback only.

### CDN (Cache/Edge/Invalidation Candidate)
- **Use Cases:** distribute/propagate short-link redirects/content at edge, purge/invalidate on link disable/update/rollback; analytics/log correlation.
- **Contract Requirements (Design):** signed purge/invalidation call or event consumer (webhook `tara.link.updated/deleted/disabled/snapshot_published`), CDN token/signed URL for protected content if used; idempotent purge keys; snapshot/version consistency.
- **Auth:** CDN API token/private key in secret manager; mTLS/OAuth as CDN requires; webhook HMAC for CDN callbacks; least scope.
- **Permission Scope:** TARA side webhook subscription/events + management API consumer read; CDN side restricted purge zone/keys.
- **Sample Implementation (Future):** webhook consumer maps events to purge requests idempotently; retries/DLQ; signed URL verification sample; no RC.1 adapter.
- **Acceptance Criteria:** purge on update/disable/rollback propagates, idempotent/retry-safe, no stale content beyond policy, signature/auth verified, audit/evidence.
- **Rollback:** pause/delete webhook/CDN credential; restore previous CDN config via owner process; CDN purge failure alarms; no external repo change.

## 5. Pilot Ownership / Evidence / Exit Criteria

- Each pilot: owner/sponsor, technical contact, environment/contract/credentials via vault, synthetic test cases, evidence log (redacted), rollback rehearsal, go/no-go.
- Exit criteria for pilot -> production consideration: all acceptance criteria met in Staging, no Critical/High findings, rollback tested, owner approval; otherwise stay Pending/Blocked and document.
- No external system repository/environment was modified in RC.1 freeze/staging-readiness mission.
