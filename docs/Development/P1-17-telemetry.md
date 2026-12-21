# P1-17 — Telemetry

## Scope

- `TARA.Telemetry`: OpenTelemetry metrics/traces, Prometheus `/metrics`, correlation ID middleware, YARP upstream header forwarding.
- Health check results published as `tara.health.checks` counter (bounded labels: `check`, `status`).
- Traces and HTTP enrichment omit query strings; `/metrics` excluded from tracing.

## Configuration (`Tara:Telemetry`)

| Key | Description |
| --- | --- |
| `EnableOtlpExporter` | Export metrics/traces to OTLP endpoint (optional, off by default). |
| `OtlpEndpoint` | Default `http://127.0.0.1:4317`. |

Proxy `/metrics` is anonymous for PRTG-style scraping on the data plane. Management API `/metrics` requires JWT with **Viewer** policy.

## Correlation

Request header `X-Correlation-Id` is honored when present; otherwise a new id is generated. The same value is returned on the response and forwarded to backends via YARP transforms.

## Verification

```powershell
dotnet test TARA.slnx -c Release --filter FullyQualifiedName~ProxyTelemetryTests
```