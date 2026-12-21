# ADR-07: Async integrations (RabbitMQ, RASA, outbox)

## Status

Accepted (P0-03) — implementation P3

## Context

Broker or integration latency must not block HTTP forwarding.

## Decision

Management events use outbox + message broker. Data Plane never awaits RASA/MIRA/RabbitMQ during client request processing.

## Consequences

P3-07 tests; deduplication and cooldown on alerts.

## References

SAD §RASA, SRS P3-07