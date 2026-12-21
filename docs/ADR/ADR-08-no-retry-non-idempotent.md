# ADR-08: No automatic retry for non-idempotent requests

## Status

Accepted (P0-03) — enforcement P2

## Context

Unsafe retries on POST can duplicate side effects upstream.

## Decision

TARA does not automatically replay non-idempotent methods on upstream failure. Safe retry budgets only for idempotent methods with explicit policy (P2).

## Consequences

Circuit breaker and retry policies must inspect HTTP method and idempotency headers.

## References

SRS P2-06, product security rules