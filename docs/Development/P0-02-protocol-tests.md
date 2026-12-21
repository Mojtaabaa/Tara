# P0-02 — Protocol and sample load tests

| Field | Value |
|-------|--------|
| Backlog ID | P0-02 |
| Test cases | TC-P0-02 |
| Suite | `tests/TARA.Poc.IntegrationTests` |

## Run

```powershell
dotnet test C:\Projects\Tara\tests\TARA.Poc.IntegrationTests -c Release
```

## Covered scenarios

| Test class | Scenario |
|------------|----------|
| `MockBackendHealthTests` | `/health`, large stream (~16 MiB) |
| `MockBackendWebSocketTests` | WebSocket echo |
| `YarpProxyRoutingTests` | Path route, host header route |
| `YarpProxyHealthTests` | HTTP 503 when unhealthy + `HealthyAndUnknown` |

## Not yet automated

- HTTP/2 explicit negotiation matrix
- Proxy WebSocket pass-through (requires YARP route config for `/ws`)
- PRTG / soak — later phases

## Live smoke (YARP on Kestrel)

```powershell
C:\Projects\Tara\scripts\Run-P0Smoke.ps1
```

## Results log

| Date (UTC) | `dotnet test` | Smoke script | Notes |
|------------|---------------|--------------|-------|
| 2025-12-21 | 4 passed, 2 skipped (proxy live) | manual | Mock health/stream/WebSocket automated |