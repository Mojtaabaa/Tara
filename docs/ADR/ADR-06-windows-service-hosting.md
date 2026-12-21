# ADR-06: Data Plane as Windows Service (Kestrel)

## Status

Accepted (P0-01, feasibility spike)

## Context

Production target is Windows Server 2022+ with the proxy running independently of IIS.

## Decision

Host the TARA Data Plane with `Microsoft.Extensions.Hosting.WindowsServices` on Kestrel. Management API and console may use IIS (Phase 1).

PoC proxy calls `UseWindowsService()` to validate packaging; local dev uses `dotnet run`.

## Consequences

Installer and service account hardening belong to P1-18; PoC documents manual `sc.exe` steps in `poc/README.md`.

## References

Assumption A01, SRS P1-18