# Performance Test Report

- Date: 2027-01-01
- Branch: `feature/tara-link-release-candidate` (working tree uncommitted), HEAD `362bc0a`
- Environment: Windows, Node `v24.18.0`, npm `11.16.0`, .NET SDK `10.0.202`

## Executed tests and build verification

| Command | Workdir | Result | Notes |
| --- | --- | --- | --- |
| `npm.cmd run typecheck` | `src/TARA.Console` | PASS | `vue-tsc --noEmit` completed with no errors |
| `npm.cmd run build` | `src/TARA.Console` | PASS (exit 0) | Vite 7.2.1 production build; 1m21s; 878 modules transformed; Workbox PWA output: 229 precache entries / 3,588.93 KiB |
| `dotnet test tests/TARA.UnitTests/TARA.UnitTests.csproj -c Release --no-build --nologo` | repo root | PASS 235/235 | Duration 52 s; includes new caching tests and backend caching changes; an earlier timing-sensitive loopback test failure did not recur |
| `dotnet test ... --filter "FullyQualifiedName~TARA.UnitTests.Caching"` | repo root | PASS 8/8 | Memory cache, stampede, tag/prefix, race, expiration and integration tests |
| `dotnet test ... --filter "Caching\|Routing\|Configuration\|Health\|LinkL2Infrastructure"` | repo root | PASS 48/48 | Targeted regression run for changed areas |
| `dotnet test ... --filter "ManagementApi\|Nodes\|LinkL2Infrastructure"` | repo root | PASS 21/21 | Targeted API/DI/controller regression run |
| `powershell -NoProfile -ExecutionPolicy Bypass -File deployment\Package\Build-TaraSiteUpdatePackage.ps1 -SkipConsoleBuild` | repo root | PASS (exit 0) | Release solution built; API/proxy published; staged existing final `dist`; created update package |

## Final package verification

- Package: `artifacts/TARA-Site-Update-v0.3.9.1-20270101-135858.zip`
- Version: `0.3.9.1`
- Size: 32,562,717 bytes
- SHA-256: `029a13afc90de2d6030172479cc4d9a9f96e415783e1ddc485a03f36bed4b9c1`
- ZIP entries: 752
- Console entries: 401 files, 19,279,188 bytes (matches `src/TARA.Console/dist` including compressed `.gz` assets)
- Console key files verified in package: `index-Df4arseK.js` 630,829 bytes; `index-DuMJKwFy.css` 489,317 bytes; `web.config` 4,347 bytes; `sw.js` 15,924 bytes.

## Build output snapshots

### Baseline (retained package `TARA-Site-Update-v0.3.9.1-20261231-152803.zip`)

- `assets/*.js`: 2,103,570 bytes across 125 files
- `assets/*.css`: 1,925,581 bytes across 41 files
- Main CSS: `index-5E8WNNaI.css` 1,822,362 bytes / 314,685 gzip
- Main JS: `index-CLAQqhV1.js` 639,331 bytes / 213,190 gzip
- Analytics route chunk: `analytics-CtfcphCd.js` 533,045 bytes / 139,233 gzip
- `TARA.Console` non-`.gz` total: 19,858,758 bytes across 293 files
- PWA precache: 258 entries / 19,086.34 KiB

### After final build

- `assets/*.js`: 2,032,299 bytes across 113 files
- `assets/*.css`: 590,606 bytes across 34 files
- Main CSS: `index-DuMJKwFy.css` 489,317 bytes / 69,739 gzip
- Main JS: `index-Df4arseK.js` 630,829 bytes / 210,162 gzip
- Analytics route chunk: `analytics-9VC7oy8n.js` 11,316 bytes; charting separately lazy-loaded as `vue3-apexcharts-DZRNlVcF.js` 523,413 bytes / 136,367 gzip
- `TARA.Console` non-`.gz` total: 18,458,429 bytes across 258 files
- PWA precache: 229 entries / 3,588.93 KiB
- `icons.css`: 78,056 bytes, 175 icon rules
- `guide/images/**` entries in `sw.js` precache: 0
- `NavSearchBar` chunk emitted: 0

## Tests NOT run / NOT VERIFIED

| Check | Status | Reason |
| --- | --- | --- |
| Playwright/E2E specs (e.g. `e2e/console-refinement.spec.ts`, `e2e/date-locale.spec.ts`) | NOT RUN | No running console/API environment in this session; not claimed as passing |
| Lighthouse/LCP/INP/CLS | NOT VERIFIED | Requires browser against running app/services |
| API p50/p95/p99 under load | NOT VERIFIED | Requires running Management API and approved load environment |
| SQL logical reads/query plans | NOT VERIFIED | Requires SQL Server with representative data |
| Production deployment smoke | NOT RUN | Deployment is out of scope without approval; package not applied to Production |
| Full solution test suite including integration tests | NOT RUN | Only `TARA.UnitTests` executed; unit suite result reported above |

## Notes

- The Vite compression plugin logs absolute-style paths for compressed files, but actual `.gz` files were verified on disk under `dist/assets/` and `dist/` root and included correctly in the package (`console_files=401` matching dist).
- No secrets were printed or written into reports.
