# P1-19 — Configuration export / import

| Method | Path | Role |
| --- | --- | --- |
| GET | `/api/v1/environments/{envId}/configuration/export` | Viewer — clusters + routes, no secrets |
| POST | `/api/v1/environments/{envId}/configuration/import` | Admin — upsert clusters and (v2) routes; optional `replaceExisting` |

**Routes:** export uses environment **DB routes** when at least one exists; otherwise the development sandbox route template. Console **Routes** page edits DB rows; import v2 can bulk-load `routes` from JSON.

**Drain:** set `draining: true` on a destination in cluster JSON; publish applies `TaraDrain` metadata and excludes the destination from new requests (`TaraHealthyOnly`).

`schemaVersion` **1** (clusters only) or **2** (clusters + optional `routes` map). Current export version is **2**.