# Phase 2 — progress

| ID | Status | Notes |
|----|--------|--------|
| P2-02 | Done (MVP) | Node APIs, dev JWT, agent, ACK/ETag — see `P2-02-node-sync.md` |
| P2-04 | Partial | Proxy readiness drain on shutdown |
| P2-01 | Partial | Node registration (Admin API + Console `nodes.vue`); VIP/L4 lab TBD |
| Runtime health | Done (MVP) | `GET /environments/{envId}/health` — nodes + destination inventory |

## Next backlog candidates

- P2-05 Circuit breaker / health stabilization
- P2-06 Safe retry / outlier detection
- Proxy-reported destination probe status in health summary
- mTLS for node role (OpenAPI `NodeMTLS`)