# API Consumer Guide - TARA Link L4

> Status: Implemented, Automatically Tested, Locally Validated (E2E). Staging/Production not claimed.

## 1. What is an API Consumer?

An API consumer is a machine-to-machine credential scoped to an environment, optionally to a tenant/application, with explicit permission scopes, optional expiry, optional source-IP CIDRs, and lifecycle states (active, inactive, revoked). It uses the existing Management API permission policies and tenant/application model; no parallel identity store exists.

Key format: `tara_l4_<prefix>.<secret>` (returned once at creation/rotation). Only a SHA-256 hash of the secret is stored; prefix supports lookup. Comparison is constant-time.

## 2. Managing Consumers (UI + API)

UI: **Links -> API consumers** (`/links/api-consumers`), visible with `links.integrations.manage` and feature `apiConsumers`.

Base route: `/api/v1/environments/{environmentId}/link-api-consumers` (requires `links.integrations.manage` and `Tara:Link:Enterprise:ApiConsumersEnabled=true` + master `Enterprise:Enabled`).

| Operation | Method/Path | Notes |
| --- | --- | --- |
| List | `GET /link-api-consumers` | Environment/tenant scoped; secrets never returned |
| Get | `GET /link-api-consumers/{id}` | ETag-aware |
| Create | `POST /link-api-consumers` | Body: `name`, optional `scopes`, `tenantId`, `applicationId`, `allowedIpCidrs`, `expiresUtc`; response returns raw `secret` once |
| Update | `PUT /link-api-consumers/{id}` | `If-Match` required per ETag convention; update scopes, CIDRs, expiry, name, application |
| Rotate | `POST /link-api-consumers/{id}/rotate` | Optional new expiry; replaces key immediately; old key stops working immediately (no overlap window in L4) |
| Activate | `POST /link-api-consumers/{id}/activate` | Re-enables inactive consumer |
| Deactivate | `POST /link-api-consumers/{id}/deactivate` | Temporarily disables |
| Revoke | `POST /link-api-consumers/{id}/revoke` | Irreversible; cannot rotate/reactivate |
| Usage | `GET /link-api-consumers/{id}/usage` | Totals, 24h, recent hourly buckets, quota per minute |

Default scopes when omitted: `links.view`, `links.create`, `links.update`, `links.analytics.view`. Supported scopes use the existing Link permission names (e.g. `links.view`, `links.create`, `links.update`, `links.delete`, `links.analytics.view`, `links.analytics.export`, `links.domains.view`, `links.domains.manage`, `links.aliases.manage`, etc.). Only assign scopes the integration needs.

## 3. Calling the API

### 3.1 API key authentication

```http
GET /api/v1/environments/{environmentId}/links?page=1&pageSize=20 HTTP/1.1
Host: tara.example
X-Tara-Api-Key: tara_l4_ab12cd34.<secret>
Accept: application/json
```

- The middleware runs after JWT/OIDC authentication. An invalid, expired, deactivated, or revoked key returns `401`.
- If the consumer has an environment claim that differs from the route `environmentId`, the request is `403`.
- The consumer's scopes are the only permission claims granted; missing scope -> `403`.
- Optional `AllowedIpCidrs` are checked against the caller IP. Local/proxy header handling follows the existing trusted proxy configuration.
- API key requests count toward `X`/minute policy quota and `ApiRequestsPerMinute` usage; exceeding quota returns `429` with `Retry-After`. Quota rejections return `409`/`429` with a `ProblemDetails` `code` such as `quota_exceeded`/`quota_*`.

### 3.2 JWT/OIDC

Interactive users continue to use existing JWT/OIDC bearer tokens (`Authorization: Bearer <token>`). Scopes/RBAC map to existing permissions; tenant users are tenant-scoped.

## 4. Rotation, Expiry, Revocation, Audit

- **Rotation**: create new secret via rotate; update the secret manager; verify; discard old key. Old key is invalid immediately after rotation (401). Rotate on suspected exposure or on schedule.
- **Expiry**: set `expiresUtc` at create/update; expired keys are rejected (401).
- **Revocation**: irreversible; revoke when a consumer is decommissioned or compromised. Revoked consumers cannot be rotated/reactivated.
- **Audit/events**: lifecycle writes publish outbox events (`tara.link.api_consumer.created/updated/rotated/activated/deactivated/revoked`) and update usage counters. Event fan-out redacts secrets.
- **Secret handling**: never log or display the raw key after the one-time dialog. The UI shows a warning and a copyable field only at creation/rotation. Never store keys in source control, snapshots, browser bundles, or analytics.

## 5. Error Contract

Standard ProblemDetails (RFC 7807 style) with `traceId`; validation errors use `ValidationProblemDetails` with `errors`. Common status codes:
- `400` validation, `401` invalid/expired/revoked key or missing auth, `403` scope/environment/tenant/permission denial, `404` missing/inaccessible resource, `409` conflict/quota/policy, `412`/`428` ETag precondition failure/required, `429` rate/quota with `Retry-After`.

## 6. SDK Usage

Use the .NET or TypeScript SDK (see `SDK_DEVELOPER_GUIDE.md`). They support an API key provider or bearer token provider, idempotency keys, ETag headers, ProblemDetails mapping, and only retry safe (GET) or idempotent writes. Browser code must never embed API consumer secrets; use a server-side BFF/backend.

## 7. Operational / Security Caveats

- Rate limiter and quota serialization are process-local in L4; multi-node enforcement remains an operational backlog item.
- Usage counters are informational and may be affected by restarts/failures; they are not a billing-grade ledger.
- Storing/accessing API keys in a production secret manager and running rotation drills are Pending operational tasks.
