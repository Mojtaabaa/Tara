# TARA Console Performance Budget

- Date: 2027-01-01
- Status of measured build: current production build in `src/TARA.Console/dist` (2027-01-01).

## Build-size budgets (measured)

Budgets apply to production build output measured in bytes. `PASS` means measured on the current build; runtime budgets are not verified yet.

| Budget item | Target / budget | Baseline | Current measured | Status |
| --- | ---: | ---: | ---: | --- |
| Initial shell gzip (`index.html.gz` + main CSS `.gz` + main JS `.gz`) | <= 350,000 bytes | 529,233 bytes | 281,255 bytes | PASS |
| Main CSS gzip | <= 100,000 bytes | 314,685 bytes | 69,739 bytes | PASS |
| Main JS gzip | <= 260,000 bytes | 213,190 bytes | 210,162 bytes | PASS |
| Main CSS raw | <= 600,000 bytes | 1,822,362 bytes | 489,317 bytes | PASS |
| Main JS raw | <= 700,000 bytes | 639,331 bytes | 630,829 bytes | PASS |
| `icons.css` | <= 100,000 bytes | 1,437,881 bytes | 78,056 bytes | PASS |
| PWA precache payload | <= 4,500 KiB | 19,086.34 KiB | 3,588.93 KiB | PASS |
| Guide image precache entries | 0 | 10 PNGs (~14.47 MB) | 0 | PASS |
| `TARA.Console` non-`.gz` total | <= 19,000,000 bytes | 19,858,758 bytes | 18,458,429 bytes | PASS |
| Analytics initial route chunk (shell before chart lazy load) | <= 60,000 bytes raw | 533,045 bytes | 11,316 bytes (apex 523,413 bytes lazy) | PASS |
| Unused `NavSearchBar`/Shepherd chunk | 0 bytes emitted | 55,914 bytes | 0 bytes | PASS |

Notes:

- The analytics route still downloads the 523,413-byte (136,367 gzip) `vue3-apexcharts` component when rendering charts, but the route shell can render before that chunk loads and other routes do not pay its parse cost.
- `assets/*.js` total currently 2,032,299 bytes across 113 files; `assets/*.css` total 590,606 bytes across 34 files. Route/lazy chunk splitting is intentional.

## Runtime budgets (targets, NOT VERIFIED)

These are release targets to validate in an approved non-Production environment with real services; no runtime measurement was performed in this task.

| Metric | Target (75th percentile mobile / desktop as applicable) | Status |
| --- | --- | --- |
| LCP (Console dashboard/login, warm and cold) | <= 2.5 s | NOT VERIFIED |
| INP | <= 200 ms | NOT VERIFIED |
| CLS | <= 0.1 | NOT VERIFIED |
| API p95 (dashboard summary/health/list on local network) | <= 400 ms | NOT VERIFIED |
| API error rate under normal navigation | <= 0.5% | NOT VERIFIED |
| SQL logical reads per dashboard/list request | Establish baseline; no regression | NOT VERIFIED |
| Duplicate in-flight GETs for identical URL/query/token | 0 (client dedupe active) | NOT VERIFIED (code present, live verification pending) |
| Hidden-tab polling requests | 0 | NOT VERIFIED (code changes applied, live verification pending) |

## Enforcement guidance

- Build-size regressions beyond a budget should be investigated before release; update this file with measured evidence if an intentional trade-off is accepted.
- Runtime budgets must be filled only with real measurements (including environment, date, tool, and sample size); otherwise leave `NOT VERIFIED`.
- Do not raise a budget silently to hide a regression.
