# TARA repository instructions
- Read 01_PRD, 02_SRS, 03_SAD and relevant contracts/tests before any task.
- Work on one approved backlog ID. Record dependencies, acceptance tests, assumptions and changed files.
- Keep .NET 10, YARP, separated Control/Data Planes and Vue.js/SQL Server. No SQL, Redis, RabbitMQ or LLM in the request hot path (except explicitly approved P3 distributed quota).
- Fail closed with 503 when no healthy eligible destination exists. Never silently disable certificate validation.
- Validate and atomically apply immutable snapshots; retain LKG; no secret in code, logs, prompts or export.
- Get approval for breaking API/schema changes, new packages, Production deploys, destructive operations, or expanded access.
- Add tests; execute approved build/test commands; report actual results and failures, not assumed success.
- Use small PRs, stable IDs, human review and documented rollback. Do not impersonate completion.
