# P1-07 — Request limits and timeouts

Configured under `Tara:Limits` in sandbox (see `appsettings.Production.json`):

| Setting | Default | Purpose |
| --- | --- | --- |
| `MaxRequestBodyBytes` | 10 MB | Kestrel ingress body cap |
| `MaxRequestHeadersTotalBytes` | 32 KB | Header abuse protection |
| `RequestTimeoutSeconds` | 120 | `TaraDefault` policy on reverse proxy |
| `OutboundConnectTimeoutSeconds` | 10 | YARP → backend connect |

TLS termination at edge/LB is assumed for production HTTPS; Kestrel HTTPS certificate binding is environment-specific (document in deployment runbook).

Code: `TaraRequestLimitsExtensions.cs`.