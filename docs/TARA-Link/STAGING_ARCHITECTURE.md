# TARA Link Staging Architecture (Proposed) - 1.0.0-rc.1

> Date: 2026-12-28 | Baseline: RC.1 frozen at commit `7f393f1` | Status: **Designed / Ready for Owner Inputs; Not Deployed**.

## 1. Goals and Constraints

- Isolated Staging environment independent from Production and real customer data (synthetic/test tenants only; no Production DB/Redis/RabbitMQ/certificates/secrets).
- Windows Server 2022+ / IIS 10 hosting; .NET 10 Hosting Bundle; framework-dependent RC.1 binaries from frozen package; SQL Server 2022 Enterprise; Redis; RabbitMQ; existing JWT/OIDC/mTLS/Node Agent/RBAC/Audit; PRTG monitoring; RASA Sandbox if credentials/access available.
- Preserve Control Plane / Data Plane separation: Management API/workers/console/datastores in Control Plane; at least two independent Data Plane nodes (Proxy Host + Node Agent) resolve immutable snapshots from LKG/current without hot-path SQL/Redis/RabbitMQ dependency.
- All L4 flags remain **false** until controlled activation after baseline/health/migration/DNS/TLS/security checks; RASA/RabbitMQ real integration flags separately gated.
- No direct internet exposure of management endpoints/health details/metrics; short-link HTTPS endpoint isolated via VIP/reverse proxy/WAF if available.
- No real secret values in docs/config templates; only key names/secure-store lookup and provisioning method.

## 2. Logical Topology

```
                              [Owner/Admin Network / VPN / Bastion]
                                             |
                                  [IIS 10 Management VIP / HTTPS]
                                    | Management API (Control Plane) |
                                    | - TARA.Management.API + hosted  |
                                    |   workers (outbox, webhook,     |
                                    |   notification, scheduled       |
                                    |   report, automation, probe,    |
                                    |   rollup, retention, jobs)      |
                                    | - Console wwwroot (existing host|
                                    |   or dedicated site)            |
                                    +--------------+------------------+
                                                   |
             +-------------------------------------+--------------------------------------+
             |                                     |                                      |
     [SQL Server 2022 Enterprise]         [Redis (optional/feature)]           [RabbitMQ (if approved)]
       TARA_DB staging DB                   cache/rate-limit/sensitive-link      tara.events exchange/queues
       (local/Lab subnet)                   state (no hot-path mandatory)        outbox publish / analytics
             |
             | Node/Snapshot API (HTTPS/mTLS + node keys)
             |
     +-------+----------------------------------------------------------+
     |                                                                   |
 [Data Plane Node A: Windows Server 2022 + IIS 10/YARP]       [Data Plane Node B: same]
   - Proxy Host (HTTPS 443 / VIP backend)                        - Proxy Host
   - Node Agent (mTLS/node key heartbeat/snapshot sync)         - Node Agent
   - LKG/current snapshot folder (ACL, checksums)               - LKG/current snapshot folder
   - LinkResolver + routing engine in memory                    - LinkResolver + routing engine in memory
   - no mandatory SQL/Redis/RabbitMQ on redirect hot path        - same
                 \                                                      /
                  +------------------- VIP / L4 / Reverse Proxy -------+
                                       |
                            [Staging Short Domain DNS + TLS]
                                       |
                            [Test Clients / Load Generator Host]
                            (separate host for performance qualification)

 [Monitoring]: PRTG probes/URLs/metrics/log collectors + optional OpenTelemetry collector/log storage
 [RASA Sandbox]: external/approved endpoint only if credentials/contract available; otherwise Simulated test double only
 [Backup Storage]: isolated staging backup share/repository (SQL backups + LKG/config backups; encrypted/ACL)
 [Secret Store]: organization-approved vault/secret manager (values injected at deploy/runtime; never in repo/chat/docs)
```

## 3. Component Responsibilities / Placement

| Component | Host / Placement | Replicas (Staging Target) | Notes |
| --- | --- | --- | --- |
| Management API + background workers | Control Plane app server(s) behind IIS | 1 minimum; **2 recommended** for multi-node worker/quota validation (`LINK-OPS-007`/`LINK-L4-OPS-010`). Workers are embedded hosted services in Management API in RC.1 | HTTPS 443 internal/management; no public exposure; SQL/Redis/RabbitMQ endpoints reachable |
| TARA Console | Existing Console IIS site/host serving RC.1 `console` dist | 1+ behind management access/VPN | Static SPA; API base URL to Management API; no secrets in build |
| SQL Server 2022 Enterprise | Dedicated staging DB instance | HA optional per organization (Staging can single instance + backup) | Database `TARA_DB_Staging` (name owner-provided), dedicated service/login, backup path, TDE/encryption per policy |
| Redis | Staging Redis instance/HA if available | 1+ / managed HA if available | Required for `LINK-OPS-003` Redis validation; L2 sensitive-link fail-closed behavior must be validated; no Production sharing |
| RabbitMQ | Staging broker/vhost | 1+ / cluster if available | Required for `LINK-L4-OPS-002` real outbox publish/consume; disabled initially |
| Data Plane Node A/B | Two independent Windows Server 2022 hosts/VMs with IIS 10 + YARP/.NET 10 Hosting Bundle | **>=2 independent nodes** | Proxy Host + Node Agent; HTTPS listener; LKG directory local ACL; independent of Management API for serving loaded snapshots |
| VIP/Reverse Proxy/WAF | Network edge/load balancer | Organization standard | Terminates public TLS for staging short domain; forwards Host header; trusted proxy config aligned (`LINK-OPS-005`) |
| DNS | Staging DNS zone/subdomain | Organization DNS | Short domain + vip record + TXT verification; staging-only domain, no Production names |
| TLS Certificates | Staging cert store/issuer | Organization PKI/public staging cert | Short domain SAN, Management/Console TLS, Node mTLS if enabled; private keys in cert store/secret store |
| PRTG | Monitoring host | Existing PRTG | URL/health/metrics/process/DB/broker probes; alert recipients (non-secret config) |
| Load Generator | Dedicated independent host | 1 | Must be separate from Proxy/API hosts to separate generator/server capacity (`LINK-OPS-008`) |
| Log/Telemetry storage | Organization log platform / staging share | 1 | Central logs/metrics retention; no secrets/PII leaked |
| RASA Sandbox | External approved sandbox or staging internal endpoint | Optional | Contract/auth/credentials required; else `Simulated` test double only |

