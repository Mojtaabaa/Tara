# P1 — 24 hour soak run sheet (TC-P1-20 / NFR-07)

Record during a dedicated lab host running `TARA.Proxy` as a Windows Service with production-like traffic (k6 or NBomber).

## Environment

| Field | Value |
| --- | --- |
| Host OS | |
| Install root | e.g. `C:\Program Files\TARA` |
| Proxy URL | e.g. `http://host:5080` |
| Start (UTC) | |
| End (UTC) | |

## Monitoring

Sample every **15 minutes** (or export from `/metrics` / PRTG):

| Time (UTC) | RPS | 5xx rate | P95 ms | CPU % | Working set MB | Gen2 collections |
| --- | --- | --- | --- | --- | --- | --- |
| | | | | | | |

## Automated helpers (v0.3.8)

```powershell
cd C:\Projects\Tara
# هر ۴ ساعت (یا پس از deploy)
.\scripts\Run-SoakSpotCheck.ps1 -ConsoleUrl https://tara.viannacloud.ir -ApiBase https://tara.viannacloud.ir/api/v1
.\scripts\Record-SoakObservation.ps1 -ConsoleUrl https://tara.viannacloud.ir -Note "T+4h manual spot check"
```

خروجی soak در `artifacts\soak-observations.jsonl` — به باندل sign-off با `-SoakLogPath` ضمیمه کنید.

## Console spot checks (v0.3.8, optional each 4h)

On **TARA.Console** during soak (Admin + Viewer accounts):

| Check | Page | Expected |
| --- | --- | --- |
| Dashboard KPI colors | Home | Matches **effective** SLA for selected environment (Settings) |
| Go-live checklist | Home (Admin) | Production + publish + nodes green after deploy |
| Version compare | Configuration | Compare two versions loads diff summary |
| Per-env SLA + webhook | Settings | Server dispatch on; **Send test via API** succeeds |
| Production flag | Environment bar | Toggle production; publish approval flow on prod |
| Maintenance windows | Maintenance | Templates + list API OK |
| Viewer read-only | Clusters / Publish | No create/publish; 403 if forced via API |

## Pass criteria (pilot)

- No unbounded memory growth trend vs baseline after warmup
- 5xx rate within agreed pilot SLO
- No service crash / no watchdog restarts beyond planned recovery tests

## Sign-off

| QA | Date | Pass / Fail |
| --- | --- | --- |
| | | |