# MVP Development Acceptance — TARA Link

> Date: 2026-12-27  
> Baseline reviewed: L0, L1, L1.1, L1.2 (uncommitted working tree on `main` at `c9b8354`)  
> Document status: **MVP Development Accepted**; operational validation remains an independent Pending track.

## 1. Acceptance Status

| Area | Status | Basis |
| --- | --- | --- |
| MVP Development | **Accepted** | L0/L1/L1.1/L1.2 development activities, implementation, automated/browser/lab evidence reviewed and accepted |
| QA Readiness | **Conditionally Accepted** | Automated unit/integration/E2E/concurrency/HA-lab evidence green; staging/real-environment validation remains Pending |
| Pilot Readiness | **Conditionally Accepted** | Controlled pilot possible only with approved staging/operational evidence and explicit release approvals |
| Production Readiness | **Pending** | `MVP_OPERATIONAL_BACKLOG.md` (`LINK-OPS-001..011`) and real environment evidence not complete; no Production approval |
| Operational Validation | **Pending** | Independent Release Validation Track; all items currently Pending; no item claimed Completed without real evidence |

## 2. Documents Reviewed

- `PHASE_L1_2_REPORT.md` — L1.2 implementation, fixes, test counts, local performance/soak/dependency/security results.
- `GIT_PRE_COMMIT_REVIEW.md` — working tree grouping and pre-commit findings.
- `MVP_RELEASE_CHECKLIST.md` — release gate status and pending items.
- `ACCEPTANCE_CRITERIA.md` — L1/L1.1/L1.2 criteria evidence and Pending statuses.
- `STAGING_DEPLOYMENT_PLAN.md` — staging topology, prerequisites, access inputs and rollback/backup procedures.
- `SECURITY_REVALIDATION_REPORT.md`, `DEPENDENCY_SECURITY_ASSESSMENT.md`, `CONCURRENCY_TEST_REPORT.md`, `HA_VALIDATION_REPORT.md`, `E2E_TEST_REPORT.md`, `DNS_TLS_VALIDATION_REPORT.md`, `PERFORMANCE_TEST_REPORT.md`, `SOAK_TEST_REPORT.md`, `TRUSTED_PROXY_GUIDE.md`, `L2_DECISION_REVIEW.md`.
- Git working tree: `main` / `c9b8354`; 68 modified tracked files + 128 untracked files (196 paths); no commit/push/merge/tag performed.

## 3. Accepted Development Scope & Evidence

| Evidence area | Actual result (L1.2 final) |
| --- | --- |
| Backend build | Release build success |
| Unit tests | 162 passed / 0 failed / 0 skipped |
| Proxy integration tests | 21 passed / 0 failed / 1 skipped (existing live-Kestrel placeholder) |
| PoC integration tests | 3 passed / 0 failed / 2 skipped (existing placeholders) |
| SQL concurrency | 7/7 real SQL LocalDB scenarios passed |
| Real browser E2E | 3/3 Playwright tests passed in 102,893.817 ms; 13 screenshots; clean diagnostics |
| Multi-process HA lab | All 15 steps passed with real Management API + SQL LocalDB + 2 Proxy Host processes + Node Agents; LKG load verified after checksum fix |
| Trusted proxy tests | 8/8 passed (fail-closed default, trusted IP/CIDR, untrusted peer, invalid/wildcard config, multi-hop chain, spoofed leftmost, disabled header types) |
| LKG loader tests | 5/5 passed (canonical checksum, versioned/legacy filenames, tamper, path traversal/version mismatch, invalid JSON) |
| OpenAPI contract tests | 3/3 passed; 30 Link operations across 21 paths typed with statuses/errors/ETag/pagination/Idempotency/If-Match; snapshot equality enforced |
| Frontend build | Console PWA build success |
| Dependency audit | All 20 projects/vulnerability scan clean; `Microsoft.AspNetCore.WebUtilities` 2.3.0 advisory remediated in test project without suppression |
| Local fixed-rate performance | Local open-loop evidence recorded (100/500/1000/2000/5000 attempts, analytics on/off, 2-node, YARP baseline/with-link, mixed, publish during load); not a Production capacity approval |
| Soak harness | Enhanced harness validated only for 15 s; 24 h soak Pending |

