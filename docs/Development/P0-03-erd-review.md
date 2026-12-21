# P0-03 — ERD and data model review

| Backlog | P0-03 |
|---------|--------|
| Reference | `docs/Markdown/04_Data_Model.md`, `docs/Contracts/erd.png` |
| Database | `TARA_DB` (SQL Server 2022) |

## Verdict

**Approved for Phase 1 migration design** with the clarifications below. No breaking change to package v0.1 logical model.

## Entity checklist

| Area | Tables / concepts | Phase | Review note |
|------|-------------------|-------|-------------|
| Scope | `Environments`, `Applications` | P1 | Root scope; restrict delete when active |
| Routing | `Routes`, `Clusters`, `Destinations` | P1 | Cross-environment FK prevention required |
| Health config | `HealthPolicies` | P1 | CHECK: timeout < interval |
| Versioning | `ConfigurationVersions`, `EnvironmentState` | P1 | Publish in single transaction |
| Nodes | `ProxyNodes`, `NodeConfigurationStates` | P1/P2 | ACK per node |
| Identity | ASP.NET Identity + roles | P1 | Admin / Viewer minimum |
| Audit | `AuditLogs` | P1 | Append-only; index `AtUtc` |
| Security refs | `Certificates` metadata only | P2 | Private key in cert store |
| Gateway | `Tenants`, `TrafficPolicies`, `SecurityPolicies` | P3 | Not in MVP schema migration v1 |
| Events | `Outbox`, incidents | P3 | Async integrations |

## State machines (confirmed)

**Destination (runtime, not persisted per request):** Unknown → Healthy | Unhealthy; Disabled / Draining override.

**Node configuration:** Pending → Applied \| Failed \| Superseded.

**Publish:** Draft → Validated → Published (rollback = new version).

## Implementation notes for P1-11

1. EF Core migrations with least-privilege SQL login (no sysadmin).
2. `RowVersion` on mutable config entities; snapshot `Hash` SHA-256 canonical JSON.
3. Do not store per-request rows in SQL (telemetry elsewhere, ADR-09).
4. Seed: default `HealthPolicies` values per SRS (10s / 2s / 3 / 2 / 30s grace).

## Open questions (non-blocking P0)

| ID | Question | Decision by |
|----|----------|-------------|
| DM-01 | Retention days for audit vs snapshots | Product + Security |
| DM-02 | External tenant key trust model | P3 gateway |

## Diagram

Canonical ERD: [erd.png](../Contracts/erd.png)