# L2 Implementation Plan — Advanced Link Management

> Date: 2026-12-27  
> Status: **Planning only — L2 is Not Started.** No L2 code, package, schema, or migration is added in this stage.  
> Preconditions: (1) MVP Git Checkpoint approved and created as an independent, recoverable checkpoint; (2) explicit owner approval to start L2; (3) L2 development on a separate branch; (4) MVP Release Validation Track (`LINK-OPS-001..011`) continues independently and is not replaced by L2 work.

## 1. Scope & Non-Goals

### In Scope (L2 minimum capabilities)

- QR Code generation, customization, bulk QR/ZIP, QR decode verification.
- Password-protected links, single-use and limited-use links with atomic SQL-authoritative usage enforcement.
- Scheduled links; advanced access policies (IP CIDR, optional GeoIP source, device/browser/UA), bot detection and device analytics.
- Advanced analytics: RabbitMQ transport via existing infrastructure/Outbox/Event Management, idempotent ingestion/dedup, retry/DLQ, daily/hourly rollups, dimensions, advanced reports, CSV/Excel import-export, retention.
- Bulk operations, bulk link generation, CSV/Excel import/export with background jobs and security gates.
- Redis integration for optional cache/rate limiting/distributed controls; distributed rate limiting; strict sensitive-link consumption remains SQL-authoritative.
- Frontend L2 UX, automated/security/performance tests, documentation, phase acceptance.

### Out of Scope (DO NOT implement in L2)

- **L3:** multi-destination routing rules, weighted/percentage/health-based destination selection, A/B experiments/conversion, destination health probing/failover policy, route simulator.
- **L4:** tenant policy/quotas, public webhook subscriptions/deliveries, API consumers management, campaigns, external RASA/JAM/LMS/TMS/RAAVI/CDN integrations, enterprise multi-tenant usage reports.
- Any L2 unfinished feature must not be included in the MVP releasable artifact.

## 2. Architecture Decisions Applied (`L2_DECISION_REVIEW.md`)

| Decision | Planning Basis Applied |
| --- | --- |
| D-01 | Redis allowed for cache/rate limiting/distributed controls; SQL Server authoritative for strict Single/Limited-Use consumption; atomic consume; fail-closed on uncertainty; Redis failover never re-enables consumed link; normal redirect path no mandatory SQL/Redis; ADR-LINK-05 + SLO benchmark required. |
| D-04 | Review/select QRCoder, ZXing.Net (tests only if no runtime need), ClosedXML; license/security/dependency/.NET10/maintenance review before adding packages. |
| D-05 | Password hash in SQL Server; no plaintext in storage/log/snapshot/analytics; secure hashing/comparison; verification rate-limited; Redis not sole permanent store; revocation/cache invalidation. |
| D-06 | Use existing RabbitMQ, Outbox, Event Management infrastructure; async/batch/idempotent/dedup/bounded/backpressure/retry/DLQ/monitoring; analytics outage never stops redirect. |
| D-10 | Default Raw Click Events 90 days / Aggregated Statistics 24 months, configurable and privacy aligned; cleanup job, index strategy, rollup strategy, database growth management. |
| Supplementary | Monotonic PublishSequence/activation epoch for rollback observability proposed via ADR; not implemented until approved. |

Any deviation requires an ADR/owner approval before implementation. New packages require explicit approval; no package added now.

## 3. Candidate Data/API/Config Design Topics (High-Level, Not Schema Changes Yet)

