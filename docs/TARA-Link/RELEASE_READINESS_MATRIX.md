# Release Readiness Matrix — TARA Link

> Date: 2026-12-28  
> Baseline: MVP Development Accepted (L0 + L1 + L1.1 + L1.2) and MVP Checkpoint committed locally (`09d8c0b` on `feature/tara-link-mvp`); L2 implemented on `feature/tara-link-l2`; no Push/Merge/Tag/Production change.  
> Legend: **Accepted/Pass** = evidence executed and reviewed; **Conditional** = development accepted, dependent on independent release-validation evidence/policy; **Pending** = not executed in real environment; **Blocked** = requires owner input/approval.

## 1. Overall Readiness Status

| Readiness Level | Status | Meaning / Gate |
| --- | --- | --- |
| MVP Development | **Accepted** | L0/L1/L1.1/L1.2 development and tests accepted; see `MVP_DEVELOPMENT_ACCEPTANCE.md` |
| QA Readiness | **Conditionally Accepted** | Automated unit/integration/E2E/concurrency/HA-lab evidence green; staging/real-environment QA evidence pending |
| Pilot Readiness | **Conditionally Accepted** | Only in controlled scope after required staging/operational evidence and approvals; no unrestricted exposure |
| Production Readiness | **Pending** | Requires completion of `LINK-OPS-001..011` with real evidence and approvals |
| Operational Validation | **Pending** | Independent Release Validation Track (`MVP_OPERATIONAL_BACKLOG.md`); no item Complete without evidence |
| L2 Development | **Implemented / Accepted for development** | All `LINK-L2-001..019` implemented on `feature/tara-link-l2`; automated tests green; staging evidence/Broker/Redis/GeoIP labs and L2 browser E2E 3/3 passed; security re-review passed; staging/Redis/RabbitMQ labs pending; not Production-released |

## 2. Development & Quality Gate Matrix

| Gate / Criterion | Status | Evidence | Owner / Next Action |
| --- | --- | --- | --- |
| Backend Build (.NET 10) | **Pass** | `dotnet test TARA.slnx -c Release --no-restore` exit 0 (build+tests) | Engineering |
| Frontend Build | **Pass** | `npm.cmd run build` PWA build success | Frontend Lead |
| Unit Tests | **Pass** | 162 passed / 0 failed / 0 skipped | Engineering |
| Integration Tests | **Pass** | Proxy 21 passed / 1 skipped (existing live placeholder); PoC 3 passed / 2 skipped (existing placeholders) | Engineering |
| Real Browser E2E | **Pass** | 3/3 Playwright Chrome tests passed; 102,893.817 ms; 13 screenshots; clean diagnostics | QA/Frontend |
| SQL Concurrency | **Pass** | 7/7 real SQL LocalDB scenarios | Backend |
| Tenant/Environment Isolation | **Pass** | Tenant isolation + cross-environment IDOR tests; accepted baseline | Security/Backend |
| Feature Flags Default Off | **Pass** | Production defaults false; disabled feature tests | Backend/Release |
| OpenAPI Contract/Validation | **Pass** | 30 Link ops/21 paths typed schemas/statuses/ETag/Idempotency/If-Match; 3 contract tests; snapshot equality/re-export | API Owner |
| Trusted Proxy Unit/Integration Matrix | **Pass (automated)** | 8/8 tests (fail-closed default, IP/CIDR, untrusted, invalid/wildcard, multi-hop, spoofed leftmost, header toggles); **real topology validation LINK-OPS-005 Pending** | Security/Platform |
| Dependency Audit | **Pass** | All 20 projects scan clean; WebUtilities 2.3.0 advisory remediated without suppression | Security/Engineering |
| Multi-Process HA Lab (single host) | **Pass (lab only)** | HA lab all 15 steps with real DLLs + SQL LocalDB; **real multi-host LINK-OPS-007 Pending** | Backend/QA |
| Security Review (development) | **Conditional** | `SECURITY_REVALIDATION_REPORT.md`; residual risks/global rate-limit decision; **Final Security Review LINK-OPS-011 Pending** | Security |
| Performance (local fixed-rate) | **Partial / Development baseline** | Local results recorded; not Production capacity; **HTTPS staging LINK-OPS-008 Pending** | Performance/QA |
| Soak (24h) | **Pending** | Only 15 s harness validation; **LINK-OPS-009 Pending** | Performance/QA |
| DNS/TXT & TLS (real) | **Pending** | Script/runbook ready; **LINK-OPS-003/004 Pending** | Network/Security |
| Staging Deployment | **Blocked/Pending** | Plan ready; owner inputs missing; **LINK-OPS-001 Pending** | DevOps/Owner |
| SQL Server 2022 Migration | **Pending** | SQL LocalDB tests passed; real SQL Server 2022 migration validation **LINK-OPS-002 Pending** | DBA/Backend |
| Backup/Restore | **Pending** | Procedures documented; drill **LINK-OPS-006 Pending** | DBA/DevOps |
| Rollback Drill | **Pending (real environment)** | API/HA lab/flags tested; full drill **LINK-OPS-010 Pending** | Release Manager/DevOps/QA |
| Git Checkpoint | **Created locally; Push/Tag pending approval** | Commit `09d8c0b591481003364f90a591eccf5956f6b6e0` on `feature/tara-link-mvp`; verification passed; see `MVP_CHECKPOINT_REVIEW.md` | Owner |

