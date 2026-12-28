# Proposed Service Level Objectives (SLO) - TARA Link Staging/Production

> Date: 2026-12-28 | Status: **Proposal Only - Owner Approval Required Before Qualification**. Local RC measurements are reference only, not SLO evidence.

## 1. Proposed Initial SLO (For Owner Confirmation)

| Metric / Dimension | Proposed Target | Measurement Scope / Notes |
| --- | --- | --- |
| Ordinary Redirect throughput | **1000 RPS per Data Plane node** (Staging qualification; 2-node topology should distribute ~2000 RPS aggregate per approved design) | HTTPS through Staging edge/VIP -> Proxy Host -> destination; independent load generator; 5-15 min steady profiles; 2-node load distribution evidence |
| Ordinary Redirect latency | **P95 <= 50 ms**, **P99 <= 100 ms** | Measured at load generator for successful redirects, steady state; exclude network path outside approved Staging boundary documented |
| Unexpected error rate | **< 0.1%** | Unexpected 5xx/connection errors/dropped requests; expected 4xx policy responses (disabled/expired/password prompt) excluded if labeled; scheduled vs completed/dropped reported |
| Data Plane availability | **>= 99.9% (target)** redirect success with >=2 nodes; single node failure no full outage | HA/failure scenarios `STAGING_VALIDATION_PLAN.md R-01..R-08` |
| Soak duration | **24 hours** at approved target RPS (initial 1000 RPS or lower if owner selects) | No unbounded memory/GC/handle/queue/connection growth; stable latency/error within SLO; analytics queue bounded/no leak |
| Analytics pipeline | No unbounded queue growth; successful ingestion/drain within documented window; rollup/retention healthy | Measured alongside redirect analytics-on profile; bounded queue config |
| Management/API availability | Per organization target (proposed >=99.5% monthly for L4 APIs); latency/correctness per endpoint contract | Not hot-path; controls/workers; measured during functional/control-plane load |
| Recovery objectives | RPO/RTO to be approved by owner (DBA/Ops); proposed Staging qualification exercise measures actual restore/recovery times | `DISASTER_RECOVERY_PLAN.md`; no fixed number claimed until owner/DBA sets them |
| Password/single-use/limited-use latency | Proposed P95 <= 150 ms at 50-200 RPS per node (to be adjusted after Staging baseline) | Include SQL/Redis/DB roundtrips per L2 architecture; correctness/atomicity primary |
| Smart routing/A-B/health routing overhead | Proposed P95 <= 60 ms at 1000 RPS per node (routing profiles); compare P-01 baseline | Per-node RR/WRR state limitation noted; deterministic algorithms node-independent |

## 2. SLO Interpretation & Guardrails

- SLOs apply to Staging qualification first; Production SLOs require owner/operations agreement after Staging results, capacity planning, monitoring/alerting readiness.
- 2000 RPS is a stress/qualification step to identify saturation, not an assumed SLO; 5000 RPS requires explicit owner capacity/safety approval and dedicated environment (not Production).
- Error rate excludes intentionally tested negative-policy statuses only when categorized in load results; unexpected errors/dropped requests always counted. Dropped requests due to generator saturation invalidate capacity conclusion.
- Local RC baseline (single-host loopback, 4 CPU) at 1000 RPS showed P95 ~10.7 ms analytics-off and ~9.0 ms analytics-on; 2000 RPS achieved but P95 ~536 ms (saturation). These are **local references only** and not Staging/Production guarantees (`FINAL_PERFORMANCE_ASSESSMENT.md`).
- Redis/RabbitMQ/RASA/webhook/worker outages must not violate ordinary redirect SLO (hot path independent); sensitive links fail closed per L2 design (availability trade-off documented/owner-approved).
- Test flakiness `RC1-TS-01..03` affects test/CI confidence, not performance SLO; rc.2 fixes recommended.

## 3. Monitoring / Alerting Mapping (Proposed)

- PRTG/OpenTelemetry dashboards/alerts: redirect success/error latency P95/P99 (where available), 5xx rate, node health/heartbeat/LKG version/checksum, snapshot publish/rollback events, analytics queue depth/drops, worker claims/leases/backlog/DLQ, SQL/Redis/RabbitMQ health/latency, certificate expiry, disk/CPU/RAM.
- Alert thresholds proposal: P95 >50ms warning / >100ms critical over 5 min; unexpected error >0.1% over 5 min; node down/heartbeat lost; LKG invalid/checksum mismatch; queue/backlog growth beyond approved threshold; cert <30/14 days expiry; disk >80/90%.
- Owner must confirm thresholds/escalation/on-call and PRTG sensor ownership (`STAGING_INFRASTRUCTURE_REQUIREMENTS.md` item 21).

## 4. Owner Decisions Required

1. Confirm/modify throughput target (`1000 RPS per node`), latency P95/P99, error rate, soak duration/target, availability targets.
2. Confirm whether 5000 RPS qualification is in scope and safe environment/approval.
3. Confirm RPO/RTO and acceptable sensitive-link fail-closed availability trade-off during Redis/DB failure.
4. Confirm which profiles are required before Production readiness vs optional future; sign off final SLO after Staging evidence.
