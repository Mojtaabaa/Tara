# P1-14 — Manual destination disable

Set `enabled: false` on a destination via cluster **PUT** or console editor, then **Publish snapshot**. Disabled destinations are **omitted** from the compiled YARP snapshot (`YarpSnapshotCompiler`), so they receive no new traffic (TC-P1-14).

Unit tests: `DisabledDestinationTests`.