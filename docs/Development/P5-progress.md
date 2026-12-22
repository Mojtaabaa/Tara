# Phase 5 — progress

| ID | Status | Notes |
|----|--------|--------|
| P5-01 | TODO | Adaptive weight / least-latency bounds, cooldown, shadow mode, manual override |
| P5-02 | TODO | Resource-based routing; stale metric fallback |
| P5-03 | TODO | Anomaly detection replay harness |
| P5-04 | TODO | Capacity/weight suggestions API |
| P5-05 | TODO | AI RCA / MCP read-only assistant (off hot path) |
| P5-06 | TODO | Controlled remedial actions + kill switch |

## Next (ordered)

1. **P5-01** — extend `TARA.Balancing` with configurable adaptive weight adjustment on top of published destination weights (shadow flag first).
2. Wire Console ops view for override when P5-01 MVP is in place.