## 3. Local Performance Evidence & Limitations

| Scenario | Status | Key Result | Release Meaning |
| --- | --- | --- | --- |
| 100 RPS local, 1-node | Recorded baseline | P95 3.60 ms, 0 errors/dropped | Development baseline only |
| 500 RPS local, 1-node | Recorded baseline | P95 4.60 ms, 0 errors/dropped | Development baseline only |
| 1000 RPS local, 1-node | Recorded baseline | P95 9.90 ms, 0 errors/dropped | Development baseline only |
| 1000 RPS + Analytics local | Recorded baseline | P95 19.58 ms, queue 218→0, 0 drops | Dispatcher fix verified locally |
| 2000 RPS local | Saturation observed | P95 2657 ms (queueing) | Not Production capacity; bottleneck profiling required (`LINK-PERF-001`) |
| 5000 RPS local | Failed local capacity | 93.46% errors / 4429 dropped | Not valid capacity; official staging required if environment capacity permits |
| 500 RPS analytics-on/off, 2-node, YARP baseline/link, mixed, publish-during-load | Recorded local | No errors/drops; publish 200 v2 in 119 ms | Functional/local evidence only; staging HTTPS/multi-host Pending |

**Rule:** no Runtime/Kestrel tuning without real bottleneck evidence; local loopback results are not definitive Production capacity; `LINK-OPS-008` must establish staging capacity/bottleneck analysis, and `LINK-OPS-009` must establish 24 h stability.

## 4. Operational Release Validation Matrix (Production Blockers)

| ID | Validation Item | Status | Dependency | Owner |
| --- | --- | --- | --- | --- |
| LINK-OPS-001 | Staging Deployment | Pending | Owner staging inputs + approved checkpoint | DevOps/Platform |
| LINK-OPS-002 | SQL Server 2022 Migration | Pending | LINK-OPS-001 | DBA/Backend |
| LINK-OPS-003 | DNS TXT Verification | Pending | LINK-OPS-001/004 | Network/DNS + Backend |
| LINK-OPS-004 | TLS Validation | Pending | LINK-OPS-001 | Security + DevOps |
| LINK-OPS-005 | Trusted Proxy Validation | Pending | LINK-OPS-001/004 | Security + Network |
| LINK-OPS-006 | Backup and Restore | Pending | LINK-OPS-001/002 | DBA + DevOps |
| LINK-OPS-007 | Multiple Physical/Virtual Node Validation | Pending | LINK-OPS-001/005 | DevOps + QA |
| LINK-OPS-008 | HTTPS Load Test | Pending | LINK-OPS-001/004/007 + `LINK-PERF-001` | Performance/QA |
| LINK-OPS-009 | Soak Test 24h | Pending | LINK-OPS-001/007/008 setup | Performance/QA + DevOps |
| LINK-OPS-010 | Production Rollback Drill | Pending | LINK-OPS-001/002/006 | Release Manager/DevOps/DBA |
| LINK-OPS-011 | Final Security Review | Pending | LINK-OPS-004..008 & 010 | Security Lead |

