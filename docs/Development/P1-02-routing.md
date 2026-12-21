# P1-02 — Proxy routing (Host and Path)

## Acceptance (TC-P1-02)

- Matching **Host** route forwards to the configured cluster.
- Matching **Path** route (with optional prefix transform) forwards to the correct cluster.
- Unmatched requests return **404**.

## Configuration

Development defaults in `src/DataPlane/TARA.Proxy.Host/appsettings.Development.json`:

| Route ID | Match | Cluster | Backend (dev) |
|----------|-------|---------|----------------|
| `host-api-a` | Host `api-a.local` | `cluster-api-a` | `127.0.0.1:5101` |
| `path-service-b` | Path `/service-b/{**catch-all}` + remove prefix | `cluster-api-b` | `127.0.0.1:5102` |

Production `appsettings.json` keeps empty `Routes` / `Clusters` until control-plane snapshot publish (P1-13).

## Verification

```powershell
.\scripts\Run-P1RoutingSmoke.ps1
dotnet test tests\TARA.Proxy.IntegrationTests -c Release
```

Integration test project holds a **Skip** placeholder (same pattern as PoC); acceptance evidence is the smoke script output.