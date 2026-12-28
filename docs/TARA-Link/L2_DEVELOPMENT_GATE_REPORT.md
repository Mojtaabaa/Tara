# L2 Development Gate Report — TARA Link

> Date: 2026-12-28  
> Gate status: **Development Gate Passed (with staging-only operational items Pending).**  
> Scope: remaining development tests before L2 Checkpoint and L3 start. No Production change, Push, Merge, Tag or L4 work.

## 1. Baseline Verification

- Original user working tree `C:\Projects\Tara` (`main` `c9b8354`) verified untouched: 201 existing uncommitted paths remain.
- MVP worktree `C:\Projects\Tara-link-mvp` verified clean at `09d8c0b591481003364f90a591eccf5956f6b6e0` (`feature/tara-link-mvp`).
- L2 worktree `C:\Projects\Tara-link-l2` verified on `feature/tara-link-l2` starting at `56a28ff`; all L2 gate changes remain local/uncommitted until checkpoint step.

## 2. Browser E2E (Real Playwright / Chrome)

Harness extended with optional `-Spec` filter; L2 spec executed against real Management API, real Proxy Host, real destination server and Console Vite server (isolated temp sandbox; repository config untouched):

```text
powershell -ExecutionPolicy Bypass -File scripts\Run-TaraLinkL1E2E.ps1 -SkipBuild -Spec e2e/link-l2.spec.ts
```

Result: **3 passed, 0 failed, 0 skipped** in 128,035 ms; 14 screenshots under `artifacts/TARA-Link-E2E/screenshots/` (ignored artifacts).

Covered in real browser:

| Required E2E Area | Evidence / Assertion |
| --- | --- |
| Password-Protected Link | EN form + FA/RTL form, wrong/right flow, redirect to destination, cache/CSP checks |
| Single-Use Link | Interstitial GET does not consume; confirm redirects once; 410 on next attempt |
| Limited-Use Link | Two confirmations redirect; third POST returns 410 limit reached |
| Scheduled Link | Future-start link returns 410; active-window link redirects after snapshot publish |
| Access Policies | Policy configured in UI (CIDR + rate limit + distributed flag); loopback browser denied 403 |
| QR Code Designer / PNG / SVG / Bulk ZIP | UI preview, PNG download signature, SVG download, template save, bulk ZIP signature |
| CSV Import / Preview / Validation Error | Upload CSV with valid + invalid rows; preview counts 1/1; validation errors visible; job completes; error report download |
| Excel Import | Real XLSX upload, preview valid row, import job completes |
| Job History | Completed import/export rows, progress display, downloads, error report |
| CSV Export / Excel Export | UI background jobs produce real CSV and XLSX downloads (PK signature) |
| Advanced Analytics | Advanced metrics/dimension section visible with real proxy clicks; CSV and XLSX export downloads |
| Retention Settings | Policies page loads retention defaults, saves 90/24, runs retention cleanup |
| Distributed Rate Limit Policies | Secure page persists distributed rate policy for link (verified via API) |
| Abuse Reporting | Moderation page creates abuse report and resolves it to Reviewed |
| Quarantine | Moderation UI quarantines link; published snapshot excludes it (browser sees 404); UI release + republish restores redirect |
| Permission-based UI | Viewer sees no L2 privileged nav items, permission-denied alert on QR page, no export buttons |
| FA/EN, RTL/LTR, Dark/Light, Responsive | QA-specified locale/theme combinations verified on QR page (html lang/dir/theme) + mobile viewport overflow check + screenshots |

Real defects discovered and fixed during browser E2E:

1. **CSP form-action blocked cross-origin destination redirects** after password/usage form submission in Chromium. Fixed by adding only the link destination origin to the form page CSP `form-action` (plus `'self'`), preserving strict CSP without wildcard; Proxy tests updated/verified.
2. **Stale async selection race** in Secure Link page could overwrite the selected link security/ETag after rapid link switching (causing 412). Fixed by guarding responses with target link ID in `loadSecurity()`.
3. **QR preview image locator/alt** replaced `VImg` with explicit accessible `<img>` for reliable preview/download rendering.
4. **Client router injection** in Import page replaced undefined Nuxt-style `navigateTo` with existing `useRouter()`.

## 3. Sensitive Link Security Re-Review

