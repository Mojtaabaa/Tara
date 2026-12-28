# SDK and Developer Guide - TARA Link L4

> Status: .NET 10 SDK and TypeScript SDK Implemented; .NET Automatically Tested; TypeScript locally built and tested (3 tests); no package published. Staging/Production not claimed.

## 1. API Conventions

- Base: `/api/v1`; all L4 routes are environment-scoped: `/api/v1/environments/{environmentId}/...`.
- Auth: `Authorization: Bearer <JWT/OIDC token>` for users, `X-Tara-Api-Key: tara_l4_<prefix>.<secret>` for API consumers.
- Errors: ProblemDetails (title/detail/status/code/traceId) / ValidationProblemDetails (`errors` map).
- Concurrency: ETag from `GET`/create responses; send `If-Match` on updates/deletes (`412` mismatch, `428` missing where required).
- Idempotency: send `Idempotency-Key` on link create/conversion/retried writes.
- Rate/quota: `429` with `Retry-After` when rate limited; `409` with `code` (e.g. `quota_exceeded`, `invalid_campaign_transition`, `conversion_idempotency_conflict`) when business conflict/limit.
- Developer metadata: `GET /link-enterprise/info` returns API version, supported event types, webhook headers, signature algorithm/canonical, idempotency headers and SDK names. OpenAPI: `/openapi/v1.json`; snapshot `docs/API/management-openapi.v1.json`.
- Versioning: additive fields within `/api/v1`; breaking changes require new version/migration guide (ADR-LINK-08).

## 2. .NET SDK (`TARA.Link.Client`, net10.0)

Location: `src/Sdk/TARA.Link.Client/`; added to `TARA.slnx` and referenced by unit tests. No new external packages; uses existing `Microsoft.Extensions.DependencyInjection.Abstractions` for DI.

### Registration

```csharp
services.AddTaraLinkClient(options =>
{
    options.BaseAddress = new Uri("https://tara.example");
    options.ApiKeyProvider = _ => ValueTask.FromResult<string?>(secretFromSecretManager);
    // or options.BearerTokenProvider = _ => ValueTask.FromResult<string?>(jwt);
    options.DefaultCorrelationId = "order-service";
    options.MaxRetries = 1;
});
```

`TaraLinkClient` is registered as a singleton with an internal `HttpClient` and `TaraLinkClientOptions`; inject `TaraLinkClient` where needed.

### Calls

- Links: `GetLinksAsync`, `CreateLinkAsync(..., idempotencyKey)`, `GetLinkAsync`, `UpdateLinkAsync(..., ifMatch)`, `DeleteLinkAsync(..., ifMatch)`.
- Domains/QR/Analytics: `GetDomainsAsync`, `GenerateQrAsync`, `GetAnalyticsAsync`, `ExportAnalyticsAsync`.
- Campaigns/UTM/conversions: `GetCampaignsAsync`, `CreateCampaignAsync`, `ChangeCampaignStatusAsync`, `AttachCampaignLinksAsync`, `GetCampaignAnalyticsAsync`, `PreviewUtmAsync`, `RecordConversionAsync(..., idempotencyKey)`.
- Webhooks/developer: `GetWebhooksAsync`, `CreateWebhookAsync`, `RotateWebhookSecretAsync`, `GetWebhookDeliveriesAsync`, `RetryWebhookDeliveryAsync`, `GetDeveloperInfoAsync`.

### Retry and error safety

- Retries only GET requests and writes with an `Idempotency-Key` (bounded retries with backoff); non-idempotent writes never auto-retry.
- Non-2xx maps ProblemDetails into `TaraLinkApiException` (`StatusCode`, `Code`, `TraceId`, `Errors`); messages never include the API key or token.
- Sets `X-Correlation-Id` from options or per-request; passes `Idempotency-Key`, `If-Match`; handles binary downloads (QR/export).
- Local packaging only: `dotnet pack src/Sdk/TARA.Link.Client/TARA.Link.Client.csproj -c Release -o artifacts/sdk` (not published; `artifacts/` ignored).

## 3. TypeScript SDK (`tara-link-js`, server-side only)

Location: `sdk/tara-link-js/` (`package.json`, `tsconfig.json`, `src/index.ts`, `test/client.test.mjs`, README; `dist/` and `node_modules/` ignored). No npm dependencies; uses global `fetch`, `crypto.randomUUID`, AbortController. Local build uses TypeScript compiler available in the existing console toolchain (`tsc -p tsconfig.json`), then `node --test test/client.test.mjs` (3/3 passing locally).

**Security warning**: never bundle API consumer secrets or `apiKeyProvider` into browser code. Use this SDK only in Node.js/BFF/server-side code; browser apps must call a backend that holds credentials.

### Usage

```ts
import { TaraLinkClient, TaraLinkApiError } from 'tara-link-js'

const client = new TaraLinkClient({
  baseUrl: 'https://tara.example',
  apiKeyProvider: async () => process.env.TARA_LINK_API_KEY!, // secret manager / env
  timeoutMs: 30_000,
  maxRetries: 1,
})

const page = await client.getLinks(environmentId, 1, 20)
const created = await client.createLink(environmentId, body, 'create-slug-1')
const conversion = await client.recordConversion(environmentId, request, 'conv-1')
try { await client.createWebhook(environmentId, body) }
catch (e) { if (e instanceof TaraLinkApiError) console.error(e.status, e.code, e.traceId) }
```

Supported methods: `getLinks`, `createLink` (optional idempotency key), `updateLink` (If-Match), `disableLink`, `getDomains`, `getLinkAnalytics`, `getCampaigns`, `createCampaign`, `previewUtm`, `recordConversion`, `getWebhooks`, `createWebhook`, `getWebhookDeliveries`, `retryWebhookDelivery`, `getDeveloperInfo`.
- `TaraLinkApiError` fields: `status`, `code`, `traceId`, `errors`.
- `AbortSignal` forwarded; timeout via `AbortController`; `redirect: 'manual'`.
- Retry policy: only GET or writes with `idempotencyKey`, on 429/5xx/network error, exponential backoff with jitter.
- Correlation id generated per request unless passed.

## 4. Webhook Receiver Verification Example

```ts
import crypto from 'node:crypto'
function verify(secret: string, timestamp: string, eventId: string, rawBody: string, signature: string) {
  const canonical = `${timestamp}.${eventId}.${rawBody}`
  const expected = 'sha256=' + crypto.createHmac('sha256', secret).update(canonical).digest('hex')
  return crypto.timingSafeEqual(Buffer.from(expected), Buffer.from(signature))
}
```

Reject stale timestamps (recommended ±300 s) and duplicate `X-Tara-Event-Id`; respond 2xx quickly. See `WEBHOOK_DESIGN.md`.

## 5. Developer Console Page

`/links/developer-docs` shows quick start, auth/scopes, webhook verification, SDK snippets, idempotency/rate-limit notes and event catalog chips loaded from `/link-enterprise/info`. It is read-only and feature-aware (`enterprise` + `links.view`).

## 6. Limitations / Pending

- SDKs do not cover every L1-L4 endpoint; they cover the documented core/developer surface above. Additional generated clients can be added later from OpenAPI.
- No registry publication, no npm/nuget packaging approval, no signing/release pipeline; local builds only.
- Real RASA/webhook receiver verification and staging integration remain Pending.
