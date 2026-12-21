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
- `TaraCircuitBreakerOutcomeMiddleware` — records outcome after each proxied request
- `TaraHealthyOnlyDestinationsPolicy` — excludes open circuits from eligible destinations

Acceptance (lab): point a cluster at a failing mock; after threshold, traffic avoids that destination; after cooldown + successful probe/request, destination is eligible again.

## P2-06 — Safe retry (foundation)

Automatic upstream retry is **not** enabled yet. ADR-08 guardrails are encoded in:

- `TaraIdempotentRequestClassifier` — `GET`/`HEAD`/`OPTIONS`, or `Idempotency-Key`, or `X-Tara-Idempotent: true`
- `TaraNonIdempotentRetryGuardMiddleware` — stores `HttpContext.Items["Tara.RetryAllowed"]` for future retry policy

Next increment: wire YARP/custom retry to respect `Tara.RetryAllowed` with a bounded budget.

## Sandbox

`TARA.Proxy.Host` → `Tara:CircuitBreaker` in `appsettings.Development.json`.