# Soak Test Report — TARA Link L1.1

> Date: 2026-12-27 (UTC)  
> Overall status: **24-hour soak PENDING / NOT EXECUTED**  
> Harness validation: **PASS (30 seconds only — explicitly not a 24h soak result)**

## 1. What Was Executed

A standalone soak harness was implemented and validated for a short bounded window:

- Script: `scripts/Run-TaraLinkL1Soak.ps1`
- It starts real built `TARA.Management.API.dll` + `TARA.Proxy.Host.dll` in an isolated temp sandbox, creates/verifies a short domain and link, publishes snapshot v1, then periodically records:
  - Link redirect probe (`GET /soak` with `Host: go.soak.test`, expecting `302` Location containing `course=soak`) and latency
  - Management API `/health/live`, `/health/ready`, authenticated `/publish/active` latency
  - Proxy `/health/live`, `/health/ready`, `/health/details` (`snapshotVersion`, `snapshotValid`)
  - Working set RSS for both actual processes
- Observations are appended as JSONL; final summary JSON is written.

Validation command (short harness validation only):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1Soak.ps1 -SkipBuild -Minutes 0.5 -SampleSeconds 10 -ApiPort 5396 -ProxyPort 5381
```

Actual artifact: `artifacts/TARA-Link-Soak/soak-summary-20261227-181341.json` (+ `soak-observations-20261227-181341.jsonl`, logs).

## 2. Harness Validation Result

| Metric | Value |
| --- | --- |
| Configured duration | 30 seconds (`validationOnly=true`) |
| Samples | 4 |
| Failed samples | 0 |
| Max redirect probe latency | 41.75 ms |
| Max Management API probe latency | 50.61 ms |
| Max Proxy process RSS | 104.5 MB |
| Max Management API process RSS | 137.8 MB |
| Snapshot version | 1 (valid) |
| Result | Passed (harness validation) |

All 4 samples had successful `302` redirect, HTTP `200` for API live/ready and Proxy live/ready, and valid snapshot. (An earlier 60-second harness check with 6 samples also had 0 failed samples; RSS collection was fixed to read the actual child process objects afterward.)

## 3. 24-Hour Soak — Pending

A 24-hour soak cannot be claimed from a 30-second validation. It must run in an approved staging/pilot environment with persistence beyond a short lab process lifetime.

Run command (defaults to 24 hours, sample every 60 s):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\Run-TaraLinkL1Soak.ps1 -SkipBuild -Hours 24 -SampleSeconds 60
```

Recommended production-like settings for the 24 h run:

- Real SQL Server (not InMemory), real DNS/TLS/VIP and one or more real Proxy Host services.
- Analytics ingestion enabled with queue/drop counters monitored; rate limiter per approved L1 config.
- Scheduled observations/checkpoints at T+0, +4, +8, +12, +16, +20, +24 h aligned with existing pilot soak procedures (`Record-SoakObservation.ps1`, `Start-PilotSoakWindow.ps1`).
- Pass criteria: 0 failed health/redirect samples, no 5xx/503 except planned, valid snapshot version throughout, no unbounded memory growth, analytics queue depth returns to low/zero with no unexpected drops, no unexpected errors in event/error logs.

The 24 h soak evidence must be attached to the release approval record before Production release sign-off.

## L1.2 Soak Harness Update (2026-12-27)

> Overall status remains: **24-hour soak PENDING / NOT EXECUTED** (this validation was only 15 seconds).

### Enhanced monitoring in `scripts/Run-TaraLinkL1Soak.ps1`

The harness now records per sample (JSONL) and summarizes:

- Memory RSS (proxy and Management API), start/end/growth; handles start/end/max; threads max; process CPU seconds; GC collections and thread-pool threads from Proxy `/metrics`; Kestrel active connections; health live/ready; redirect and management API probe latency; snapshot version/valid; analytics queue depth and events dropped.
- Explicitly marked not applicable in local InMemory mode: disk analytics database growth, cache growth gauge not exposed. A real 24 h staging run must use SQL Server + staging analytics DB growth monitoring and project-specific cache metrics.

### Latest short harness validation (actual)

Command: `scripts/Run-TaraLinkL1Soak.ps1 -SkipBuild -Minutes 0.25 -SampleSeconds 5 -ApiPort 5396 -ProxyPort 5381`

- Artifact: `artifacts/TARA-Link-Soak/soak-summary-20261227-205359.json` and `soak-observations-20261227-205359.jsonl`.
- Start UTC: `2026-12-27T17:23:59.4977073Z`; end UTC: `2026-12-27T17:24:15.4677178Z`; configured duration 15 s; actual wall ~15.97 s; `validationOnly=true`; samples 4; failed samples 0.
- Max redirect latency 90.42 ms; max Management API probe 69.08 ms; Proxy RSS 89.9 → 110.9 MB (growth 21 MB over cold start; not a leak conclusion); Proxy handles 509 → 532 (max 532); max threads 26; max CPU seconds 4.312; max GC collections 3; max thread-pool threads 10; analytics queue 0; events dropped 0; snapshot version 1 valid throughout.
- Result: Passed (harness validation only). **This is not a 24 h soak result.**

### Required 24 h execution (Pending)

```powershell
powershell -NoProfile -File .\scripts\Run-TaraLinkL1Soak.ps1 -SkipBuild -Hours 24 -SampleSeconds 60
```

Run in stable staging with real SQL/TLS/VIP/two nodes and analytics enabled as approved; use background process or Scheduled Task so the session does not depend on an interactive shell. Evidence must include actual start/end UTC, actual duration (>=24 h), sample count, failed samples, memory/handles/GC/thread-pool/queue/DB growth trends, watcher/snapshot version validity, and error/latency summary. Local InMemory validation does not satisfy 24 h Production evidence.