## 4. Network Zones / Firewall Matrix (Proposed; owner must confirm)

| Source | Destination | Port/Protocol | Purpose | Exposure |
| --- | --- | --- | --- | --- |
| Admin/VPN/Bastion | IIS Management/Console VIP | 443/TCP HTTPS | Admin UI/API login/OIDC | Restricted management networks |
| Public/test clients | Edge VIP/short-link TLS | 443/TCP HTTPS | Link redirects/clients | Public/staging approved only |
| Edge/VIP | Data Plane Node A/B | 443/TCP HTTPS (or HTTP internal only if TLS terminated at VIP; not both) | Short-link traffic | Internal from edge only |
| Management API | SQL Server 2022 | 1433/TCP | DB access | Restricted management subnet |
| Management API | Redis | 6379/TCP (TLS if available) | Cache/rate/sensitive-link ops | Restricted |
| Management API | RabbitMQ | 5672/TCP/AMQP(S) / management UI 15672 restricted | Outbox/analytics publish | Restricted |
| Data Plane Node/Node Agent | Management API | 443/TCP HTTPS | Snapshot/health/heartbeat/analytics ingestion | Restricted |
| Node Agent/Proxy | Local LKG directory | filesystem ACL | Snapshot read/LKG | Local service account only |
| Management API/Proxy | RASA endpoint | 443/TCP HTTPS (or approved internal) | Notifications | Only if RASA pilot approved |
| Webhook worker | Approved external/staging receiver | 443/TCP HTTPS | Webhook delivery | Egress allowlist only (no broad internet; metadata blocked by code) |
| Monitoring | Hosts/SQL/Redis/RabbitMQ/IIS endpoints | per PRTG sensor | Health/metrics | Monitoring network |
| Load generator | Edge VIP/Data Plane/Management | 443/TCP HTTPS | Performance qualification | Only during approved test windows |
| Hosts | Backup storage | 445/SMB or backup agent | Backup/restore | Restricted service account |

No direct public access to Management API `/metrics`, `/health/details`, diagnostics, Redis/RabbitMQ management, SQL, or LKG folders.

## 5. Deployment / Startup Order (Summary)

1. Infrastructure/network/OS/IIS/.NET 10 bundle/SQL/Redis/RabbitMQ/storage/DNS/TLS/secret store ready.
2. Backup/restore path verified; database backup preconditions verified.
3. Management API deployed with all Link/L4 flags **off**; migration applied via approved backup + idempotent script; health verified.
4. Console deployed pointed at Management API.
5. Data Plane Node Agent + Proxy Host deployed on Node A/B with flags off/redirect disabled; Node mTLS/node keys trusted; LKG folders ACL'd.
6. Redis/RabbitMQ configured (real modes disabled until validated); monitoring/PRTG active.
7. Secrets provisioned via secret manager; no config in Git.
8. Enable baseline Link/resolver with controlled smoke, then L3/L4 feature flags in approved sequence after validations; publish snapshots; verify both nodes.
9. Execute `STAGING_VALIDATION_PLAN.md`; only then consider operational acceptance/Production planning.

Detailed steps, checkpoints, stop/rollback conditions: `STAGING_DEPLOYMENT_RUNBOOK.md`.

## 6. Isolation / Security Controls

- Dedicated Staging domain, DB name, SQL login, Redis DB/instance, RabbitMQ vhost, certificates, service accounts, backup path, secret-store paths, monitoring group. Never point Staging at Production endpoints/credentials.
- No customer/real personal data; synthetic tenants/links/domains; test API consumers/webhooks only.
- All flags default off in Production template; Staging starts off; owner-approved enablement only.
- Retain existing architecture/security controls: JWT/OIDC/mTLS, RBAC, tenant isolation, fail-closed 503, snapshot/LKG/rollback, redaction, SSRF protections, AES-GCM webhook secret key ring, SHA-256 API consumer hashes, no raw secrets in logs/package/snapshots.
- Staging firewall blocks metadata service (169.254.169.254) and unintended egress; webhook/RASA private allowances require explicit owner/security approval + exact allowlists.
- Audit/activity/logs retained per organization policy; no secrets in evidence files; redact tokens/keys in screenshots.

## 7. Known Architecture Limitations Carried from RC.1

- Workers embedded in Management API process; two+ instances recommended for multi-node tests; no separate worker service introduced (no new architecture in freeze).
- Global API rate limiter is per-node in-memory; per-consumer/DB hard quotas serialized via SQL app locks; Redis distributed limiter requires separate ADR/implementation (not in RC.1).
- Real RASA/RabbitMQ/Redis/external webhooks/PRTG/GeoIP require explicit Staging validation; test doubles/stubs cannot be used as Staging evidence.
- QR PNG scaling Open Finding `RC1-TS-01` and test stability Open Findings `RC1-TS-02/03` apply to RC.1 until versioned rc.2 fix approved.
