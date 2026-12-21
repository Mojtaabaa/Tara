# P1-08 — WebSocket and streaming

- Proxy enables `UseWebSockets()`; YARP forwards upgrade requests when routes match.
- Dev routes: `/ws` → mock WebSocket; `/stream/large` → 16 MB streamed body without full buffering in mock.
- Smoke: `scripts/Run-P1WebSocketSmoke.ps1`, `scripts/Run-P1StreamingSmoke.ps1`.