| Control | Verification | Result |
| --- | --- | --- |
| Single-Use concurrent use across nodes | Real SQL 20-way race test (Unit LocalDB) + two independent Proxy resolver hosts sharing authoritative consumption state (`Multi_node_single_use...`) | Pass (automated multi-node resolver + real SQL race) |
| Idempotency on duplicate request | Same consumption key 20-way concurrent SQL test returns consumed once/UsedCount 1; same signed token across two Proxy nodes idempotent | Pass |
| Replay cannot bypass single use | Replay same token returns idempotent consumed; new token after limit returns limit_reached; token hash is consumption key | Pass |
| Disconnect after consumption before redirect | Proxy test with authority returning null after commit: client gets 503; UsedCount remains consumed; new token returns 410 (no reuse) | Pass (fail-closed) |
| Sensitive responses not cached | Password form/errors, usage interstitial, 303 redirects, 410/503 pages all assert `Cache-Control: no-store` | Pass (automated/E2E) |
| Password change revokes old access | Existing grant cookie invalidated after snapshot `PasswordUpdatedUtc` epoch change; old password rejected, new accepted | Pass |
| Password hash not exposed | PBKDF2 hash only in SQL; absent from snapshot, security DTO, outbox events, bulk export, analytics; E2E/API tests | Pass |
| Disable/Quarantine across nodes | Quarantine excluded from snapshot compile; two resolver hosts reload updated snapshot and both return 404; disabled link returns 410 on both | Pass (snapshot propagation verified; real LKG nodes staging pending) |
| Access Policy not bypassed by sensitive flows | Policies evaluated before password/usage/routing; two-node and browser tests; policy-allowed CIDR denial 403 | Pass |

## 4. Real Infrastructure Check

Checked local real dependencies before gate validation:

- `127.0.0.1:6379` (Redis): not listening; no local `redis-server` executable found.
- `127.0.0.1:5672` (RabbitMQ): not listening; no local `rabbitmqctl` executable found.

Therefore real Redis/RabbitMQ integration labs remain **Pending** (no environment/credentials provided). No simulated result is reported as real environment proof.

Harness readiness:

- RabbitMQ pipeline automated tests exist for publish success, retry, bounded queue/drop metrics, local fallback, dead-letter persistence, consumer success/retry/DLQ (fake broker in `LinkL2InfrastructureTests`); real broker broker/TLS integration pending staging.
- Redis limiter/cache automated tests exist for distributed policy opt-in, fail-closed/fail-open policy, cache hit/miss/invalidation/scope isolation and Redis outage fallback; real Redis outage/failover lab pending staging.
- Real SQL Server 2022 migration/backup/restore, HTTPS staging load and 24h soak remain `LINK-OPS-002..011` Pending.

## 5. Development Gate Checks (Executed)

| Check | Command | Result |
| --- | --- | --- |
| Backend build/tests | `dotnet test TARA.slnx -c Release` | **Build success**; Unit **178 passed/0 failed/0 skipped**, Proxy **28 passed/1 skipped (existing placeholder)/0 failed**, PoC **3 passed/2 skipped (existing placeholders)/0 failed** |
| OpenAPI contract | Included in Unit run | **3 passed**; snapshot current |
| Frontend production build | `npm run build` | **Success** (PWA 228 entries, 18,654.87 KiB) |
| Browser E2E L2 | `Run-TaraLinkL1E2E.ps1 -SkipBuild -Spec e2e/link-l2.spec.ts` | **3 passed / 0 failed** (128,035 ms; 14 screenshots) |
| Dependency audit | `dotnet list TARA.slnx package --vulnerable --include-transitive` | **No vulnerable packages in 20 projects** (previous L2 run; no package changes since) |
| Local performance regression | 500 RPS L1/L2 script | 0 failed/dropped; P95 4.75 ms (local development baseline only) |

## 6. Gate Verdict & Remaining Pending Items

- **Development Gate: Passed** — E2E, security re-review and development checks completed; defects fixed and re-tested.
- **Pending (non-blocking for L3 development, blocking for Production):**
  - Real Redis and RabbitMQ integration labs (`LINK-OPS` / staging).
  - Real SQL Server 2022 migration, backup/restore and production-like multi-host validation.
  - Staging HTTPS fixed-rate load/soak and Production rollback drill.
  - `LINK-OPS-001..011` remain Pending; Production Release not authorized.
- Next action: create local L2 Checkpoint commit and record hash in `L2_CHECKPOINT_REVIEW.md`; then create `feature/tara-link-l3` from the valid L2 checkpoint.
