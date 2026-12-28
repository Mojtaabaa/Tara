# L4 Test Report - TARA Link Enterprise Integration & Automation

> Date: 2026-12-28
> Branch/worktree: `feature/tara-link-l4` at `C:\Projects\Tara-link-l4` (base `99d6677`)
> Environment: local Windows host, .NET 10 SDK, in-memory Management DB harness for API/E2E, SQL LocalDB/in-memory for tests, real Chrome via Playwright for browser E2E, loopback HTTP webhook receiver. Redis/RabbitMQ/RASA/external network services were **not** available/running.
> Status vocabulary: results below are actual local command outcomes. Staging Validated: **No**. Production Ready: **No**.

## 1. Summary of Actual Results

| Check | Command | Actual Result |
| --- | --- | --- |
| Solution build | `dotnet build TARA.slnx -c Release -v minimal` | **Success: 0 errors**; warnings present (existing/analyzer + non-blocking nullable/unread warnings) |
| Unit/API/OpenAPI contract tests | `dotnet test tests\TARA.UnitTests\TARA.UnitTests.csproj -c Release --no-build -v minimal` | **Passed 208 / Failed 0 / Skipped 0** (includes 8 `LinkL4ApiTests`, 3 `LinkL4SdkTests`, OpenAPI contract/snapshot tests) |
| Proxy integration tests | `dotnet test tests\TARA.Proxy.IntegrationTests\TARA.Proxy.IntegrationTests.csproj -c Release -v minimal` | **Passed 33 / Failed 0 / Skipped 1** (existing live-smoke placeholder skip) |
| PoC integration tests | `dotnet test tests\TARA.Poc.IntegrationTests\TARA.Poc.IntegrationTests.csproj -c Release -v minimal` | **Passed 3 / Failed 0 / Skipped 2** (existing placeholders) |
| L4 browser E2E (standalone, final build) | `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Run-TaraLinkL1E2E.ps1 -SkipBuild -Spec e2e/link-l4.spec.ts` | **2 passed / 0 failed** (2.3m) |
| L3 regression E2E (standalone) | `... -SkipBuild -Spec e2e/link-l3.spec.ts` | **2 passed / 0 failed** (1.8m) |
| L1 regression E2E | `... -SkipBuild -Spec e2e/link-l1.spec.ts` | **3 passed / 0 failed** (see note) |
| L2 regression E2E | `... -SkipBuild -Spec e2e/link-l2.spec.ts` | **3 passed / 0 failed** (see note) |
| Console production build | `node node_modules/vite/bin/vite.js build` in `src/TARA.Console` | **Pass**; PWA precache **253 entries** |
| TypeScript SDK local build/test | `tsc -p tsconfig.json` + `node --test test/client.test.mjs` (local existing TS toolchain; no npm package install needed for SDK) | **tsc exit 0; 3 passed / 0 failed**; `dist/` ignored/not published |
| .NET SDK tests alone | filter `LinkL4SdkTests` | **3 passed / 0 failed** (part of 208 total) |
| OpenAPI export/snapshot | `scripts\Export-ManagementOpenApi.ps1` | **Wrote snapshot**; 199 total paths, 48 L4-related paths; unit contract/snapshot tests pass |
| Vulnerability scan | `dotnet list TARA.slnx package --vulnerable --include-transitive` | **Clean** (no vulnerable packages reported for any project) |
| Migration check | `dotnet ef migrations has-pending-model-changes ...` | **No changes since last migration** (`20261228062624_L4_Enterprise`) |

## 2. New L4 Automated Tests

`tests/TARA.UnitTests/Links/LinkL4ApiTests.cs` (8 tests, all passing):
- Enterprise policy inheritance/tightening, tenant override, blocked/allowed domains, quota enforcement, policy CRUD/ETag, concurrent API creates serialization.
- Applications/ownership/filtering/isolation; cross-tenant application access rejection.
- API consumer creation (one-time secret), scope enforcement, rotation immediate invalidation, revocation, IP allowlist, usage counters.
- Webhooks: HMAC verification, payload redaction, retry/backoff, dead-letter, SSRF block, pause/resume, secret rotation, stats.
- Campaigns/UTM/lifecycle transitions, conversion attribution (`last_click`/`first_click`), idempotency/external ID, late flag, analytics honesty (`Not Available`/null rate), anti-fraud hourly limit.
- Notification rules/dedup/cooldown, test double `Simulated`/`rasa-testdouble` (never `Sent`), worker status.
- Scheduled reports CRUD/CSV+XLSX downloads/authorization split/notifications; dashboard/usage/automation/viewer restrictions.

