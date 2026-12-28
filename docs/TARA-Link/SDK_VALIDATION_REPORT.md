# SDK Validation Report - TARA Link RC (RC-08)

> Scope: `.NET 10` SDK (`src/Sdk/TARA.Link.Client`) and TypeScript SDK (`sdk/tara-link-js`). Local builds/packages only; no NuGet/npm publication.

## 1. .NET SDK Review and Validation

Capabilities verified: typed `HttpClient` wrapper, DI registration `AddTaraLinkClient`, API key (`X-Tara-Api-Key`) or bearer token provider, `CancellationToken` propagation, request timeout, `Idempotency-Key`, `X-Correlation-Id`, `If-Match`/ETag, pagination, ProblemDetails -> `TaraLinkApiException` (`StatusCode`, `Code`, `TraceId`, `Errors`), retry only safe GET or idempotent writes with idempotency key, no API key/token in exception message, binary QR/export downloads. Added in RC: `DisableLinkAsync`, `EnableLinkAsync` and real API integration test.

Actual tests:
- `LinkL4SdkTests` (3 unit/fake handler tests): headers/idempotency/correlation/ProblemDetails/no secret leak; retry safety + If-Match + bearer; DI registration (no new packages).
- `LinkL4SdkIntegrationTests` (1 new real pipeline test against `WebApplicationFactory<Program>` Management API with L4 InMemory fixture): GET empty, create with idempotency + replay same ID, read, ETag conflict -> 412, update with If-Match -> title changed/new ETag, disable/enable, pagination pages, validation 400 with errors, invalid bearer 401, viewer create 403, consumer API-key 429 after quota with code `consumer_rate_limit_exceeded`, pre-cancelled CancellationToken throws OperationCanceledException. **Passed** as part of **217/217** full unit run.
- Local pack: `dotnet pack ... -c Release -o artifacts/...` succeeded in package script (no new packages; uses existing `Microsoft.Extensions.DependencyInjection.Abstractions` PackageReference).
- Residual: package publication/signing, staging integration tests, timeout simulation on slow server (pre-cancelled cancellation tested), full endpoint coverage beyond core SDK methods -> Pending/limitation.

## 2. TypeScript SDK Review and Validation

Capabilities verified: zero runtime npm dependencies, TypeScript strict build, API key/token providers, `AbortSignal` + internal timeout, ProblemDetails -> `TaraLinkApiError`, idempotency header, manual redirect, safe retry only GET/idempotent writes, server-side-only warning (browser bundle must not contain M2M secret). Added in RC: pre-aborted signal handling (bug found in real lab) + unit test.

Actual results:
- Local build: `tsc -p sdk/tara-link-js/tsconfig.json` exit 0; `dist/` ignored.
- Unit tests (`node --test sdk/tara-link-js/test/client.test.mjs`): **4 passed / 0 failed** (API key header/parse; ProblemDetails map/no unsafe retry; signal forwarded; pre-aborted signal rejects before fetch/no retry).
- Real Management API lab (`scripts/Run-TaraLinkRcSdkLab.ps1` / `rc-sdk-lab-driver.mjs`, built SDK against real local Management API process): **10/10 checks passed**:
  1. API-key auth GET links
  2. create + idempotency replay + read
  3. pagination response
  4. ETag conflict maps ProblemDetails (412)
  5. update with If-Match
  6. disable link with If-Match
  7. validation error contract (400 + errors)
  8. authentication failure (401)
  9. AbortSignal cancellation
  10. 429 rate-limit contract (`consumer_rate_limit_exceeded`)
  Evidence ignored: `artifacts/TARA-Link-RC-Lab/rc-ts-sdk-result.json`.
- Residual: timeout-on-slow-server real latency test not executed; npm publication/signing not performed; browser usage prohibited/documented; contract coverage limited to SDK methods.

## 3. Security Notes

- Both SDKs accept secret/token via provider callback; do not log secret or include in exception messages. TS README/doc warns server-side only/BFF; API consumer credentials must not be bundled in browser.
- Packages built locally only; no registry push; package script includes them under ignored artifacts.

## 4. Status

| Item | .NET SDK | TypeScript SDK |
| --- | --- | --- |
| Implemented | Yes | Yes |
| Automatically Tested | Yes (3 unit + 1 real pipeline integration inside 217) | Yes (4 unit) |
| Locally Validated against local Management API | Yes (real pipeline in-process) | Yes (real local process lab 10/10) |
| Package built locally | Yes (nupkg) | Yes (tgz via package script) |
| Published to registry | No (prohibited) | No (prohibited) |
| Staging Validated / Production Ready | No / No | No / No |
