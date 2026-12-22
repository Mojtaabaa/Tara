# P4-04 — Linux / Docker install path

Sandbox proxy and Management API run on **.NET 10** and bind HTTP ports documented in smoke scripts (`5081` proxy, `5116` API).

## Compose sketch (lab)

```yaml
services:
  tara-proxy:
    image: mcr.microsoft.com/dotnet/nightly/aspnet:10.0
    working_dir: /app
    volumes:
      - ./publish/proxy:/app
      - ./sandbox/TARA.Proxy.Host:/config
    environment:
      TARA_SANDBOX_ROOT: /config
    ports:
      - "5081:8080"
  tara-api:
    image: mcr.microsoft.com/dotnet/nightly/aspnet:10.0
    working_dir: /app
    volumes:
      - ./publish/api:/app
      - ./sandbox/TARA.Management.API:/config
    environment:
      TARA_SANDBOX_ROOT: /config
      ASPNETCORE_URLS: http://+:8080
    ports:
      - "5116:8080"
```

Publish folders via `dotnet publish` on `TARA.Proxy.Host` and `TARA.Management.API`. Site failover is environment-specific (VIP/runbook P2-01).

Verify: `.\scripts\Run-P4DockerLabSmoke.ps1` (CLI presence only in CI).