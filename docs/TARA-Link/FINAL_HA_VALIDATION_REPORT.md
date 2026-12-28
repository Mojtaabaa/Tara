# Final HA and Resilience Validation - TARA Link RC (RC-11)

> Local lab only: two independent Proxy Host processes + Node Agent + Management API (SQL Server LocalDB) + real LKG files. This is **not** real multi-host Staging HA (`LINK-OPS-007` Pending).

## 1. Existing HA Lab Re-Executed in RC

Command: `powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Run-TaraLinkL1HaLab.ps1 -SkipBuild`
Actual result: **PASS (15/15 steps)**, evidence `artifacts/TARA-Link-HA/ha-summary.json` (ignored artifacts).

| Step | Result |
| --- | --- |
| Management API started on SQL LocalDB | PASS |
| Two proxy nodes registered | PASS |
| Two proxy processes live | PASS |
| Domain created/verified | PASS |
| Link created | PASS |
| Publish v1 propagated to both proxies | PASS |
| Update publish v2 propagated | PASS |
| Rollback to v1 propagated | PASS |
| Publish after rollback v3 propagated | PASS |
| Control Plane outage: proxies continue serving | PASS |
| Node restart from LKG without Control Plane | PASS |
| Control Plane restart: publish v4 propagated | PASS |
| Node failure: single node survives | PASS |
| Node restart catches up latest snapshot | PASS |
| Invalid snapshot rejected and LKG retained | PASS |

## 2. Additional RC Evidence

- RC distributed coordination tests/lab (`DISTRIBUTED_WORKERS_VALIDATION.md`, `DISTRIBUTED_QUOTAS_VALIDATION.md`): two independent Management API processes sharing SQL LocalDB; graceful/restart-ish via forced process stop/restart; outbox/webhook/notification processing exactly once under tested contention; hard quotas serialized across processes.
- Secret key ring rotation/restart test: stored webhook secret remains decryptable after key rotation with previous key ring; restart with same config safe.
- Existing L2 sensitive-link fail-closed tests and L3 failover/503 tests pass in full test suite (217 unit + 33 proxy).

## 3. Required Scenario Matrix (RC-11)

| Scenario | Evidence | Status |
| --- | --- | --- |
| Multiple Proxy Nodes | HA lab two proxy processes | Locally Validated |
| Multiple Management API Instances | RC two-process lab SQL LocalDB | Locally Validated (local processes, not multi-host) |
| Multiple Workers | RC two-process lab worker race checks | Locally Validated (local) |
| Snapshot Publish / Propagation | HA lab v1-v4 both proxies | Locally Validated |
| Link-Only Configuration Change | HA lab update publish/rollback | Locally Validated |
| Snapshot Rollback | HA lab rollback v1/v3 | Locally Validated |
| Control Plane Failure | HA lab outage + proxies continued serving | Locally Validated |
| Data Plane Restart | HA lab node restart from LKG | Locally Validated |
| Node Agent Restart | HA lab node restart/control-plane restart | Locally Validated |
| LKG Recovery | HA lab restart from LKG | Locally Validated |
| Corrupted Snapshot / Invalid Snapshot | HA lab invalid snapshot rejected, LKG retained | Locally Validated |
| Checksum Mismatch | Existing loader/checksum tests in 217/proxy suites; HA invalid snapshot check | Automatically Tested / Locally Validated |
| Outdated Snapshot | Existing version checks; HA catch-up after restart | Locally Validated |
| Management API Recovery | HA lab control-plane restart + RC lab restart | Locally Validated |
| Redis Failure | No local Redis; sensitive-link fail-closed Redis tests use stubs; real Redis outage lab | Pending/Blocked by environment |
| RabbitMQ Failure | No local RabbitMQ; stub broker only | Pending/Blocked by environment |
| Notification Service Failure | RASA disabled/test double; failure retry unit tests, no real RASA outage | Automatically Tested (test double); Pending real |
| Webhook Receiver Failure | Receiver 200 in lab; failure/retry/DLQ/circuit tests in unit API tests; no real network outage lab | Automatically Tested; external lab Pending |

## 4. Limitations / Pending

- Per-node L3 counters (RoundRobin/WeightedRandom/WeightedRoundRobin) state remains per-process memory limitation (documented L3 ADR; not changed).
- Sensitive links L2 fail-closed SQL semantics preserved; real Redis failure/recovery and multi-node rate limiting/cache behavior remain Pending Staging validation.
- Real HTTPS/TLS, DNS, trusted proxy, multi-host firewall/load, DR/backup-restore remain Pending `LINK-OPS-001..011`.
- Local loopback HTTP lab is functional evidence only; not Production capacity/HA guarantee.
