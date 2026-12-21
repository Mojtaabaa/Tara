# Sandbox configuration layout

Runtime settings for production hosts live under repository/install **`sandbox/`**, not inside published binaries.

## Update procedure

1. Stop services (`TARA.Proxy`, Management API).
2. Replace application folders (binaries) with the new build.
3. **Do not** delete or overwrite `sandbox/`.
4. Start services and run smoke tests.

## Applications

| Folder | Service |
|--------|---------|
| `sandbox/TARA.Proxy.Host` | Data plane YARP |
| `sandbox/TARA.Management.API` | Control plane API |

Embedded `appsettings*.json` inside projects are minimal fallbacks for tooling only; hosts load authoritative settings from sandbox via `TARA.Common.Sandbox`.

See HTML guide: `src/TARA.Console/public/guide/tara-technical-guide.html`.