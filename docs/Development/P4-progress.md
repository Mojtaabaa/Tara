# Phase 4 — progress

| ID | Status | Notes |
|----|--------|--------|
| P4-01 | MVP | Canary merge at publish; `ReleasePolicies` API; rollback = weight 0 |
| P4-03 | MVP | `TaraTenantIsolationMiddleware` — route `RequiredTenant` metadata |
| P4-05 | MVP | Proxy `/ops/analytics/summary`; Management API proxy scrape |
| P4-08 | MVP+ | `POST publish/validate`, `POST publish/plan`; production approval gate |
| P4-02 | Backlog | Traffic mirroring |
| P4-04 | Backlog | Multi-site / Docker |
| P4-06 | Backlog | Response cache |
| P4-07 | Backlog | External WAF TLS |
| P4-09 | Backlog | Tenant usage export |

## Smokes

```powershell
.\scripts\Run-P4PublishValidateSmoke.ps1
.\scripts\Run-P4CanaryRollbackSmoke.ps1
```