`tests/TARA.UnitTests/Links/LinkL4SdkTests.cs` (3 tests):
- .NET SDK auth header/correlation/idempotency/ETag/ProblemDetails mapping/no secret in exception.
- Retry only safe GET or idempotent writes; If-Match; bearer provider.
- DI registration without new packages.

`src/TARA.Console/e2e/link-l4.spec.ts` (2 real-browser tests):
- Admin flow: dashboard KPIs/quota table, policy create+edit, quotas, application + ownership + filtering, API consumer create/rotate + API key old 401/new 200 + usage dialog, webhook create with private-host allowlist + secret once + test delivery verified with independent HMAC recomputation + real outbox `tara.link.created` delivery verified + delivery history/detail, notification rule + worker history `Simulated`/`rasa-testdouble` and no `Sent`, campaign create/open/attach/honest `Not Available` before conversion, UTM builder preserving query, conversion record + duplicate external ID API 200 with single stored row + campaign conversion count 1 and rate regex, scheduled report create/run CSV download, developer docs event catalog, dashboard populated + automation run.
- Permissions/tenant/locale/responsive: viewer read-only and forbidden alerts; tenant API 403 on policies, tenant webhook list excludes admin subscription and UI forbidden/empty; admin EN/FA x light/dark RTL/LTR/theme assertions with screenshots; mobile 390px overflow checks; console/page/server/network diagnostics clean (filtered expected 4xx/docs noise per existing spec pattern).

## 3. E2E Execution Notes (Actual, Including One Combined-Run Failure)

- L1 and L2 specs were also re-run standalone on the final build: **L1 3 passed / 0 failed**, **L2 3 passed / 0 failed**. L3 and L4 standalone runs on the final build also passed 2/2 each.
- An initial **combined** run of all specs (`link-l1`, `link-l2`, `link-l3`, `link-l4` sharing one Management API in-memory DB) produced **8 passed / 1 failed / 1 did not run**: L1 3/3, L2 3/3, L4 2/2 passed; L3 admin test failed because earlier L1/L2 specs left 35 links with a destination named `Primary` in the shared DB and the L3 locator `health-row-Primary` became non-unique (`strict mode violation`). This is a test-isolation assumption in the existing L3 spec (it assumes only its seeded link exists), not an L3 product regression. Running L3 standalone on the final build passed **2/2** (and L4 standalone passed **2/2**). Regression suites are therefore reported by standalone spec runs; the shared-DB combined harness limitation is recorded here honestly.
- Artifacts/screenshots are written to ignored `artifacts/TARA-Link-E2E/` only; no secrets or user data in screenshots (test/dev data only). Generated `sandbox/TARA.Proxy.Host/lkg` artifacts were removed/not committed.
- Real external RASA/RabbitMQ/RabbitMQ broker/webhook endpoints were not tested in this environment; webhook E2E used a real local HTTP server on 127.0.0.1 with explicit private-host allowlist, and the notification delivery used the labelled test double.

## 4. Not Verified / Pending

- Staging HTTPS/TLS, real firewall/egress, public/private webhook receivers, real RASA endpoint/contract/credentials, real RabbitMQ broker publish/consume.
- Multi-node Management API concurrency (quota gates/worker claiming), SQL Server 2022 migration/backup/restore/DR, 24h soak/load, secret/key rotation drills, independent security review/pen test.
- Accessibility audit beyond responsive/visual checks; cross-browser beyond installed Chrome channel.
- No test was deleted or skipped to obtain the reported counts; existing placeholder skips in Proxy/PoC remain unchanged.
