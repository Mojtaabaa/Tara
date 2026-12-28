# Staging Infrastructure Requirements - TARA Link 1.0.0-rc.1

> Date: 2026-12-28 | Status: **Awaiting Owner Inputs; Not Provisioned / Not Deployed**.
> Do not send real secrets/passwords/private keys in chat, docs, tickets or repository. Provide only names, secure-store locations and provisioning mechanism; values are injected by authorized operators.

## 1. Required Owner Inputs (Fill Before Staging Deployment)

| # | Item | Owner Input Required (Value/Decision) | Status |
| --- | --- | --- | --- |
| 1 | Number of Staging servers | Management API hosts (1 min / 2 recommended), Console host (shared or dedicated), Data Plane nodes (>=2 independent), SQL/Redis/RabbitMQ servers, PRTG/monitoring, optional load generator/bastion | **Pending** |
| 2 | Server hostnames (FQDN) | All server FQDNs; staging short-link domain; management/console hostnames | **Pending** |
| 3 | CPU allocation | Per host vCPU/cores (recommend >=4 vCPU for Proxy/API, >=8 for load generator; final owner sizing) | **Pending** |
| 4 | RAM allocation | Per host memory (recommend >=8 GB Proxy/API, >=16 GB SQL, >=8 GB load generator; final owner sizing) | **Pending** |
| 5 | Disk allocation | OS/app/log/LKG/backup/temp disk sizes & paths per host; LKG retention; report/DB growth | **Pending** |
| 6 | IP addresses | Management/API/Console/SQL/Redis/RabbitMQ/Proxy A/B/VIP/monitoring/load generator static IPs & subnets | **Pending** |
| 7 | SQL Server Instance | SQL Server 2022 Enterprise instance FQDN/port, DB name, backup share/path, DBA contact, TLS/auth mode | **Pending** |
| 8 | Database Name | Staging DB name (e.g., `TARA_DB_Staging`, owner-confirmed); separate from Production | **Pending** |
| 9 | Redis Endpoint | Staging Redis host/port/TLS mode/DB index/topology (standalone or HA); credentials stored in secret manager only | **Pending** |
| 10 | RabbitMQ Endpoint | Staging AMQP host/port/vhost/exchange/queue policy/TLS; user secret-store reference only; management UI restricted | **Pending** |
| 11 | DNS Domain | Staging parent zone/subdomain, short-link domain(s), VIP record, TXT verification capability; TTL; DNS admin contact | **Pending** |
| 12 | TLS Certificate | Staging certificate source/SAN/issuer/expiry/renewal owner; PFX/path/password secret-store reference (no raw PFX/password in docs/chat) | **Pending** |
| 13 | IIS Site Configuration | Site names/bindings/ports/physical paths/app pools/host headers/ANCM settings for Management API, Console, Proxy Host (A/B) | **Pending** |
| 14 | IIS Application Pool Configuration | App pool identity/bitness/.NET CLR/start mode/idle timeout/recycling/32-bit disabled/load user profile per site | **Pending** |
| 15 | Service Accounts | AD/service/gMSA accounts for IIS app pools, SQL login, Redis/RabbitMQ auth, Node Agent/Proxy, backup, monitoring; least privilege; password/secret rotation owner | **Pending** |
| 16 | Firewall Rules | Exact allowed flows per matrix in `STAGING_ARCHITECTURE.md` (Management->SQL/Redis/RabbitMQ, Nodes->Management, Edge->Nodes, Admin/VPN->Console/API, Monitoring, Backup, Load generator window, no public admin/metrics) | **Pending** |
| 17 | Trusted Proxy Topology | Edge/VIP/forwarded header chain, hop count, trusted proxy IPs/networks, header names/standard; owner confirmation for `TRUSTED_PROXY_GUIDE` config | **Pending** |
| 18 | Secret Management Approach | Approved vault/secret store, path naming convention, service identity access/ACL, rotation owner, injection mechanism (`TARA_CONFIG_OVERRIDE`/env store) — **names/paths only, no secret values** | **Pending** |
| 19 | Backup Storage | Encrypted backup repository/share for SQL backups + LKG/config backups; retention, restore procedure, access owner; off-host copy | **Pending** |
| 20 | Log Storage | Central log/metrics/OTel destination, retention, access control; PRTG log/alert escalation | **Pending** |
| 21 | Monitoring Configuration | PRTG sensors/thresholds/alert recipients for IIS/API/Proxy health, SQL, Redis, RabbitMQ, workers/outbox/queue, cert expiry, disk, LKG/Node heartbeats; no secrets in alert text | **Pending** |

