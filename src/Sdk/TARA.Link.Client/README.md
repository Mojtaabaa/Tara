# TARA.Link.Client

Typed .NET 10 client SDK for TARA Link Management API (`/api/v1`).

- `AddTaraLinkClient(options => { options.BaseAddress = new Uri("https://tara.example"); ... })`
- Supports API Consumer key (`X-Tara-Api-Key`) or Bearer token provider; secrets are only sent in headers and never logged.
- Typed methods for links, domains, QR, analytics/export, campaigns/UTM/conversions, webhooks/deliveries, developer info.
- `ProblemDetails` mapped to `TaraLinkApiException` (`StatusCode`, `Code`, `TraceId`, `Errors`).
- Retries only safe GET reads and idempotent writes (when `Idempotency-Key` is supplied); writes without idempotency never retry automatically.

Local package build: `dotnet pack src/Sdk/TARA.Link.Client/TARA.Link.Client.csproj -c Release -o artifacts/sdk` (not published to any registry).
