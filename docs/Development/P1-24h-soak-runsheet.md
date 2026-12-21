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

## Pass criteria (pilot)

- No unbounded memory growth trend vs baseline after warmup
- 5xx rate within agreed pilot SLO
- No service crash / no watchdog restarts beyond planned recovery tests

## Sign-off

| QA | Date | Pass / Fail |
| --- | --- | --- |
| | | |