## 2. Minimum Software / Runtime Prerequisites

- Windows Server 2022+ on all Windows hosts; latest approved OS patches; time sync (NTP) configured for multi-node clock consistency.
- .NET 10 Hosting Bundle (ASP.NET Core Runtime + Hosting Bundle) installed on IIS hosts; verify `dotnet --info` runtime 10.x and ANCM.
- IIS 10 with required features (Static Content, WebSocket if applicable, URL Rewrite/ARR if reverse proxy role, Windows Authentication only if organization standard; client cert mapping if mTLS used).
- SQL Server 2022 Enterprise reachable; database account least privilege; backup/restore verified; TLS certificate trusted; LocalDB not used in Staging.
- Redis server/cluster with TLS if available; RabbitMQ broker/vhost/exchange/queues with TLS/policy; NTP/trace IDs.
- Node/management TLS certificates trusted by clients/hosts; Node mTLS certificates if enabled; private keys non-exportable/ACL per policy where possible.
- RC.1 package integrity verified (`scripts\Test-TaraLinkRcPackage.ps1`), archive SHA-256 `cafc31ba...`; deployment folder ACL restricted.
- Monitoring/PRTG reachable; log/backup shares reachable from service accounts; load generator host isolated from Proxy/API hosts.
- RASA Sandbox endpoint/contract/auth/credentials optional (owner decision); if unavailable, RASA remains Simulated test double and real integration Pending.

## 3. Secret-Only Provisioning Map (No Values Here)

| Configuration Key / Use | Secure Storage Location (Owner to Confirm) | Provisioning Method | Rotation Owner |
| --- | --- | --- | --- |
| `ConnectionStrings:TARA_DB` | Secret manager / DBA secure store | Injection into Production-like config via `TARA_CONFIG_OVERRIDE` or env secret store | DBA + Security |
| `Tara:Jwt:SigningKey` (and OIDC client secret if needed) | Secret manager | Runtime injection; never in Git/package | Security/Platform |
| `Tara:Link:Resolver:ApiKey`, `Tara:Link:Analytics:IngestApiKey`, Node keys | Secret manager | Deploy-time injection to Management API/Proxy/Node config | Platform/DevOps |
| `Tara:Link:Webhooks:SecretEncryptionKey` (+ `SecretEncryptionKeyId`/`SecretEncryptionPreviousKeys`) | Secret manager | Shared key ring config all Management API nodes; rotation per runbook | Security/Platform |
| `Tara:Integrations:RabbitMq:UserName/Password` | Secret manager | Injection when broker enabled | DevOps |
| `Tara:Integrations:Rasa:ApiKey` | Secret manager | Injection only if RASA pilot approved | Integration/Security |
| TLS certificate PFX/password, Node mTLS private keys | OS cert store / secret manager | Deployment automation/cert store import; no export in artifacts | Security/PKI |
| Service account passwords | AD/managed service account/secret store | gMSA/AD managed preferred; else secret store | IT/Platform |
| Test API consumer keys / webhook secrets | Generated by application; stored in test secret store only | Never in docs; test-only values | QA/Security |

## 4. Sizing / Capacity Notes (Guidance Only, Owner Confirms)

- Staging should at least match intended Production topology for 2 Data Plane nodes + 2 Management API hosts if multi-node worker/quota/HA validation is required; if only 1 API host is provisioned, `LINK-L4-OPS-010`/`LINK-OPS-007` multi-host scenarios remain Pending.
- Load generator must be on a separate host from Proxy/API to avoid local loopback CPU contention seen in RC local performance runs (2000 RPS saturation).
- SQL Server Staging disk should accommodate backups/log growth/analytics retention; backup share off-host.
- LKG directory: local disk on each Data Plane node, restricted ACL, separate from application binaries; backup copy to backup storage.
- PRTG polling should target read-only health/metrics endpoints from monitoring network; do not expose management metrics publicly.

## 5. Access / Information Required From Owner

1. Complete values/decisions in Section 1 table (hostnames/IPs/sizing/accounts/topology/secrets paths/monitoring/backups).
2. Named operational owners for `LINK-OPS-001..011` and `LINK-L4-OPS-001..013` acceptance evidence.
3. Approved maintenance windows for installation/migration/HA/load/soak/DR/rollback drills.
4. Approved source for Staging TLS/DNS/Service accounts/secret store; authorizations for any private-network RASA/webhook allowlist.
5. Confirmation no Production/customer data or Production secrets will be shared with Staging.
6. Approval to execute Staging deployment only after this checklist, runbook, and owner approval are complete.

**No secret values were requested or recorded in this document or chat.**
