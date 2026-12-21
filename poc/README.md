# P0-01 — YARP proof of concept

Minimal reverse proxy validation for TARA (not the production solution layout).

## Projects

| Project | Role | URL |
|---------|------|-----|
| `TARA.Poc.MockBackend` | Upstream API (run two instances) | `5101`, `5102` |
| `TARA.Poc.Proxy` | YARP reverse proxy | `http://127.0.0.1:5080` |

## Run locally

Terminal 1:

```powershell
cd C:\Projects\Tara\poc\TARA.Poc.MockBackend
dotnet run --launch-profile mock-1
```

Terminal 2:

```powershell
cd C:\Projects\Tara\poc\TARA.Poc.MockBackend
dotnet run --launch-profile mock-2
```

Terminal 3:

```powershell
cd C:\Projects\Tara\poc\TARA.Poc.Proxy
dotnet run
```

Add to `C:\Windows\System32\drivers\etc\hosts` (admin):

```text
127.0.0.1 api-a.local
```

## Smoke tests (TC-P0-01 / TC-P0-02)

**Host routing** — `api-a.local` → `mock-1`:

```powershell
curl.exe -H "Host: api-a.local" http://127.0.0.1:5080/api/ping
```

**Path routing** — `/service-b/...` → `mock-2`:

```powershell
curl.exe http://127.0.0.1:5080/service-b/api/ping
```

**Round Robin** — alternate `instanceId`:

```powershell
1..6 | ForEach-Object { (curl.exe -s http://127.0.0.1:5080/lb/rr/api/ping | ConvertFrom-Json).instanceId }
```

**All destinations unhealthy → 503**:

```powershell
# Stop mock-2 or set TARA_UNHEALTHY=true on both mocks, wait ~15s for active probes
curl.exe -s -o NUL -w "%{http_code}" http://127.0.0.1:5080/lb/rr/api/ping
```

**WebSocket** (manual or `websocat`): connect to proxy path if exposed; for PoC connect directly to mock `/ws`.

**Large stream**:

```powershell
curl.exe -s -o NUL -w "%{size_download}" http://127.0.0.1:5101/stream/large
```

## Windows Service (feasibility)

Publish and install (elevated):

```powershell
dotnet publish C:\Projects\Tara\poc\TARA.Poc.Proxy -c Release -o C:\Tara\PocProxy
sc.exe create TARA.Poc.Proxy binPath= "C:\Tara\PocProxy\TARA.Poc.Proxy.exe" start= demand
```

Uninstall: `sc.exe delete TARA.Poc.Proxy`

## IIS ARR comparison (TC-P0-01)

ARR leg is **deferred** on this Win10 dev machine (no IIS ARR). Record YARP/Kestrel results here; repeat ARR on Windows Server 2022 when lab is available. See `docs/ADR/ADR-P0-01-yarp-vs-arr.md`.