# ADR-P0-01: YARP/Kestrel vs IIS ARR (Phase 0 comparison)

## Status

Proposed — **YARP leg complete on dev**; **ARR leg deferred**

## Context

Acceptance TC-P0-01 requires a documented comparison of IIS ARR and Kestrel+YARP.

## Environment

| Item | Value |
|------|--------|
| Dev OS | Windows 10 (19045) |
| .NET | 10.0.202 |
| YARP | 2.3.0 |
| IIS ARR | Not installed on dev workstation |

## Decision

Proceed with **YARP as the production data plane** (ADR-01). Schedule ARR benchmark on **Windows Server 2022 + IIS 10 + ARR** for equivalent routes (host/path, RR, health).

## YARP PoC observations (to be updated after benchmark run)

- Host + path routing implemented in `poc/TARA.Poc.Proxy/appsettings.json`.
- Policies: `RoundRobin`, `LeastRequests`.
- Active health check path `/health`, interval 5s (PoC; production defaults per SRS).
- Windows Service hosting enabled via `UseWindowsService()`.

## ARR

Pending lab run. Expected comparison dimensions: setup complexity, config reload, WebSocket/streaming, health integration, operational fit on existing IIS backends.

## References

TC-P0-01, PRD P0 gate