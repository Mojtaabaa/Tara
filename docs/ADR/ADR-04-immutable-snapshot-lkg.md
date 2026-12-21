# ADR-04: Immutable configuration snapshots and LKG

## Status

Accepted (P0-03)

## Context

Configuration must reload without process restart; failed apply must not take down traffic.

## Decision

Lifecycle: Draft → Validate → Publish → Distribute → Apply → Acknowledge. Published versions are immutable. Each node keeps Last Known Good on disk with checksum. Failed apply retains previous in-memory and on-disk config.

## Consequences

- Rollback publishes a **new** version number with prior content.
- Proxy readiness 503 if no valid LKG at startup (SRS).

## References

SRS draft/publish rules, SAD §جریان انتشار