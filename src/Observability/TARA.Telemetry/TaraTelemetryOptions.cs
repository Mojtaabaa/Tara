namespace TARA.Telemetry;

public sealed class TaraTelemetryOptions
{
    public const string SectionName = "Tara:Telemetry";

    public bool MetricsAllowAnonymous { get; set; }

    public bool EnableOtlpExporter { get; set; }

    public string OtlpEndpoint { get; set; } = "http://127.0.0.1:4317";
}