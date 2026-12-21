# P1-10 — Forwarded headers

- **Ingress:** `UseTaraSpoofedForwardedHeaderSanitizer` strips client-supplied `X-Forwarded-*` / `Forwarded` before routing.
- **Upstream:** YARP request transform sets `X-Forwarded-For`, `X-Forwarded-Proto`, `X-Forwarded-Host` from the inbound Kestrel connection (trusted edge).
- **Behind L4/L7:** enable `UseForwardedHeaders()` with configured known proxies/networks in production sandbox settings.

Code: `TARA.Runtime.Configuration/TaraForwardedHeadersExtensions.cs`.