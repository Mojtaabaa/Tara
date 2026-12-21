# P1-15 — RBAC and audit (MVP)

| Role | Read (`Viewer` policy) | Write (`Admin` policy) |
|------|------------------------|-------------------------|
| **Viewer** | Yes | **403 Forbidden** |
| **Admin** | Yes | Yes |

## Development authentication

Sandbox: `sandbox/TARA.Management.API/appsettings.Development.json`

| User | Password | Role |
|------|----------|------|
| `admin@tara.local` | `Admin123!` | Admin |
| `viewer@tara.local` | `Viewer123!` | Viewer |

`POST /api/v1/auth/login` → JWT Bearer for console and API clients.

## Audit

Mutating HTTP methods under `/api/v1` append rows to `audit.AuditLogs` (actor, action, outcome, trace).

Unit test: `ManagementApiRbacTests.Viewer_cannot_create_cluster_returns_403`