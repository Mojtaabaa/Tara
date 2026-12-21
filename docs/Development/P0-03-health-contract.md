# P0-03 — Health endpoint contract (normative for MVP)

| Backlog | P0-03 |
|---------|--------|
| Sources | `05_API_Contract.md`, SRS health rules, PoC ADR-P0-01-health-strict |

## TARA process endpoints (every host)

| Path | Audience | 200 | 503 | Body |
|------|----------|-----|-----|------|
| `/health/live` | Monitor | Process up | — | Minimal (no secrets) |
| `/health/ready` | Monitor / LB | Ready for traffic | Not ready | Minimal |
| `/health/startup` | Orchestrator | Init complete | Still starting | Minimal |
| `/health/details` | Authorized monitor only | JSON detail | Unhealthy deps | Service, instance, checks[] |
| `/metrics` | Authorized monitor | Prometheus-style | — | No PII |

**Proxy readiness (Data Plane):** 503 when no valid LKG snapshot or proxy cannot safely accept traffic (SRS). PoC uses static config; P1 enforces snapshot gate.

## Backend / destination probe (active health)

YARP active check uses **HTTP status only** on configured path (default probe path in PoC: `/health`; SRS suggests `/health/ready` for backends).

| Backend returns | YARP marks | Eligible traffic (TARA policy) |
|-----------------|------------|--------------------------------|
| 2xx | Healthy | Yes |
| 5xx / timeout | Unhealthy after threshold | No |
| Unknown (no probe yet) | Unknown | **No** in production policy (P1 custom `IAvailableDestinationsPolicy`) |

**Cluster exhaustion:** When no eligible destination remains → client receives **HTTP 503** (verified PoC with `HealthyAndUnknown`; not `HealthyOrPanic`).

## JSON shape (backends and `/health/details`)

Aligned with `05_API_Contract.md`:

```json
{
  "service": "LMS-API",
  "instanceId": "LMS-02",
  "status": "Healthy",
  "durationMs": 18,
  "checks": [
    { "name": "SqlServer", "status": "Healthy", "durationMs": 8 }
  ]
}
```

| Field | Rules |
|-------|--------|
| `status` | `Healthy` \| `Degraded` \| `Unhealthy` (UI/monitor); YARP active uses status **code** only |
| `checks[]` | Optional; critical vs non-critical labeled in `/health/details` only |
| Timestamps | UTC internally; UI may show local |

## Management API aggregate

`GET /environments/{envId}/health` — runtime cluster health for Console (Viewer+). Separate from YARP probe semantics.

## PoC vs MVP gaps

| Topic | PoC | MVP (P1-06) |
|-------|-----|-------------|
| Unknown destinations | YARP `HealthyAndUnknown` | Custom policy: exclude Unknown |
| Passive health | Not enabled | Passive + hysteresis |
| Readiness + snapshot | N/A | 503 if no LKG |

## Evidence

- PoC: `docs/Development/P0-01-benchmark.md`, `scripts/Run-P0Smoke.ps1`
- ADR: `docs/ADR/ADR-05-strict-health-503.md`