- **Feature flags (all default false):** `Tara:Link:Qr:Enabled`, `Tara:Link:Password:Enabled`, `Tara:Link:Usage:Enabled`, `Tara:Link:Scheduled:Enabled`, `Tara:Link:AccessPolicy:Enabled`, `Tara:Link:BotDetection:Enabled`, `Tara:Link:GeoIp:Enabled`, `Tara:Link:Analytics:RabbitMq:Enabled`, `Tara:Link:Retention:Enabled`, `Tara:Link:Cache:Enabled`, `Tara:Link:RateLimit:Distributed:Enabled`. Per-environment rollout and kill switches required.
- **Data model additions (to design/ADR before coding):** QR configuration, password hash store, usage counter/atomic SQL consume log/idempotency, access policy/schedule fields, bot/device/geo breakdown tables, retention policies, rollup retention, import/export jobs, bulk job metadata. No hash/secret in snapshot; sensitive links declared in snapshot with non-secret policy flags and verification behavior defined per approved design.
- **APIs (OpenAPI first):** typed request/response schemas, status codes, error/ProblemDetails, ETag/If-Match where relevant, pagination, idempotency, permission policies, feature gates, audit/redaction, rate limits.
- **Caching/Redis:** isolated provider abstraction; in-memory default; Redis optional. Normal links must not require Redis/SQL in redirect path. Redis failure behavior per feature: fail-closed for distributed rate limit based on approved policy; strict usage still SQL authoritative; no cache poisoning/cross-tenant key collision.
- **Analytics:** RabbitMQ publisher/consumer using existing Outbox/Event Management patterns; unique `EventId` dedup SQL; bounded queues; backpressure/drop metrics; HTTP ingestion retained as fallback/flag until approved; retention jobs/config.
- **Performance/SLO:** no Kestrel/Runtime change before real bottleneck identified from staging profiling (`LINK-PERF-001/002`). Local loopback results are development baseline only; official staging evidence via `LINK-OPS-008/009`.

## 4. Workstreams & Execution Phases

### Phase L2.0 — Gate, ADRs & Package Review
- Create MVP Git Checkpoint independently and record approval.
- Branch model: separate `feature/tara-link-l2` (or policy-approved) from MVP checkpoint; MVP Release Validation continues on MVP checkpoint/release branch.
- Update/approve ADRs: D-01/ADR-LINK-05 (SQL atomic usage/Redis boundaries), D-04/ADR-LINK-10 (QRCoder/ZXing/ClosedXML license/security/dependency review), D-05, D-06/ADR-LINK-06, D-10; optional PublishSequence ADR.
- Approve exact package versions/locks before adding any package; feature flags default off.
- Deliverables: approved ADR updates, package license/security/dependency/.NET10/maintenance review, updated OpenAPI draft, test plan updates.

### Phase L2.A — Sensitive Links, Scheduling & Access Controls
Work items: LINK-L2-003, 004, 005, 012(usage-related), 017, 018, plus D-01/D-05 dependencies (LINK-L2-011 Redis pieces as needed).
- D-05 password-protected flow (SQL hash, verify endpoint/rate limit/antiforgery, grant/revocation/invalidation, no secret leaks).
- D-01 Single/Limited-Use atomic SQL consumption with fail-closed uncertainty, idempotency; Redis coordination/cache optional and never authoritative; concurrency/failover tests.
- Scheduled links and advanced access policies; bot detection, device analytics and optional GeoIP source approval/provider (offline/trusted; no unapproved external IP leak).
- Security tests: brute-force, hash leakage, usage races/crash/timeout, Redis loss, IP/proxy spoofing, tenant scope, HEAD/prefetch non-consume.

### Phase L2.B — Analytics Transport, Engine, Retention & Reporting
Work items: LINK-L2-006, 007, 008, 019, plus dimensions from 018.
- RabbitMQ using existing infra + Outbox/Event Management; async batch, idempotency/dedup, bounded/backpressure/retry/DLQ/monitoring; redirect independence from analytics failure.
- Rollup hourly/daily, dimensions (country/device/browser/OS/bot/referrer/UTM), P95/P99/unique approx, range comparisons.
- Retention defaults 90 days raw / 24 months aggregated (configurable), cleanup/index/rollup/growth design.
- Dashboard/report + CSV/Excel export (ClosedXML after D-04 approval), permission/tenant isolation/formula sanitization.

### Phase L2.C — QR, Bulk, Import/Export
Work items: LINK-L2-001, 002, 009, 010 (plus LINK-L2-008 export interaction).
- D-04 package gate approval; QR generation/customization/bulk ZIP; decode tests with ZXing.Net (test-only if no runtime need).
- Bulk operations, bulk link generation, CSV/Excel import/export with preview/validation/progress/error report/duplicate policy/background jobs; limits/security/package gate.
- Tests: QR decode/customization, Zip Slip/zip bomb, formula injection, CSV encoding, tenant isolation, job cancel/restart.

### Phase L2.D — Redis Integration & Distributed Rate Limiting
Work items: LINK-L2-011 (supports 003/004/005/006 as applicable).
- Redis cache optional (immutable/negative/stampede/invalidation/metrics), distributed rate limiting with approved fail-closed/fallback policy, TLS/auth/secret store, bounded memory/TTL, cache key isolation host/environment/tenant/version.
- Guarantee normal redirect path does not require SQL/Redis; strict usage remains SQL authority; Redis failover never reuses consumed link.
- Failover/outage/cache poisoning/stampede tests.

