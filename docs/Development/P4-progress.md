# Phase 4 — progress

**Signed off:** see `P4-phase-complete.md` (commit after P4 extension on `main`).

| ID | Status | Notes |
|----|--------|--------|
| P4-01 | MVP+ | Canary merge + rollback API; auto-rollback watchdog (TC-CRIT-11) |
| P4-02 | MVP | Shadow mirroring middleware (`Tara:Mirroring`, no Authorization) |
| P4-03 | MVP+ | Tenant isolation, API version header, environment id guard |
| P4-04 | MVP | `P4-04-container.md`, `Run-P4DockerLabSmoke.ps1` |
| P4-05 | MVP+ | SLA summary + tenant usage; Console `analytics.vue` |
| P4-06 | MVP | `TaraResponseCacheMiddleware` (GET, no Authorization) |
| P4-07 | MVP | Forwarded-header sanitizer (existing); WAF/TLS = ops runbook |
| P4-08 | MVP+ | plan/validate; publish **approvals** table + consume header |
| P4-09 | MVP | `GET analytics/tenants/usage` + proxy `/ops/analytics/tenants` |

Console: **Releases** (`/releases`), **Analytics** (`/analytics`).

## Smokes

```powershell
.\scripts\Run-P4PublishValidateSmoke.ps1
.\scripts\Run-P4CanaryRollbackSmoke.ps1
.\scripts\Run-P4CanaryPublishSmoke.ps1
.\scripts\Run-P4DockerLabSmoke.ps1
.\scripts\Run-P4PublishApprovalSmoke.ps1
```

Migration: `P4_PublishApprovals` (after `P4_ReleasePolicies`).