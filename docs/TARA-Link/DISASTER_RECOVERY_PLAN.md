# Disaster Recovery Plan - TARA Link RC

> Draft operational plan; **not drilled/validated in Staging** (`LINK-OPS-006`, `LINK-OPS-010` Pending). Local LocalDB/HA lab is not a DR drill.

## 1. Assets / Recovery Targets (to be confirmed by Owner)

- SQL Server 2022 database (`TARA_DB` / configured): Link/management data, audit, outbox, L4 tables. RPO/RTO to be approved by owner (not defined here).
- Snapshot/LKG files for Proxy/Node Agent LKG directory; published immutable snapshot versions + manifest/checksums.
- IIS/Management API/Proxy/Gateway/Node Agent binaries + Console dist + config/secrets (secret store not in DB/package).
- RabbitMQ queues/outbox pending events (if enabled) and Redis cache/rate state (cache/fail-closed sensitive link Redis state as L2 design).
- Monitoring/PRTG and alert routing.

## 2. Backup Strategy (To Implement/Validate in Staging)

- SQL: scheduled full/differential/log backups per DBA policy; backup files off-host/encrypted; retention approved; periodic restore verification.
- LKG/snapshots: back up version folder + active pointer/manifest; snapshot content immutable and checksum verified.
- Config/binaries: versioned deployment artifacts + package manifest checksums; secrets backed by secret store backup/rotation procedure (never plaintext in backup artifacts).
- RabbitMQ/Redis: broker durability/queue config or outbox replay from SQL if broker data lost (outbox rows remain until SentUtc; expired published cannot be replayed from outbox if already sent; operational procedure/limits to be defined).
- Report content files/rows stored in DB; backup covers; cleanup policy Pending.

## 3. Recovery Procedures (Outline)

1. **Declare incident/owner contact**: freeze changes, identify scope (DB, Control Plane, Proxy, broker, Redis, secrets).
2. **SQL restore**: restore latest verified backup to clean/new DB (or point-in-time per policy), verify integrity/migrations history, run pending model check/smoke; DNS/config switch.
3. **Control Plane recovery**: deploy RC binaries/config from package manifest, point connection string to restored DB, start with L4 flags off, verify health/auth/outbox/worker behavior; enable flags per approval.
4. **Proxy/Data Plane recovery**: restore LKG/snapshot folder from backup or republish snapshot from Management API; verify checksum/LKG active pointer; restart Proxy/Node Agent; verify redirects continue and fail-closed 503 behavior.
5. **Broker/Redis recovery**: if RabbitMQ unavailable, outbox events defer/retry per existing dispatcher; verify no loss/corruption and replay/DLQ; Redis loss: L2 sensitive links fail-closed behavior remains, prepare failover/approval.
6. **Secret recovery**: restore/rotate keys via secret store; webhook key ring uses key id/previous keys so stored ciphertext decrypts; rotate API consumers/revoke compromised keys; verify no secrets leaked in logs/backups.
7. **Verification**: smoke L1-L4 critical flows, HA lab-style publish/rollback? (staging), dashboard/health, audit logs, data counts/invariants, duplicate delivery check, worker lease cleanup (expired claims/burn leases).

## 4. Failure-Specific Expected Behavior (from code/local tests)

| Failure | Expected behavior | Evidence/Status |
| --- | --- | --- |
| Control Plane outage | Proxies serve from loaded snapshot/LKG; Node Agent retries | HA lab pass (local) |
| Proxy restart | Loads LKG/current snapshot, catches up latest | HA lab pass (local) |
| Corrupt/invalid snapshot | Rejected; LKG retained | HA lab pass (local) |
| SQL DB outage | Management API endpoints fail; ordinary redirects unaffected; workers retry loops log/fail; claims expire/reclaim when DB returns | Code review; DB outage/chaos not executed (Pending Staging) |
| RabbitMQ outage | Outbox dispatcher defers/retries; redirects unaffected | Broker stub local; real outage Pending |
| Redis outage | Existing L2 sensitive links fail closed; cache unavailable; ordinary links hot path unaffected | Fail-closed tests; real Redis outage Pending |
| RASA/webhook receiver outage | Notification retries/dead-letter; webhook retry/circuit/DLQ/replay; redirects unaffected | Unit tests; real outage lab Pending |
| Worker process crash | Claim lease expires/reclaim; stale result fenced; other process/lab continues | RC SQL/unit + 2-process lab (local) |
| Secret key change | Key ring previous key decrypts existing; rotation/re-encryption procedure needed | Key-ring test; secret manager drill Pending |

## 5. Pending Validation

Backup/restore drill on real SQL Server 2022 (`LINK-OPS-006`), DR/rollback drill (`LINK-OPS-010`), broker/Redis outage/recovery, staging multi-host failover, RPO/RTO owner approval. Local tests do not satisfy operational DR.
