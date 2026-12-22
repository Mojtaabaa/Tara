using TARA.Contracts.Intelligence;

namespace TARA.Intelligence;

public static class CapacitySuggestionEngine
{
    public static IReadOnlyList<CapacitySuggestionDto> BuildSuggestions(
        Guid environmentId,
        double latencyP95Ms,
        long requestCount,
        long serverErrorCount,
        double availabilityPercent)
    {
        var now = DateTime.UtcNow;
        var suggestions = new List<CapacitySuggestionDto>();

        if (latencyP95Ms > 500 && requestCount > 50)
        {
            suggestions.Add(new CapacitySuggestionDto(
                "environment",
                environmentId.ToString(),
                "Increase stable destination weight or add capacity",
                $"P95 latency {latencyP95Ms:F0}ms exceeds 500ms with {requestCount} requests in window.",
                ConfidencePercent: Math.Min(95, 60 + latencyP95Ms / 50),
                now));
        }

        if (requestCount > 0)
        {
            var errorRate = serverErrorCount * 100.0 / requestCount;
            if (errorRate > 5)
            {
                suggestions.Add(new CapacitySuggestionDto(
                    "environment",
                    environmentId.ToString(),
                    "Rollback canary or drain failing destinations",
                    $"5xx rate {errorRate:F1}% with availability {availabilityPercent:F1}%.",
                    ConfidencePercent: Math.Min(92, 50 + errorRate * 4),
                    now));
            }
        }

        if (suggestions.Count == 0)
        {
            suggestions.Add(new CapacitySuggestionDto(
                "environment",
                environmentId.ToString(),
                "Maintain current weights",
                "No capacity pressure detected in current analytics window.",
                ConfidencePercent: 70,
                now));
        }

        return suggestions;
    }
}