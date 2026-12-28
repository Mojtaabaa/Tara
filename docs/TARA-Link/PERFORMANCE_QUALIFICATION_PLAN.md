# Performance Qualification Plan - TARA Link 1.0.0-rc.1

> Date: 2026-12-28 | Status: **Plan Only; No Staging/Production Load Executed**. Local RC baseline results are in `FINAL_PERFORMANCE_ASSESSMENT.md` and do not substitute Staging qualification.

## 1. Objectives & Guardrails

- Qualify Staging capacity/SLOs under controlled open-loop/admitted load using an **independent Load Generator host** separate from Proxy/Management API/SQL/destination hosts.
- Do not touch Production or external customer systems; use synthetic Staging short domain/links/destinations and approved maintenance windows.
- Do not claim capacity from local loopback runs; isolate load generator capacity from server capacity (measure generator CPU/sockets/queue and server metrics separately).
- No runtime/IIS/Kestrel/SQL tuning without measured evidence and owner-approved change (versioned/config change log).
- Known RC.1 QR/test flakiness unrelated to load; record test environment/commit/package hash for every run.

## 2. Environment & Instrumentation Record (Per Run)

Record: package version/commit/archive hash; Proxy/API host specs (CPU/RAM/OS/NIC), Node count, SQL/Redis/RabbitMQ topology, TLS mode, analytics enabled, scenario/profile, timestamp, duration, load generator host/spec, worker/background activity status, feature flags.
Collect per phase: Offered RPS, Scheduled, Completed, Achieved RPS, Dropped, Failed/Error rate, P50/P95/P99/Max latency, CPU/RAM/GC/ThreadPool/connections per host, Kestrel/HTTP metrics, analytics queue depth/dropped/drain, SQL latency/CPU/connections, Redis latency (if used), broker depth (if used), network bytes/errors, logs/error samples, snapshots/LKG state.
Generator must record its own CPU/memory/socket errors and max in-flight; run separate generator-capacity baseline (load generator against lightweight mock endpoint) to prove generator not bottleneck.

## 3. Profiles & Scenarios

| Profile | Description | Load Points | Notes |
| --- | --- | --- | --- |
| P-01 Ordinary Redirect (analytics off) | Single synthetic link through Edge/VIP -> Proxy A/B -> destination; HTTP/HTTPS Staging | 100, 500, 1000, 2000 RPS; 5000 only with explicit capacity/safety approval | Primary capacity gate; start single node, then 2 nodes |
| P-02 Redirect without Analytics | Explicit analytics disabled/off vs P-01 | 100/500/1000/2000 | Confirm hot path independence |
| P-03 Redirect with Analytics | Analytics enabled; ingestion/queue/rollup behavior | 100/500/1000 (+2000 if capacity approved) | Watch queue growth/drops/drain; no unbounded memory |
| P-04 Smart Routing | Rule-matched/algorithm routing (priority/first-match) | 100/500/1000/2000 | Verify same rules published; compare overhead vs P-01 |
| P-05 Round Robin | RoundRobin algorithm, 2+ destinations | 100/500/1000 | Document per-node counter limitation; 2-node distribution check |
| P-06 Weighted Routing | WeightedRandom/WeightedRoundRobin | 100/500/1000 | Weights honored; per-node state noted |
| P-07 A/B Routing / Experiments | Running experiment weighted variants (+ conversions if in scope) | 100/500/1000 | Stable assignment per visitor; analytics honesty |
| P-08 Health-Based Routing | Healthy/Degraded/Unhealthy/failover/503 | 100/500/1000 | Fail-closed behavior; health policy stability |
| P-09 Password-Protected Link | Password verify + redirect (with/without Redis) | 50/100/200 (approved) | Brute-force/rate-limit boundaries; SQL/Redis failure behavior |
| P-10 Single-Use Link | Atomic single-use consumption | 50/100/200 | Exactly-once consumption under concurrent load; SQL-backed |
| P-11 Limited-Use Link | Limited-use count concurrent | 50/100/200 | No overrun; DB contention/deadlock monitoring |
| P-12 Concurrent Control Plane Activity | Publish/update/rollback/policy/quota updates while redirect load runs | P-01/03 at 500/1000 RPS with publish during load | Redirects continue; snapshot propagation/latency; no errors |

Optional/conditional: QR generation/export API load, webhook/notification throughput/backlog, API consumer/management API load labels; treat separately from redirect hot path.

## 4. Test Procedure / Acceptance Steps

1. Verify Staging package integrity/health/monitoring; warm up 30-60s; run each load point steady 5-15 min (formal soak separate 24h); cool-down; record JSON/CSV results/evidence.
2. Ramp/stair-step 100 -> 500 -> 1000 -> 2000; run each profile independently and record SLO metrics; repeat 2-node profile for HA/load distribution.
3. Use open-loop/constant-arrival rate per `PROPOSED_SLO.md`; scheduler must not silently drop without reporting offered/completed/dropped. Report both scheduled/achieved and error/drop rates.
4. If generator becomes saturated/drops scheduled iterations, label run invalid/limited and rerun on adequate generator; do not attribute generator bottleneck to server.
5. Investigate 2000 RPS degradation: measure CPU/GC/ThreadPool/connections/Kestrel queuing/analytics queue/SQL/network on each host; if saturation, record threshold/capacity and require owner SLO/capacity decision; no unmeasured tuning.
6. 5000 RPS only after owner approves capacity/safety; otherwise mark Not Executed/Pending.
7. Soak 24h at approved target RPS (e.g., 1000 RPS or lower initial) with analytics on/off and periodic control-plane updates; monitor memory/GC/handles/queues/DB growth/error logs; acceptance = stable SLO/no unbounded growth/no leak.
8. Destructive/load tests must stop on stop-conditions (error budget exceeded, data corruption, host resource exhaustion, Production risk); rollback/stop and record.

## 5. Acceptance / Exit Criteria

- Proposed initial SLO (owner to confirm in `PROPOSED_SLO.md`): Ordinary Redirect 1000 RPS per node; P95 <=50ms, P99 <=100ms; unexpected error rate <0.1%; 24h soak.
- All required profiles P-01..P-12 measured on Staging or explicitly deferred/approved (not silently omitted); results recorded with hardware/topology/version.
- No unbounded memory/queue growth, no connection leak, no critical errors; service failure tests demonstrate hot-path resilience per `STAGING_VALIDATION_PLAN.md`.
- 2000 RPS degradation root-cause evidence & owner threshold decision documented.
- Final SLO/capacity sign-off recorded in `OPERATIONAL_ACCEPTANCE_CHECKLIST.md` + Owner approval; local RC numbers replaced by Staging evidence.

## 6. Pending

Staging environment/independent load generator/HTTPS topology/owner SLO approval. No Staging/Production load has been executed by this freeze mission.
