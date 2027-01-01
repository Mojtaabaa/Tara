# TARA Console Performance Baseline

- Date: 2027-01-01
- Branch / commit: `feature/tara-link-release-candidate` / `362bc0a` (working tree includes uncommitted performance and UI/UX changes)
- Toolchain: Node `v24.18.0`, npm `11.16.0`, .NET SDK `10.0.202`, Vite `7.2.1`
- Scope: TARA web console production build (`src/TARA.Console`), PWA precache, and read-only backend audit.

## Measurement method

Production metrics are actual byte counts from the retained pre-performance UI/UX site update package and from `npm run build` output / `dist` files. All sizes below are bytes unless explicitly stated.

The baseline was preserved in:

- Package: `artifacts/TARA-Site-Update-v0.3.9.1-20261231-152803.zip`
- Package SHA-256: `56fe5f2186cda8a6edaa140c6d8009e0fade84dbd36539e170ccc8b32b5ead11`

The package-verified baseline is used for before/after deltas because its file scope (`TARA.Console` non-`.gz` files) can be measured identically against the new `dist` output. An earlier audit note also recorded `19,334,559` bytes as total asset bytes; its file-inclusion scope was not preserved, so it is retained here as historical context only and is not used for the delta calculation.

## Frontend baseline (before performance changes)

| Metric | Baseline |
| --- | ---: |
| `src/plugins/iconify/icons.css` | 1,437,881 bytes (full Remix icon set) |
| Main CSS (`assets/index-5E8WNNaI.css`) | 1,822,362 bytes |
| Main CSS gzip | 314,685 bytes |
| Main JS (`assets/index-CLAQqhV1.js`) | 639,331 bytes |
| Main JS gzip | 213,190 bytes |
| `index.html` gzip | 1,358 bytes |
| Core initial shell gzip (`index.html` + main CSS + main JS `.gz`) | 529,233 bytes |
| Analytics route chunk (`assets/analytics-CtfcphCd.js`) | 533,045 bytes (charting included in route chunk) |
| Analytics route chunk gzip | 139,233 bytes |
| `assets/*.js` total | 2,103,570 bytes (125 files) |
| `assets/*.css` total | 1,925,581 bytes (41 files) |
| `TARA.Console` non-`.gz` total | 19,858,758 bytes (293 files) |
| PWA precache | 258 entries / 19,086.34 KiB |
| Guide image PNG payload (`guide/images/*.png`) | 14,463,100 bytes across 10 PNGs (14.47 MB) |
| Unused/indirect layout chunk `NavSearchBar-*.js` | 55,914 bytes |

Additional audit baseline from static source scan:

- `$api` references: 281
- `setInterval` usages: 6
- `watch` usages: 117
- `deep: true` watchers: 6
- `Promise.all` usages: 18
- `Promise.allSettled` usages: 0
- IntersectionObserver / Page Visibility API usages: 0 at scan time

## Backend baseline status

No SQL query-plan, session-logical-read, API p95, or production-load baseline was captured because the live workload/database environment was not part of this session. These metrics are recorded as `NOT VERIFIED` in reporting documents.

The backend read-only audit found existing safe patterns in sampled hot paths:

- `EnvironmentsController.ListAsync` uses `AsNoTracking()` and a projected DTO.
- `ConsoleLogsController` uses `AsNoTracking()` for error/activity log queries and clamps page size.
- `EnvironmentRuntimeHealthService` uses `AsNoTracking()` for node, environment-state, configuration-state, and destination-health reads.
- `LinkAnalyticsService` read paths use `AsNoTracking()` on sampled click-event, link, environment, and stats queries.

## Runtime baseline

| Metric | Baseline |
| --- | --- |
| Lighthouse / Core Web Vitals (LCP, INP, CLS) | NOT VERIFIED |
| API p50/p95/p99 latency | NOT VERIFIED |
| SQL logical reads / query duration | NOT VERIFIED |
| Memory / long-task profile | NOT VERIFIED |

These require a running Management API, SQL Server, and browser/load-test environment and must not be inferred from bundle sizes.
