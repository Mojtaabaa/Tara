# P2-02 — Node registration, heartbeat, snapshot pull, and ACK

## Scope delivered

- EF persistence: `ops.ProxyNodes`, `ops.NodeConfigurationStates`
- Management API:
  - `GET/POST /api/v1/environments/{envId}/nodes` (Viewer list / Admin register)
  - `POST /api/v1/auth/node-login` (dev API key → JWT with role `Node`)
  - `GET /api/v1/nodes/{nodeId}/snapshot` (ETag / `304`)
  - `POST /api/v1/nodes/{nodeId}/heartbeat`
  - `PUT /api/v1/nodes/{nodeId}/ack/{version}`
- Optional **`TARA.Node.Agent`** hosted service on `TARA.Proxy.Host` (`Tara:Node:Enabled`)
- **P2-04 (partial):** `/health/ready` returns unhealthy while the proxy drains on shutdown (`ShutdownTimeout` still 30s)

## Development defaults

| Item | Value |
|------|--------|
| Environment | `11111111-1111-1111-1111-111111111101` |
| Proxy node | `22222222-2222-2222-2222-222222222201` (`proxy-dev-1`) |
| Node API key | `dev-node-key-change-me` (sandbox `TARA.Management.API`) |

Enable the agent in `sandbox/TARA.Proxy.Host/appsettings.Development.json`:

```json
"Tara": {
  "Node": {
    "Enabled": true,
    ...
  }
}
```

## Manual smoke

1. Start Management API and publish a snapshot (console or `POST .../publish/snapshot` as Admin).
2. `POST /api/v1/auth/node-login` with node id + API key.
3. `GET /api/v1/nodes/{nodeId}/snapshot` with Bearer token → `200` + `ETag`; repeat with `If-None-Match` → `304`.
4. Enable `Tara:Node:Enabled` on the proxy, restart → LKG under sandbox `lkg/` updates and proxy reloads.

## Console

- Page: `src/TARA.Console/src/pages/nodes.vue` — list nodes, runtime health card, Admin register

## Not in this increment

- mTLS / `NodeMTLS` — MVP thumbprint auth + agent client cert (`P2-node-mtls.md`); JWT node-login still supported
- HA/VIP (P2-01) lab validation