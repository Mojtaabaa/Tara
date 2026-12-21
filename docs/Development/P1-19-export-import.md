# P1-19 — Configuration export / import

| Method | Path | Role |
| --- | --- | --- |
| GET | `/api/v1/environments/{envId}/configuration/export` | Viewer — clusters + dev routes template, no secrets |
| POST | `/api/v1/environments/{envId}/configuration/import` | Admin — upsert clusters; optional `replaceExisting` |

**Routes** in export reflect the development sandbox route template for portability; route edits remain in `sandbox/TARA.Proxy.Host` for MVP. After import, run **Publish snapshot** to push proxy LKG.

**Drain:** set `draining: true` on a destination in cluster JSON; publish applies `TaraDrain` metadata and excludes the destination from new requests (`TaraHealthyOnly`).

`schemaVersion` must be `1`.