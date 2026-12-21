# ADR-09: Aggregated telemetry; no per-request SQL

## Status

Accepted (P0-03)

## Context

Storing every proxied request in SQL does not scale and expands attack surface.

## Decision

Metrics and traces via OpenTelemetry with bounded cardinality. Aggregated storage for analytics (P4). No raw request bodies in logs.

## Consequences

P1-17 implements `/metrics` and correlation IDs; historical analytics in P4.

## References

Data model principles, NFR-09 (A09 storage TBD)