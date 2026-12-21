# Phase 2 — progress

| ID | Status | Notes |
|----|--------|--------|
| P2-02 | Done (MVP) | Node APIs, dev JWT, agent, ACK/ETag — see `P2-02-node-sync.md` |
| P2-04 | Partial | Proxy readiness drain on shutdown |
| P2-01 | Partial | Node registration (Admin API + Console `nodes.vue`); VIP/L4 lab TBD |
| Runtime health | Done (MVP) | `GET /environments/{envId}/health` — nodes + destination inventory |
| P2-05 | Done (MVP) | Per-destination circuit breaker + cooldown — see `P2-05-06-resilience.md` |
| P2-06 | Partial | Idempotency classifier + retry guard item; no upstream replay yet |

## Next backlog candidates

- P2-06 Bounded upstream retry wired to `Tara.RetryAllowed`
- Outlier detection (latency / 5xx rate)
- Proxy-reported destination probe status in health summary
- mTLS for node role (OpenAPI `NodeMTLS`)