All 11 items are **Release Blocking** for Production and remain **Pending** until real staging/production-like evidence is attached. Detail/fields: `MVP_OPERATIONAL_BACKLOG.md`.

## 5. Policy / Decision Gates (MVP)

| Decision / Policy | Current Position | Action Needed |
| --- | --- | --- |
| Global rate limit requirement | L1 per-node in-memory retained with documented limits; distributed/global not implemented | Owner/Product/Security decision: accept documented per-node limit for MVP or declare Release Blocker with approved L2 design |
| Trusted proxy for Management API | Implemented optional independent fail-closed `Tara:Management:ForwardedHeaders` (default disabled); policy unit-tested, staging chain validation under `LINK-OPS-005` | Configure explicit proxy IPs/CIDRs in staging; validate with real topology |
| `/health/details` & `/metrics` exposure | Proxy endpoints currently anonymous; Management requires Viewer auth | Network/IIS/VIP firewall restriction verified in LINK-OPS-001/004/005/011; do not expose publicly |
| Independent penetration test | Not executed | Decide requirement for Production release; execute under LINK-OPS-011 if required |
| Git checkpoint | Plan ready; no commit/push/merge/tag executed | Owner approval of `MVP_GIT_CHECKPOINT_PLAN.md` and commit execution |
| L2 packages D-04 | **Approved and added** (`QRCoder 1.10.0`, `ZXing.Net 0.16.11` test-only, `ClosedXML 0.105.1`); `L2_PACKAGE_REVIEW.md`; vulnerability scan clean | Maintain lock files/scan in CI |

## 6. L2 Preparation & Gate Matrix

| Item | Status | Condition / Evidence |
| --- | --- | --- |
| L2 architecture decisions D-01/D-04/D-05/D-06/D-10 | **Accepted & implemented** | `L2_DECISION_REVIEW.md`, updated ADR-05/06/10, new ADR-13, `L2_PACKAGE_REVIEW.md` |
| L2 backlog (LINK-L2-001..019) | **Implemented / Staging evidence pending for some** | `PRODUCT_BACKLOG.md` statuses updated; 016/012 staging parts tracked via `LINK-OPS`; `PHASE_L2_REPORT.md` |
| L2 implementation start | **Done** | MVP checkpoint `09d8c0b` created; `feature/tara-link-l2` branch/worktree used; local commits only |
| L2 tests | **Pass (automated)** | Unit 178 passed, Proxy 26 passed/1 skip, PoC 3 passed/2 skip, OpenAPI 3 passed, vulnerability scan clean; L2 browser E2E pending |
| MVP Release Validation Track continuity | **Required / Pending** | `LINK-OPS-001..011` remain Pending on MVP checkpoint; L2 does not approve Production or replace operational evidence |
| L3 | **Implemented (Development)** | `PHASE_L3_REPORT.md`, L3 gate matrix in section 7; automated + local E2E evidence pass; staging operational evidence pending |
| L4 | **Not Started** | Awaiting explicit owner approval after L3 review; no L4 code implemented |

## 7. Release Decision Summary

- **MVP Development:** Accepted.
- **QA / Pilot:** Conditional; controlled validation only.
- **Production:** **Not Approved / Pending** until `LINK-OPS-001..011` and policy decisions complete with real evidence.
- **Git:** MVP checkpoint commit created locally (`09d8c0b`); Push/Merge/Tag awaiting separate owner approval; L2 branch local only.
- **L2:** Implemented and accepted for development scope on `feature/tara-link-l2`; staging/real-component evidence and L2 browser E2E pending; not Production-released.
- **L3:** Implemented at Development scope on `feature/tara-link-l3`; automated tests (Unit 197 passed, Proxy 33 passed/1 skip, PoC 3 passed/2 skip), OpenAPI contract, vulnerability scan, Console build, L3 E2E 2/2 and L2 E2E 3/3 pass locally; staging/operational labs and security sign-off remain Pending; not Production-released.
- **L4:** Not started; awaiting owner approval after L3 review.

## 7. L3 Development Gate Matrix (2026-12-28)

