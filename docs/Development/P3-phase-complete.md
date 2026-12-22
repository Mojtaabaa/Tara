# Phase 3 — SRS complete (evidence index)

Phase 3 acceptance items from `02_SRS.md` are covered at **MVP** (P0) or **documented integration stub** (P1) as noted below.

| ID | Evidence |
| --- | --- |
| P3-01 | `Run-P3GatewaySmoke.ps1`, `Run-P3GatewayJwtSmoke.ps1`; gateway auth middleware; `RevokedJwtIds`; enabled-tenant gate on proxy |
| P3-02 | Optional `Tara:Oidc` in Management API (`AddOpenIdConnect` when `Enabled`); dev JWT login remains default for sandbox |
| P3-03 | `GatewayRateLimitMiddleware` — route/tenant/user/IP; **429** + `Retry-After`; `GatewayConcurrencyMiddleware` + `MaxConcurrent` / `MaxQueueDepth` |
| P3-04 | Redis minute limiter + fail-closed; concurrency queue shed (**503**); per-tenant `TrafficRules` in `gateway.json` |
| P3-05 | `GatewayEdgeMiddleware`; `traceparent` forwarding in `TARA.Telemetry` |
| P3-06 | `DiscoveryController` + `DiscoveryDestinationAllowlist`; `ClusterValidation` allowlist overload |
| P3-07 | `integrations.Outbox`; publish → outbox events; `OutboxDispatcherHostedService`; `RabbitMqIntegrationBroker` stub when `Tara:Integrations:RabbitMq:Enabled` |
| P3-08 | `MiraIntegrationController` — allowlisted actions, approval issues outbox events |
| P3-09 | Console `gateway.vue`; tenant **TenantOperator** role + server-side list filters |
| P3-10 | `EwmaLeastLatency` policy + `EwmaLatencyRecordingMiddleware` |

## Recommended pilot gate (Phase 3 sign-off)

```powershell
.\scripts\Run-P1PilotGate.ps1 `
  -IncludeP3GatewaySmoke `
  -IncludeP3GatewayJwtSmoke
```

Apply DB migrations `P3_GatewayFoundation` and `P3_RevokedJwt` before API smoke that hits Management DB.

**Phase 4** complete — see `P4-phase-complete.md`. **Phase 5** — `P5-progress.md`.