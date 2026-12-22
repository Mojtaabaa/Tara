# Phase 5 — SRS complete (evidence index)

| ID | Evidence |
| --- | --- |
| P5-01 | `AdaptiveWeighted` policy, `IntelligenceRuntimeStore`, manual overrides, shadow mode, cooldown, kill switch |
| P5-02 | `ResourceAware` policy, `/ops/intelligence/resource-metrics`, stale metric fallback to WRR |
| P5-03 | `AnomalyDetectionEngine`, `POST .../intelligence/anomalies/replay` |
| P5-04 | `CapacitySuggestionEngine`, `GET .../intelligence/suggestions` |
| P5-05 | `IntelligenceMcpController` read-only tools, `RuleBasedRootCauseAnalyzer`, `IntelligenceRedactor` |
| P5-06 | `RemedialActionRecord`, propose/approve/execute + kill switch + audit |

## Library

`src/Shared/TARA.Intelligence` — pure engines (no hot-path LLM).

## Pilot gate

```powershell
.\scripts\Run-P1PilotGate.ps1 -IncludeP5Smoke
```

Includes `Run-P5AdaptiveProxySmoke.ps1` (live proxy + `AdaptiveWeighted` policy).

## Proxy bundle poll (optional)

```json
"Tara": {
  "Intelligence": {
    "EnvironmentId": "11111111-1111-1111-1111-111111111101",
    "ManagementBaseUri": "http://127.0.0.1:5116",
    "BundleApiKey": "dev-intelligence-bundle-key",
    "PollSeconds": 15
  }
}
```

Migration: `P5_Intelligence`.