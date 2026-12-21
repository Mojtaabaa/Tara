# ADR-03: SQL Server only on Control Plane

## Status

Accepted (P0-03)

## Context

Persistence must not add latency or failure modes to request forwarding.

## Decision

All EF Core / `TARA_DB` access stays in Control Plane. Data Plane loads configuration via snapshots and local LKG only.

## Consequences

- NFR-01 test: SQL outage must not affect in-flight proxy traffic after LKG applied.
- Node polls Management API (P1); no direct SQL from proxy.

## References

SAD ADR-03, AGENTS.md