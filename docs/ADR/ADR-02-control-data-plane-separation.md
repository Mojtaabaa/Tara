# ADR-02: Control Plane / Data Plane separation

## Status

Accepted (P0-01)

## Context

Administrative operations (SQL, EF Core, publishing, audit) must not block or couple to request forwarding.

## Decision

- **Data Plane:** Kestrel + YARP; runtime configuration from immutable snapshots and local LKG; no EF/SQL on the hot path.
- **Control Plane:** Management API, persistence, console (Phase 1+).

PoC implements **Data Plane only** under `poc/TARA.Poc.Proxy` with static `appsettings` configuration.

## Consequences

Phase 1 introduces `IProxyConfigProvider` and snapshot distribution; PoC does not.

## References

SAD §تصمیم معماری، AGENTS.md