### Phase L2.E — Frontend, Testing, Performance & L2 Acceptance
Work items: LINK-L2-014, 015, 016, 012 (L2 test scope).
- Frontend L2 flows, permission-aware UI, four UI states/locales/RTL/LTR/dark/light/responsive; E2E.
- Automated tests across all L2 items; integration labs for SQL/Redis/RabbitMQ (as approved).
- Performance/staging evidence coordinated with `LINK-OPS-008/009`; local profiling only as development baseline, no blind Kestrel/Runtime tuning.
- Regression of full TARA suite and MVP features; feature flags off default; security review; phase report and decision for L3 only after acceptance.

## 5. Work Item Dependency Map

| Work Item | Title (Short) | Depends On | Phase | Primary Verification |
| --- | --- | --- | --- | --- |
| LINK-L2-001 | QR Code Generation PNG/SVG | MVP checkpoint, D-04 package approval | L2.C | PNG/SVG decode, field validation, flag off |
| LINK-L2-002 | QR Customization/Logo/Template/Bulk ZIP | L2-001, L2-009, D-04 | L2.C | Logo scan, ZIP safety, bulk job, tenant IDs |
| LINK-L2-003 | Password-Protected Links | MVP checkpoint, D-01, D-05 | L2.A | Hash storage, no leak, rate-limit, revocation |
| LINK-L2-004 | Single/Limited-Use Atomic | MVP checkpoint, D-01/ADR-LINK-05 (Redis coordination optional via L2-011, no cycle) | L2.A | Multi-node race, crash/retry, Redis failover, SQL fail-closed |
| LINK-L2-005 | Advanced Access Policies | L2-003, L2-018, MVP | L2.A | CIDR/time/device/geo/proxy spoof/tenant |
| LINK-L2-006 | RabbitMQ Analytics Transport | L1-013, D-06 | L2.B | Broker outage redirect-safe, DLQ, dedup, backpressure |
| LINK-L2-007 | Analytics Engine/Rollups/Dimensions | L2-006, L2-018, LINK-OPS-002 | L2.B | Rollup vs raw, P95/P99, unique, tenant |
| LINK-L2-008 | Dashboard/Reports/CSV-Excel Export | L2-007, L2-019, D-04 | L2.B | Filter parity, formula sanitize, permission, large job |
| LINK-L2-009 | Bulk/Import/Export/Bulk Generation/Jobs | L2-006, L2-008, L2-010, D-04 | L2.C | Preview/validation/progress/duplicate/cancel/tenant |
| LINK-L2-010 | Bulk/Import Security & Package Gate | L2-008, L2-009, D-04 | L2.C | License/security/dependency scan, formula/zip bomb |
| LINK-L2-011 | Redis Integration/Cache/Distributed Rate Limit | L1-011, L2-004, D-01 | L2.D | Cache hit/invalidation, outage/failover, rate limits, redirect path no mandatory Redis/SQL |
| LINK-L2-012 | Performance/Load/Stress/Soak L2 | L2-011, L2-006, LINK-OPS-008 | L2.E | Fixed-rate profiles, bottleneck evidence, no blind tuning |
| LINK-L2-013 | Security Blocklist/Quarantine/Abuse/Brute-Force | L1-020, L2-003, L2-018 | L2.A | Quarantine/blocklist/abuse/brute-force/audit |
| LINK-L2-014 | Frontend L2 | L2-001..013, L2-017..019 | L2.E | UI flows, permissions, RTL/LTR/dark/light/responsive |
| LINK-L2-015 | Automated Tests L2 | L2-001..014, L2-017..019, L2-010 | L2.E | All L2 test scenarios, failover/labs |
| LINK-L2-016 | L2 Acceptance & Phase Report | L2-015, MVP checkpoint | L2.E | Full regression/security/perf evidence, flags off, sign-off |
| LINK-L2-017 | Scheduled Links | L1-006, L1-010, L2-005 | L2.A | UTC/timezone/bounds/publish/rollback |
| LINK-L2-018 | Bot Detection/Device Analytics/GeoIP | L2-007 + approved GeoIP source if used | L2.A | Bot/device/geo labels, unknown-safe, privacy |
| LINK-L2-019 | Analytics Retention & Lifecycle | L2-007, D-10, LINK-OPS-002 | L2.B | 90d/24m boundaries, cleanup/rollup/index/growth |

