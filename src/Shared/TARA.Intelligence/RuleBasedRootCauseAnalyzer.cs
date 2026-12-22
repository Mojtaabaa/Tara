using TARA.Contracts.Intelligence;

namespace TARA.Intelligence;

public static class RuleBasedRootCauseAnalyzer
{
    public static RcaResultDto Analyze(RcaRequestDto request)
    {
        var causes = new List<string>();
        var checks = new List<string>();
        var confidence = 55.0;
        var symptom = request.Symptom?.Trim() ?? "unspecified";

        if (request.ErrorRatePercent is > 10)
        {
            causes.Add("Upstream destination errors or overload");
            checks.Add("Review destination health and recent deployments");
            confidence += 20;
        }

        if (request.LatencyP95Ms is > 800)
        {
            causes.Add("Latency saturation on hot path");
            checks.Add("Compare EWMA per destination and enable adaptive shadow mode first");
            confidence += 15;
        }

        if (request.RequestCount is < 20)
        {
            causes.Add("Insufficient sample size — metric may be noise");
            checks.Add("Extend observation window before remedial action");
            confidence -= 15;
        }

        if (causes.Count == 0)
        {
            causes.Add("No dominant rule matched — gather traces and audit logs");
            checks.Add("Export correlation IDs for affected requests");
        }

        if (symptom.Contains("canary", StringComparison.OrdinalIgnoreCase))
        {
            causes.Add("Canary slice may be misconfigured or unstable");
            checks.Add("Verify release policy weights and run canary rollback drill");
            confidence += 10;
        }

        confidence = Math.Clamp(confidence, 30, 95);
        var summary = $"Rule-based RCA for '{symptom}' (no LLM on hot path).";
        return new RcaResultDto(summary, causes, checks, Math.Round(confidence, 1));
    }
}