| Item | Status | Condition / Evidence |
| --- | --- | --- |
| L3 backlog `LINK-L3-001..014` | **Implemented (Development)** | Destinations/rules/policy/simulator/experiments/health/failover/snapshot/traces/API/UI/E2E/tests/docs; statuses in `PRODUCT_BACKLOG.md`; `PHASE_L3_REPORT.md` |
| L3 shared engine + snapshot | **Verified (automated + E2E)** | Shared `LinkRoutingEngine`; additive snapshot fields with legacy compatibility; publish→real proxy resolver in L3 E2E |
| L3 security controls | **Verified (automated)** | SSRF/DNS pinning/private allowlist tests; rule whitelist/no regex; tenant/permission negative tests; trace privacy; ETag concurrency |
| L3 automated tests | **Pass** | Unit **197 passed / 0 failed**, Proxy **33 passed / 1 existing skip**, PoC **3 passed / 2 existing skips**, OpenAPI contract pass, vulnerability scan clean |
| L3 browser E2E | **Pass (local real Chrome)** | L3 spec **2/2 passed** (1.7m) with 14 screenshots; L2 regression **3/3 passed** (2.1m) |
| L3 staging labs | **Pending** | Real SQL Server 2022 migration, external health probe network, multi-node snapshot/health propagation, HTTPS load/24h soak, alert delivery drill remain in `LINK-OPS` / staging validation |
| L4 | **Not Started** | Requires explicit owner approval after L3 review; no L4 code or docs scope implemented |
| Production | **Not Approved** | `LINK-OPS-001..011` remain Pending blockers; L3 does not change Production flags (default off) |

## L4 Addendum (2026-12-28) - L4 Readiness

| Area | Implemented | Automatically Tested | Locally Validated | Staging Validated | Production Ready | Pending / Blocked |
| --- | --- | --- | --- | --- | --- | --- |
| Policies/quotas/apps/ownership | Yes | Yes | Yes | No | No | Multi-node quota gate; staging |
| API consumers | Yes | Yes | Yes (E2E) | No | No | Secret manager/staging rotation drill |
| Events/outbox/webhooks | Yes (stub broker locally) | Yes | Yes (E2E loopback) | No | No | Real RabbitMQ/external webhook receiver/staging, multi-node workers, key-rotation drill |
| Notifications/RASA boundary | Yes (adapter + test double) | Yes | Yes (Simulated only) | No | No | Real RASA contract/credentials/delivery E2E |
| Campaigns/UTM/conversions | Yes | Yes | Yes (E2E) | No | No | Staging traffic validation; DB uniqueness hardening recommended |
| Scheduled reports/automation | Yes | Yes | Yes (E2E CSV + run) | No | No | Real RASA/email delivery, report retention, DR/soak |
| Dashboard/usage/UI | Yes | Yes | Yes (E2E incl. FA/EN, themes, mobile, viewer/tenant) | No | No | Accessibility/pen test |
| SDKs/developer docs | Yes | .NET Yes; TS local 3 tests | Local builds | No | No | Package publication approval; staging usage |
| Overall phase L4 | Yes (local) | Yes (local suites) | Yes (local harness) | No | No | Staging + Operational gates LINK-OPS-001..011 + final security review |

## RC Addendum (2026-12-28)

| Gate | RC Status | Evidence |
| --- | --- | --- |
| Development | **Development Complete (local, conditional owner review)** | 0 open Critical/High code findings; unit 217/217; proxy 33+1skip; PoC 3+2skip; combined E2E 10/10; HA lab 15/15; two-process lab 9/9; SDK validation; build/scan clean |
| Release Candidate | **Prepared / Locally Validated** | Local package built with manifest/checksums/templates/SDKs/migrations/docs; not published/installed |
| Staging | **Not Started / Not Validated** | `LINK-OPS-001..011` + L4 ops Pending (SQL Server 2022/RabbitMQ/Redis/RASA/TLS/multi-host/load/soak/DR/rotation/security review) |
| Production | **Not Ready** | Pending Staging/operational/security/integration gates + owner approval; no push/merge/tag/deploy |
Details: `FINAL_DEVELOPMENT_ACCEPTANCE.md`, `RELEASE_READINESS_REPORT.md`, `KNOWN_LIMITATIONS.md`, `FINAL_BUILD_REPORT.md`, `FINAL_REGRESSION_TEST_REPORT.md`.