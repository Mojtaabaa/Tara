# P2 — Node mTLS (MVP)

OpenAPI security scheme **`NodeMTLS`** (mutual TLS). Production nodes should present a client certificate; Management API maps **thumbprint → nodeId** and issues the same authorization claims as JWT node-login.

## Management API

Section `Tara:NodeMtls`:

| Setting | Default | Meaning |
|---------|---------|---------|
| `Enabled` | `false` | Turn on client-certificate authentication for `/api/v1/nodes/*` |
| `AllowClientCertificateAuthentication` | `true` | Accept TLS client certs |
| `Bindings` | `[]` | Legacy/dev: `{ "NodeId": "...", "Thumbprint": "40-hex" }` in config |
| `UseDatabaseThumbprintBindings` | `true` | Prefer `ops.ProxyNodes.ClientCertificateThumbprint` (set via Console or API) |
| `DisableJwtNodeLogin` | `false` | Set `true` in production when all nodes use mTLS only |
| `RequireClientCertificate` | `false` | Kestrel `RequireCertificate` on HTTPS (nodes must present cert at TLS layer) |
| `AllowInvalidClientCertificateChain` | `false` | **Dev/smoke only** — accept self-signed client certs (e.g. `Run-P2NodeMtlsSmoke.ps1` via `TARA_CONFIG_OVERRIDE`) |

When `Enabled`, Kestrel HTTPS endpoints use `ClientCertificateMode.AllowCertificate`.

Middleware runs after JWT authentication: if the request is not already authenticated and presents a matching certificate, the node `ClaimsPrincipal` is created (role `Node`, claim `tara:node_id`).

**JWT node-login remains available** when mTLS is enabled (dual mode for migration/dev).

## Node agent (proxy)

Section `Tara:Node`:

| Setting | Meaning |
|---------|---------|
| `UseMutualTls` | `true` — skip `/api/v1/auth/node-login`; send client cert on HTTPS |
| `ClientCertificatePath` | `.pfx` path (optional password) |
| `ClientCertificateThumbprint` | cert from `LocalMachine\My` or `CurrentUser\My` |
| `DangerousSkipServerCertificateValidation` | **Dev only** — trust any server TLS cert |
| `ManagementApiBaseUri` | Must be **https://** when using mTLS |

## Dev certificate script

```powershell
.\scripts\New-TaraNodeDevCertificate.ps1 -NodeId 22222222-2222-2222-2222-222222222201
```

Writes `node-{nodeId}.pfx`, companion `node-{nodeId}.meta.json` (thumbprint path), removes prior dev certs with the same friendly name, and prints a sandbox binding snippet. Prefer **meta.json** thumbprint in automation (do not pick an older cert from the user store by friendly name).

Enable HTTPS listener (e.g. Kestrel profile `api-node-mtls-smoke` → `https://127.0.0.1:5117`) and point agent `ManagementApiBaseUri` there with `UseMutualTls: true`.

## Console / API (production binding)

1. Register node under **Nodes** in the console.
2. Install client certificate on the proxy host; copy SHA-1 thumbprint (40 hex).
3. **Nodes → mTLS** or:

```http
PUT /api/v1/environments/{envId}/nodes/{nodeId}/client-certificate
{ "thumbprint": "ABCD..." }
```

Clear binding: `{ "thumbprint": null }`.

## Smoke

```powershell
.\scripts\Run-P2NodeMtlsSmoke.ps1
```

Pilot gate: `Run-P1PilotGate.ps1 -IncludeP2MtlsSmoke`

PowerShell: format GUIDs with `$nodeId.ToString('D')` — avoid `$($nodeId:D)` (parsed as scope, not format).

## Private keys

Store client PFX and server TLS keys in **Windows certificate store** or restricted filesystem — not in SQL (see data model).