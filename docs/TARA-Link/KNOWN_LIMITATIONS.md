# Known Limitations - TARA Link Release Candidate

> Status of RC: local Development Complete (conditional on owner review); Release Candidate Prepared/Locally Validated; Staging Not Started/Validated No; Production Not Ready (Pending owner decisions/operational gates).

## 1. Operational / Environment Blockers (Not Code Defects)

1. **Staging not available** — no real Staging multi-host deployment/HTTPS/TLS/DNS/trusted-proxy/IIS 10/.NET 10 hosting bundle validation (`LINK-OPS-001`, `003`, `004`, `005`).
2. **SQL Server 2022 actual server** — RC migration/backup/restore/DR validated only on LocalDB; real SQL Server 2022 upgrade/backup/restore drill Pending (`LINK-OPS-002`, `006`).
3. **RabbitMQ** — local port 5672 closed; outbox/notification lab uses logging stub; real publish/consume/retry/DLQ/backpressure/outage Pending (`LINK-OPS-007`/L4 ops).
4. **Redis** — local port 6379 closed; distributed rate limiting/failover/cache behavior not validated; real sensitive-link Redis failure/recovery lab Pending.
5. **RASA** — no real contract/endpoint/credentials; adapter + honest test double only (`Simulated`); real delivery E2E and provider callbacks Pending.
6. **External webhook receivers** — local loopback only; public/TLS/egress/firewall/real endpoint failure/circuit/DLQ lab Pending.
7. **Secret Manager & rotation drills** — key ring/config supports rotation but organizational secret manager integration, webhook encryption key rotation/re-encryption runbook execution, API consumer rotation drill, RASA credential rotation drill Pending. Configured key/API consumer secrets in dev/test are placeholders only.
8. **Multi-node real HA** — local two-process SQL LocalDB lab proves claims/quotas; real multi-host Staging HA, clock skew, DB outage, graceful shutdown under load Pending (`LINK-OPS-007`).
9. **Global API rate limiting** — `RequestsPerMinute` remains per-node in-memory; API consumer per-minute quota is DB-serialized; Redis distributed global limiter not implemented (requires ADR/staging/owner decision). L2 sensitive links fail-closed design unchanged.
10. **Performance capacity** — local loopback only; 2000 RPS latency saturation reproduced (P95 ~536 ms local) without isolating load generator vs server; 5000 RPS not executed; HTTPS/multi-host profiles, smart routing/password/single-use/limited-use load profiles Pending (`LINK-OPS-008`). No Production capacity guarantee from local numbers.
11. **24h soak / DR** — not executed (`LINK-OPS-009`), backup/restore/DR plan documented but not drilled (`LINK-OPS-006`).
12. **Independent security review/pen test** — local review only; independent sign-off Pending (`LINK-OPS-011`). Accessibility/axe audit Pending.

## 2. Functional / Architectural Limitations (Accepted for RC)

1. **Campaign clock scheduling** — campaign start/end auto-transition by scheduler not implemented; transitions API-driven (L4 documented).
2. **Report/job processing** — sequential per worker instance; claims make concurrent instances safe; report run content stored in DB with no automatic cleanup/object storage streaming; large report retention/cleanup Pending ops.
3. **Notification/Webhook retention** — delivery/notification/event tables grow; automated cleanup/retention not implemented in RC.
4. **At-least-once delivery** — webhooks/notifications are at-least-once; crash between external send and result commit may duplicate delivery; receivers must dedupe by event id; no exactly-once claim.
5. **Single-instance coordination fallbacks** — SQL Server `sp_getapplock` and row claims require SQL Server (relational) for true cross-process safety; InMemory fallback local lock only for tests. Analytics publisher/consumer RabbitMQ pipeline is broker-driven when enabled, not validated.
6. **Webhook secret rotation** — new secret replaces immediately; no dual-secret acceptance overlap window; receivers must switch atomically. Webhook test/secret rotation returns secret once.
7. **Conversion idempotency DB constraints** — SQL app-lock serialization + query checks; optional filtered unique constraints not added; concurrent multi-process duplicate window mitigated by app-lock but DB constraint hardening recommended for future.
8. **Filtered unique delivery index** — upgrade to RC on existing DB with duplicate non-replay delivery rows could fail migration; pre-upgrade duplicate check documented.
9. **Backlog items not implemented** — `LINK-L4-007` non-RASA JAM/LMS/TMS integration contracts/samples, `LINK-L4-009` RAAVI/CDN signed authZ, `LINK-L4-010` JAM/LMS/TMS samples, `LINK-L4-014` PRTG/DR/runbook validation remain Pending; `LINK-L4-008` real RASA Pending.
10. **L3 per-node counters** — RoundRobin/WeightedRandom/WeightedRoundRobin state per proxy process memory resets on restart (L3 ADR limitation unchanged).
11. **Build warnings** — 18 unique warning lines in final build (initial full scan 27 incl. 3 in-scope warnings fixed) remain: existing package prune advisories (NU1510), test-only xUnit analyzer/CA2014/unused test fields; no suppression added; in-scope nullability/unread parameter warnings fixed. See `FINAL_BUILD_REPORT.md`.
12. **Accessibility** — FA/EN RTL/LTR, dark/light, responsive, mobile overflow and permission UI validated; formal WCAG/axe/keyboard audit Pending.
13. **SDK publication** — SDK packages built locally only, not published/signed; SDK endpoint coverage limited to documented core methods.
14. **GeoIP** — disabled in local environment; GeoIP data source validation Pending (backlog L4 ops).
15. **No L5/product scope added** — no new features outside approved L1-L4; RC changes are hardening/coordination/security/tests/docs/package.

## RC.1 Freeze Addendum (2026-12-28)

- QR PNG renderer Open Finding RC1-TS-01: rare unscannable PNG for certain content/size combinations where requested pixel size is not an integer multiple of total modules (diagnostic 0.5-0.75% random URLs at 512px; SVG unaffected; deterministic failing URLs reproduce at 512 and improve at 513/ECC Q). Fix planned for 1.0.0-rc.2; RC.1 frozen package unchanged.
- Test stability Open Findings RC1-TS-02 (100ms loopback probe timeout harness timing under full parallel suite load) and RC1-TS-03 (notification test early Any-Simulated polling race); both test-only, no product defect reproduced isolated/stress; fixes planned for 1.0.0-rc.2; no skip/removal/relaxation in RC.1. Details TEST_STABILITY_REPORT.md.
- All 24 operational items (LINK-OPS-001..011, LINK-L4-OPS-001..013) remain Pending; Staging readiness docs/controlled package verifier prepared, no deployment or external integration executed.