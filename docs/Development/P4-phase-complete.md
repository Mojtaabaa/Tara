# Phase 4 — SRS complete (evidence index)

Phase 4 acceptance items from `02_SRS.md` are covered at **MVP** unless noted.

| ID | Evidence |
| --- | --- |
| P4-01 | `CanaryClusterMerger`, `ReleaseAdminService`, rollback API; `Run-P4CanaryRollbackSmoke.ps1`, `Run-P4CanaryPublishSmoke.ps1`; **TC-CRIT-11** `CanaryReleaseWatchdogHostedService` + `CanaryAutoRollbackEvaluatorTests` |
| P4-02 | `TaraShadowMirroringMiddleware` (`Tara:Mirroring`, no `Authorization` on mirror) |
| P4-03 | `TaraTenantIsolationMiddleware`, `TaraApiVersionRoutingMiddleware`, `TaraEnvironmentGuardMiddleware` |
| P4-04 | `P4-04-container.md`, `Run-P4DockerLabSmoke.ps1` |
| P4-05 | `TaraAnalyticsCollector`, proxy `/ops/analytics/*`, Management `AnalyticsController`, Console `analytics.vue` |
| P4-06 | `TaraResponseCacheMiddleware` — GET without `Authorization` |
| P4-07 | `TaraSpoofedForwardedHeaderSanitizer`; WAF/TLS lifecycle = ops runbook |
| P4-08 | `SnapshotPublishPlanner` validate/plan; `PublishApprovalService`; `Run-P4PublishApprovalSmoke.ps1`; production header `X-Tara-Approval-Id` |
| P4-09 | `GET .../analytics/tenants/usage` + proxy tenant ops endpoint |

## Recommended pilot gate

```powershell
.\scripts\Run-P1PilotGate.ps1 `
  -IncludeP3GatewaySmoke `
  -IncludeP3GatewayJwtSmoke `
  -IncludeP4Smoke
```

`IncludeP4Smoke` runs publish validate, canary rollback/publish, Docker lab, and publish approval smokes.

## Migrations

Apply on Management DB (sandbox API applies on startup in Development):

- `P4_ReleasePolicies`
- `P4_PublishApprovals`

## Auto canary rollback (ops)

Enable when proxy analytics URI is configured:

```json
"Tara": {
  "Analytics": { "ProxyBaseUri": "http://127.0.0.1:5081" },
  "Release": {
    "AutoRollback": {
      "Enabled": true,
      "IntervalSeconds": 30,
      "MinCanaryRequests": 20,
      "MaxCanaryErrorPercent": 30
    }
  }
}
```

Proxy exposes `/ops/analytics/canary` (traffic to destinations whose id starts with `canary-`).

Release policy **upsert/rollback** and canary auto-rollback call `ReleaseChangePublisher` when `Tara:Release:AutoRepublish` is true (default).

**Phase 5** complete — see `P5-phase-complete.md`.