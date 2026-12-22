namespace TARA.Node.Agent;

public sealed class NodeAgentOptions
{
    public bool Enabled { get; set; }

    public Guid NodeId { get; set; }

    public string ApiKey { get; set; } = string.Empty;

    public bool UseMutualTls { get; set; }

    public string? ClientCertificatePath { get; set; }

    public string? ClientCertificatePassword { get; set; }

    public string? ClientCertificateThumbprint { get; set; }

    /// <summary>Development only — do not enable in production.</summary>
    public bool DangerousSkipServerCertificateValidation { get; set; }

    public Uri ManagementApiBaseUri { get; set; } = new("http://127.0.0.1:5116");

    public int HeartbeatIntervalSeconds { get; set; } = 30;

    public int SnapshotPollIntervalSeconds { get; set; } = 15;

    public string ProxyAppFolderName { get; set; } = "TARA.Proxy.Host";
}