**Critical path:** L2.0 gate/packages → D-01/D-05 sensitive usage/password → L2-011 Redis/rate limit + L2-006 RabbitMQ → L2-007 rollups + L2-019 retention → L2-008/009 export/import → L2-014/015/016 acceptance. QR/bulk and access/bot/geo work can proceed in parallel after package/ADR gate.

## 6. Parallel Development Model (Two Independent Tracks)

| Track | Branch / Scope | Starts | Continues While Other Runs | Exit / Gate |
| --- | --- | --- | --- | --- |
| **MVP Release Validation Track** | MVP checkpoint/release branch; `LINK-OPS-001..011` | Immediately after MVP Git Checkpoint (or when staging inputs available) | Yes; must not be removed/forgotten when L2 starts | Real staging evidence, Production readiness/sign-off |
| **L2 Development Track** | Separate L2 branch from MVP checkpoint; `LINK-L2-001..019` | **Only after** MVP checkpoint is independently created/recoverable and L2 start approved | Yes; parallel with MVP validation | L2 acceptance, security/load/soak, separate release candidate |

Rules:
- No L2 implementation before MVP Git Checkpoint; no L2 code/package commits mixed into MVP checkpoint.
- No unfinished L2 feature enters any MVP releasable build; MVP release branch does not receive L2 changes until L2 is accepted and a separate product decision selects inclusion in a later release.
- Operational validation deliverables remain owned by the Release Validation Track; L2 changes must not invalidate or bypass them.
- Shared infrastructure changes required by L2 follow design review and target both tracks only after regression/approval.

## 7. Rollout, Feature Flags & Rollback

- Each L2 capability behind independent default-off flags listed in section 3; per-environment enablement approved; kill switch tested.
- Sensitive features fail-closed when dependency (SQL/Redis/GeoIP/policy) uncertain; normal links continue snapshot/LKG redirect path.
- Rollback per feature: disable flag; revert branch changes; publish config rollback; LKG compatibility check for binary rollback (see `PHASE_L1_2_REPORT.md`).
- No schema destructive migrations; migrations additive with backup/restore gate (`LINK-OPS-002` staging).

## 8. Test & Evidence Strategy

- **Unit/Integration:** all existing MVP tests remain green; add L2 unit/integration tests per backlog; Full TARA regression.
- **Concurrency/Failover:** single-use race multi-node, Redis outage/failover (no reuse), SQL ambiguity fail-closed, RabbitMQ outage redirect-safe, retry/dup dedup, replay/rollback.
- **Security:** password hash/leak/brute-force, header spoof/client IP, tenant isolation/IDOR, SSRF/URL/logo/GeoIP, formula/CSV/Excel injection, zip bomb, secret redaction, permission checks, snapshot/password non-leak.
- **QR:** decode generated PNG/SVG/customized QR using ZXing.Net in tests (if approved; test-only if no runtime need).
- **Performance/Soak:** Local results are development baseline only; staging evidence via `LINK-OPS-008/009`; no Kestrel/Runtime tuning without bottleneck evidence.
- **Evidence discipline:** report actual executed results; unexecuted items remain Pending; never claim L2 completed from build-only.

## 9. Dependencies on Operations / Approvals

- L2 implementation start: owner approval after `MVP_GIT_CHECKPOINT_PLAN.md` execution.
- Package approval: D-04 review/selection before adding QRCoder/ZXing.Net/ClosedXML.
- Broker/Redis/GeoIP/SQL approval: D-01/D-06 + infrastructure/security/Data Owner approvals; staging environment inputs from `STAGING_DEPLOYMENT_PLAN.md`; reuse `LINK-OPS` validation where applicable.
- L3/L4 remain untouched; L2 phase report must not approve L3 automatically.

## 10. Planned Deliverables

- L2 ADR updates (D-01/D-04/D-05/D-06/D-10, optional PublishSequence), OpenAPI contract updates validated by schema/snapshot tests.
- L2 implementation, migrations, UI, scripts/tests, security/threat model updates, performance reports, L2 phase report.
- Updated `PRODUCT_BACKLOG.md` statuses/evidence, `ROADMAP.md`, `ACCEPTANCE_CRITERIA.md`, `DEPLOYMENT_GUIDE.md`, `OPERATIONS_RUNBOOK.md`, `RELEASE_READINESS_MATRIX.md`.
