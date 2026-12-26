# Management API OpenAPI

- **Contract (YAML):** [`../Contracts/openapi.yaml`](../Contracts/openapi.yaml) — aligned with `TaraMetadata.ApiContractVersion`.
- **Generated (JSON):** [`management-openapi.v1.json`](management-openapi.v1.json) — from `/openapi/v1.json`; refresh with `scripts/Export-ManagementOpenApi.ps1`.
- **Live (Development):** `/openapi/v1.json` after starting `TARA.Management.API`.
- **Health:** `/health/live`, `/health/ready`; product metadata at `/`.

Import/export notes: `docs/Development/P1-19-export-import.md`. Site update checklist: `docs/Development/Site-Update-v0.3.4.md`.