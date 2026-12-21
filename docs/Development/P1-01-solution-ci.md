# P1-01 — Solution skeleton and CI

## Layout

| Path | Role |
|------|------|
| `src/DataPlane/TARA.Proxy.Host` | YARP data plane (empty routes until P1-02) |
| `src/ControlPlane/TARA.Management.API` | Management API host |
| `src/ControlPlane/TARA.{Domain,Application,Persistence}` | Control plane layers |
| `src/Shared/TARA.{Common,Contracts}` | Shared metadata and API route constants |
| `tests/TARA.UnitTests` | Unit tests |
| `poc/` | Phase 0 PoC (unchanged) |

## Local commands

```powershell
dotnet restore TARA.slnx --locked-mode
dotnet build TARA.slnx -c Release
dotnet test TARA.slnx -c Release
```

## CI

GitHub Actions workflow `.github/workflows/ci.yml`:

- `dotnet restore --locked-mode`, build Release, test
- `dotnet list package --vulnerable --include-transitive` (audit trail)
- Console: `npm ci` + `npm run build`

## API contract baseline

OpenAPI is exposed in Development at `/openapi/v1.json` on Management API. Export to `docs/API/` when endpoints are added in P1-15.