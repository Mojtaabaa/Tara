# P1-03 — Cluster and Destination CRUD

## Acceptance (TC-P1-03)

- Multiple valid destinations per cluster.
- Cluster and destination ids unique within scope.
- Delete cluster fails with **409** when a route references the cluster id.

## API (MVP)

Base: `/api/v1/environments/{environmentId}/clusters`

| Method | Path | Description |
|--------|------|-------------|
| GET | `/` | List clusters |
| POST | `/` | Create cluster + destinations |
| GET | `/{clusterId}` | Get cluster |
| PUT | `/{clusterId}` | Replace destinations and policy |
| DELETE | `/{clusterId}` | Delete if no route reference |

Development seed environment id: `11111111-1111-1111-1111-111111111101` (see `DevelopmentSeed`).

List environments: `GET /api/v1/environments`

## Database

Schema `config` tables: `Environments`, `Clusters`, `Destinations`, `Routes`.

```powershell
dotnet ef database update --project src\ControlPlane\TARA.Persistence --startup-project src\ControlPlane\TARA.Management.API
```

Migrations apply automatically on Management API startup (all environments).