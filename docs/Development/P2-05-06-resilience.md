# P2-05 / P2-06 — Circuit breaker and safe retry foundation

## P2-05 — Destination circuit breaker (proxy)

Per-destination consecutive upstream **5xx / forwarder errors** open a short cooldown circuit so load balancing skips that destination (in addition to YARP active/passive health).

| Setting | Default | Section |
|---------|---------|---------|
| `Enabled` | `true` | `Tara:CircuitBreaker` |
| `FailureThreshold` | `3` | consecutive failures |
| `CooldownSeconds` | `30` | open duration |

Implementation:

- `TaraDestinationCircuitRegistry` — in-memory state
- `TaraCircuitBreakerOutcomeMiddleware` — records outcome after each proxied request and refreshes YARP available destinations when a circuit opens or closes
- `TaraHealthyOnlyDestinationsPolicy` — excludes open circuits from eligible destinations

Acceptance (lab): point a cluster at a failing mock; after threshold, traffic avoids that destination; after cooldown + successful probe/request, destination is eligible again.

## Outlier detection (proxy)

Rolling per-destination window of outcomes (5xx / forwarder errors and optional average latency) can **eject** a destination from load balancing for a cooldown when error rate or latency exceeds configured limits (in addition to circuit breaker and YARP health).

| Setting | Default | Section |
|---------|---------|---------|
| `Enabled` | `true` | `Tara:OutlierDetection` |
| `WindowSize` | `10` | recent samples |
| `MinRequestCount` | `5` | minimum samples before ejection |
| `ErrorRateThreshold` | `0.5` | fraction of failures in window |
| `MaxAverageLatencyMs` | `0` | disabled; set &gt; 0 to eject on slow average |
| `EjectionSeconds` | `30` | exclusion duration |

Implementation: `TaraDestinationOutlierRegistry`, recorded in `TaraCircuitBreakerOutcomeMiddleware`; `TaraHealthyOnly` skips ejected destinations; heartbeat reports **`OutlierEjected`** in runtime health.

## P2-06 — Safe upstream retry

| Setting | Default | Section |
|---------|---------|---------|
| `Enabled` | `true` | `Tara:SafeRetry` |
| `MaxAttempts` | `2` | total tries including the first |

Guardrails:

- `TaraIdempotentRequestClassifier` — `GET`/`HEAD`/`OPTIONS`, or `Idempotency-Key`, or `X-Tara-Idempotent: true`
- `TaraNonIdempotentRetryGuardMiddleware` — sets `HttpContext.Items["Tara.RetryAllowed"]`
- `TaraSafeUpstreamRetryMiddleware` — retries only when allowed and the upstream status is **502 / 503 / 504**

## Destination probe reporting (health API)

On each heartbeat the proxy node agent attaches YARP destination health (`TaraYarpDestinationHealthCollector`), including **`CircuitOpen`** when the app circuit breaker is open for that destination. Management API persists rows in `ops.NodeDestinationHealth` and merges the latest reports into `GET /api/v1/environments/{envId}/health` for online nodes.

## Sandbox smoke

- `TARA.Proxy.Host` → `Tara:CircuitBreaker` and `Tara:SafeRetry` in `appsettings.Development.json`
- `scripts/Run-P2ResilienceSmoke.ps1` — circuit-open after `/p2/circuit/api/circuit-fail`, flaky GET succeeds via retry on `/p2/flaky/api/flaky`, outlier ejection (uses `TARA_CONFIG_OVERRIDE` to disable circuit for that phase)
- `scripts/Run-P2HaLabSmoke.ps1` — two proxy nodes (5081/5082), TC-P2-01 N-1 (see `P2-01-vip-ha-lab.md`)