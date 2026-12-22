# Phase 3 — progress

## Started (MVP foundation)

| ID | Status | Notes |
|----|--------|--------|
| P3-01 | In progress (MVP) | `TARA.Gateway` — API key + JWT + IP CIDR on YARP routes; revoke via DB + publish `gateway.json` |
| P3-03 | In progress (MVP) | In-memory per-route/IP/tenant minute limiter; 429 + `Retry-After` |
| P3-05 | In progress (MVP) | CORS + security headers on proxy pipeline |
| P3-07 | In progress (MVP) | `integrations.Outbox` + dispatcher host (logging broker stub; no proxy impact) |
| P3-09 | In progress (MVP) | Tenants + gateway policy Admin API; Console UI backlog |

## Schema

Migration `P3_GatewayFoundation`: `gateway.Tenants`, `SecurityPolicies`, `TrafficPolicies`, `ApiKeys`; `integrations.Outbox`.

## Publish

`SnapshotPublishService` writes `sandbox/.../lkg/gateway.json` via `GatewayLkgWriter`.

## APIs (Admin)

- `GET/POST/PATCH .../gateway/tenants`
- `GET/PUT .../gateway/security-policies`, `traffic-policies`
- `POST/DELETE .../gateway/api-keys` (plain key once; revoke clears from next publish)

## Smoke

```powershell
.\scripts\Run-P3GatewaySmoke.ps1
```

## Backlog (SRS remainder)

| ID | Remaining |
|----|-----------|
| P3-02 | OAuth/OIDC |
| P3-04 | Redis distributed limits |
| P3-06 | Service discovery agent |
| P3-08 | MIRA integration |
| P3-10 | Least latency EWMA |
| P3-09 | Console gateway panel + tenant server filters on all list APIs |
| P3-01 | Full JWT revoke list; production secret refs |
| P3-05 | W3C `traceparent` upstream propagation |
| P3-07 | RabbitMQ + RASA alerts |