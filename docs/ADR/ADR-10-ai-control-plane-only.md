# ADR-10: AI / LLM only on Control Plane (Phase 5)

## Status

Accepted (P0-03)

## Context

AI-assisted features must not affect proxy latency or safety.

## Decision

No external LLM calls in Data Plane hot path. P5 assistant is read-only by default, auditable, human-approved actions only.

## Consequences

P5-05/P5-06 guardrails in SRS.

## References

AGENTS.md, SAD ADR-10