# ADR-05: Strict availability — HTTP 503 when no eligible destination

## Status

Accepted (P0-03)

## Context

Product requires fail-closed behavior; YARP default `HealthyOrPanic` can forward to unhealthy backends.

## Decision

1. Set `AvailableDestinationsPolicy` to **`HealthyAndUnknown`** minimum (PoC verified).
2. Phase **P1-06**: custom policy excluding **Unknown** from eligible destinations (SRS).
3. Client response **503** when no destination is eligible; never silent bypass of health policy.

## Consequences

See `docs/ADR/ADR-P0-01-health-strict.md` for YARP version notes.

## References

SRS P1-06, PoC evidence P0-01/P0-02