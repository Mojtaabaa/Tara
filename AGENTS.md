# TARA repository instructions
- Read 01_PRD, 02_SRS, 03_SAD and relevant contracts/tests before any task.
- Work on one approved backlog ID. Record dependencies, acceptance tests, assumptions and changed files.
- Keep .NET 10, YARP, separated Control/Data Planes and Vue.js/SQL Server. No SQL, Redis, RabbitMQ or LLM in the request hot path (except explicitly approved P3 distributed quota).
- Fail closed with 503 when no healthy eligible destination exists. Never silently disable certificate validation.
- Validate and atomically apply immutable snapshots; retain LKG; no secret in code, logs, prompts or export.
- Get approval for breaking API/schema changes, new packages, Production deploys, destructive operations, or expanded access.
- Add tests; execute approved build/test commands; report actual results and failures, not assumed success.
- Use small PRs, stable IDs, human review and documented rollback. Do not impersonate completion.

## UI/UX rules (Console Frontend)
- Follow `docs/ui-ux/DESIGN_SYSTEM.md`, `DESIGN_TOKENS.md`, `UI_UX_STANDARD.md`, `INTERACTION_PATTERNS.md`, `ACCESSIBILITY_GUIDELINES.md`, `UI_TERMINOLOGY.md`, and `UI_UX_REVIEW_CHECKLIST.md`.
- Use Vuetify 3 as the UI library and Remix Icons only; do not add a new UI/icon library without approval.
- Use `src/TARA.Console/src/design-system/tokens` and semantic CSS variables; no new hardcoded colors, spacing, shadows, z-index, or arbitrary sizes in pages.
- Use shared TARA components (`TaraActionButton`, `TaraIconButton`, `TaraDialog`, `TaraConfirmDialog`, `TaraDataTable`, `TaraActionMenu`, `TaraSearchBox`, `TaraStatusBadge`, `TaraFieldLabel`/`TaraFieldHelp`, `TaraLoadingState`, `TaraErrorState`, `TaraEmptyState`, `useTaraNotify`, `useTaraUnsavedChangesGuard`) instead of duplicating behavior.
- Preserve existing APIs, data models, RBAC, business logic, Jalali/Gregorian date behavior, and all existing features.
- Use standard action ordering and semantics (one primary action, destructive actions in error tone + confirmation with entity name; purge requires explicit acknowledgement), keep dialogs and forms accessible (labels, focus, ARIA live regions, keyboard), and test fa/en + RTL/LTR + light/dark + mobile.
- Component Catalog is internal at `/design-system` and must remain Admin-only; keep it updated when adding shared components.
- The Console currently supports only `typecheck` and `build` in CI; add tests and run available E2E/Playwright specs when services are available. Report actual executed results only; do not claim skipped tests passed.
