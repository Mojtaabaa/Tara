# Release Readiness Matrix — TARA Link

> Date: 2026-12-27  
> Baseline: MVP Development Accepted (L0 + L1 + L1.1 + L1.2); no Git commit/push/merge/tag; no Production change; L2 Not Started.  
> Legend: **Accepted/Pass** = evidence executed and reviewed; **Conditional** = development accepted, dependent on independent release-validation evidence/policy; **Pending** = not executed in real environment; **Blocked** = requires owner input/approval.

## 1. Overall Readiness Status

| Readiness Level | Status | Meaning / Gate |
| --- | --- | --- |
| MVP Development | **Accepted** | L0/L1/L1.1/L1.2 development and tests accepted; see `MVP_DEVELOPMENT_ACCEPTANCE.md` |
| QA Readiness | **Conditionally Accepted** | Automated unit/integration/E2E/concurrency/HA-lab evidence green; staging/real-environment QA evidence pending |
| Pilot Readiness | **Conditionally Accepted** | Only in controlled scope after required staging/operational evidence and approvals; no unrestricted exposure |
| Production Readiness | **Pending** | Requires completion of `LINK-OPS-001..011` with real evidence and approvals |
| Operational Validation | **Pending** | Independent Release Validation Track (`MVP_OPERATIONAL_BACKLOG.md`); no item Complete without evidence |
| L2 Development | **Not Started / Gated** | Starts only after independent MVP Git Checkpoint is approved/created and L2 start approved; separate branch |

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
| Git Checkpoint | **Pending owner approval** | `MVP_GIT_CHECKPOINT_PLAN.md` ready; no commit/push/merge/tag executed | Owner |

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
| Trusted proxy for Management API | Proxy Host supports trusted proxy; Management API does not consume forwarded headers | Decide whether required for staging/Production; if yes approve/test separate change |
| `/health/details` & `/metrics` exposure | Proxy endpoints currently anonymous; Management requires Viewer auth | Network/IIS/VIP firewall restriction verified in LINK-OPS-001/004/005/011; do not expose publicly |
| Independent penetration test | Not executed | Decide requirement for Production release; execute under LINK-OPS-011 if required |
| Git checkpoint | Plan ready; no commit/push/merge/tag executed | Owner approval of `MVP_GIT_CHECKPOINT_PLAN.md` and commit execution |
| L2 packages D-04 | Planning candidates only | License/security/dependency/.NET10/maintenance review and owner approval before adding |

## 6. L2 Preparation & Gate Matrix

| Item | Status | Condition / Evidence |
| --- | --- | --- |
| L2 architecture decisions D-01/D-04/D-05/D-06/D-10 | **Accepted as planning basis** | Recorded in `L2_DECISION_REVIEW.md`; package/ADR approval still required before code |
| L2 backlog (LINK-L2-001..019) | **Planned / Not Started** | `PRODUCT_BACKLOG.md` + `L2_IMPLEMENTATION_PLAN.md`; includes all required capabilities |
| L2 implementation start | **Blocked by gate** | Requires independent MVP Git Checkpoint approved/created + explicit L2 start approval + separate branch |
| MVP Release Validation Track continuity | **Required** | `LINK-OPS-001..011` must continue while L2 development proceeds; no unfinished L2 in MVP release |
| L3/L4 | **Out of scope** | No implementation; future phase gates only after L2 acceptance |

## 7. Release Decision Summary

- **MVP Development:** Accepted.
- **QA / Pilot:** Conditional; controlled validation only.
- **Production:** **Not Approved / Pending** until `LINK-OPS-001..011` and policy decisions complete with real evidence.
- **Git:** Plan ready; commit/push/merge/tag awaiting owner approval.
- **L2:** Planning accepted as basis; implementation not started and gated by MVP Git Checkpoint and explicit approval.