## 4. Accepted MVP Capabilities

- Domain management + DNS TXT/Admin verification state machine; link CRUD/slug/query policy/duplicate/delete/restore/purge/bulk enable-disable; categories/tags/settings; ETag/optimistic concurrency/idempotency.
- Immutable Link snapshot compiler/LKG (`links.json`, versioned `snapshot.vN.json`, atomic manifest swap, checksum/tamper rejection), Node Agent sync/ETag/ack, rollback, last-known-good behavior.
- Data Plane `TARA.LinkResolver` (redirects, errors FA/EN, methods, rate limiter, analytics event sink/ingestion/dedup/retention), YARP pipeline integration.
- Management API Link REST APIs with feature gate, permission policies, tenant/environment scope, audit/redaction, OpenAPI contracts.
- Console Link pages/forms/permission-aware nav; Restore/Purge/Duplicate/show-deleted/confirmations/auto-refresh/notices; FA/EN RTL/LTR dark/light; responsive basics.
- Trusted-proxy forwarded-header shared infrastructure (fail-closed default, explicit allowlists, CIDR validation, forward limit, spoof prevention) and guide.
- Feature flags remain default off in Production (`Tara:Link:Enabled=false`, `Tara:Link:ResolverEnabled=false`); schema migration additive; rollback plan documented.
- L0/L1/L1.1/L1.2 documentation, ADRs, test reports, staging plan, trusted proxy guide, dependency/security assessments.

## 5. Restrictions & Governance

1. **No additional optional MVP feature phases:** remaining real-environment activities are managed exclusively as the independent Release Validation Track (`MVP_OPERATIONAL_BACKLOG.md`, `LINK-OPS-001..011`); this document does not create extra MVP development phases.
2. **No Production readiness claim:** Production Readiness remains **Pending** until all `LINK-OPS-*` blockers have real evidence and explicit approvals. QA/Pilot remain conditional.
3. **No L2 spillover into MVP:** L2 is planned in `L2_IMPLEMENTATION_PLAN.md`; implementation must not start until the MVP Git Checkpoint is independently created/recoverable and explicitly approved. No incomplete L2 feature may enter an MVP releasable artifact. L3/L4 out of scope.
4. **No commits performed:** this acceptance is a development/planning record only; Commit/Push/Merge/Tag remain pending owner approval per `MVP_GIT_CHECKPOINT_PLAN.md`.
5. **Operational track continuity:** starting L2 on a separate branch must not remove, defer indefinitely, or obscure `LINK-OPS` work; MVP release branch remains isolated from L2 development.
6. **Performance:** local fixed-rate results are evidence for development acceptance only; local 2000 RPS saturation/5000 failure are not Production capacity, and Runtime/Kestrel tuning is prohibited without identified real bottleneck from staging profiling.

## 6. Acceptance Conditions Carried Forward

- Complete `LINK-OPS-001..011` with evidence (see operational backlog).
- Complete MVP Git Checkpoint review and owner-approved commit plan (`MVP_GIT_CHECKPOINT_PLAN.md`).
- Approve L2 architecture decisions (`L2_DECISION_REVIEW.md`) and implementation plan (`L2_IMPLEMENTATION_PLAN.md`) only after checkpoint; packages D-04 require explicit review/approval before addition.
- Keep existing user/Intelligence/Console changes separated from TARA Link checkpoint commits; no destructive Git operations.

## 7. Acceptance Sign-off Record

| Role | Decision | Name / Date |
| --- | --- | --- |
| Product Owner | MVP Development Accepted; Production Pending | Owner approval recorded in conversation 2026-12-27; formal commit/release approval remains separate |
| Engineering Lead | Development accepted per L1.2 evidence | Pending signature/name |
| QA Lead | QA/Pilot Conditional | Pending signature/name |
| Security | Automated security evidence accepted with residual risks; Final Security Review Pending | Pending signature/name |

**Final statement:** L0, L1, L1.1 and L1.2 development activities are accepted as the TARA Link MVP baseline. QA/Pilot readiness is conditional; Production readiness and operational validation are Pending independent release-validation work. No commit, push, merge, tag, Production change, or L2 implementation is authorized by this acceptance.
