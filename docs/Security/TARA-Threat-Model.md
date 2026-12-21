# TARA — Threat Model (P0-03)

| Field | Value |
|-------|--------|
| Backlog | P0-03 |
| Version | 0.1 |
| Status | Proposed for stakeholder sign-off |
| Method | STRIDE + trust boundaries (SAD §امنیت) |

## Scope

| In scope | Out of scope (phase / owner) |
|----------|------------------------------|
| Data Plane reverse proxy (YARP) | Volumetric DDoS (upstream/WAF, P4) |
| Control Plane Management API & Console | Customer IdP internals (A04) |
| Configuration snapshot lifecycle | Full pen-test report (pre-production) |
| Node ↔ Control Plane sync (design) | VITA / ARAS (A06) |

## Trust boundaries

```mermaid
flowchart TB
  Internet[Public clients]
  Edge[TARA Data Plane]
  Admin[Admin network / Console]
  CP[Control Plane API]
  SQL[(TARA_DB)]
  Backends[Private backends LMS/TMS/API]
  Integrations[RASA MIRA Redis RabbitMQ P3+]

  Internet --> Edge
  Edge --> Backends
  Admin --> CP
  CP --> SQL
  Edge -.->|snapshot poll only| CP
  CP -.-> Integrations
```

## Assets

- Routing/configuration snapshots (integrity, confidentiality of secret references)
- Admin credentials, API tokens, node identities
- TLS private keys (Windows certificate store, not SQL)
- Audit logs
- Telemetry (must not contain secrets or bodies)

## STRIDE summary

| Threat | Examples | Mitigation (phase) |
|--------|-----------|-------------------|
| **Spoofing** | Fake `Host` / `X-Forwarded-*` | Trusted proxy list; strip spoofed headers at edge (P1-10); mTLS node identity (P2) |
| **Tampering** | Unauthorized config publish | RBAC Admin/Viewer; optimistic concurrency; immutable versions (P1) |
| **Repudiation** | Deny admin change | Append-only audit with actor, traceId (P1) |
| **Information disclosure** | Secrets in logs/export | Redaction; no secrets in snapshots; restricted `/health/details` (P1) |
| **Denial of service** | Huge bodies, slowloris | Timeouts, header/body limits (P1-07); 503 fail-closed not panic-forward (ADR-05) |
| **Elevation** | Viewer mutates draft | Server-side RBAC on every write (P1-15) |

## Data Plane hot-path threats

| ID | Scenario | Risk | Control |
|----|----------|------|---------|
| DP-01 | SSRF via malicious destination URL | High | URL validation, DNS rebinding checks, private IP allowlist (SRS) |
| DP-02 | SQL/Redis on request path | High | Architecture: no EF/SQL/Redis in proxy pipeline (ADR-02, ADR-03) |
| DP-03 | Forward traffic to unhealthy backend | Medium | `HealthyAndUnknown` + custom Unknown policy (ADR-05, P1-06) |
| DP-04 | Open proxy to arbitrary internet | High | Destinations only from published config; no user-supplied upstream URL |

## Control Plane threats

| ID | Scenario | Risk | Control |
|----|----------|------|---------|
| CP-01 | Stale draft overwrite | Medium | ETag / If-Match → 412 |
| CP-02 | Invalid snapshot applied | High | Validate → publish; LKG on disk (ADR-04) |
| CP-03 | Console CSRF | Medium | CSRF tokens if cookie auth (A04 decision) |
| CP-04 | Leak snapshot via API | Medium | Strip secrets; Viewer cannot publish |

## Integrations (design-time, P3+)

| Integration | Failure mode | Policy |
|-------------|--------------|--------|
| RabbitMQ / RASA | Broker down | Must not block proxy (async outbox) |
| Redis quotas | Cache down | Explicit fail-open/closed per feature |
| MIRA | Over-privileged action | Allowlist + human approval only |

## Open items

| ID | Item | Owner |
|----|------|--------|
| TM-01 | Final IdP and console auth mode | Security (A04) |
| TM-02 | Destination allowlist CIDRs per environment | Architect |
| TM-03 | PRTG/metrics network ACL | DevOps |

## Traceability

- SRS security rules, NFR-06
- SAD §امنیت و مدل تهدید
- Test: security suite in P1-20; TC-P0-03 sign-off