namespace TARA.Management.API.Security;

public sealed class TaraNodeMtlsOptions
{
    public const string SectionName = "Tara:NodeMtls";

    public bool Enabled { get; set; }

    /// <summary>When true, node API paths accept identity from TLS client certificate (thumbprint binding).</summary>
    public bool AllowClientCertificateAuthentication { get; set; } = true;

    /// <summary>Development/smoke only — accept self-signed node certs at TLS layer; thumbprint still enforced in app code.</summary>
    public bool AllowInvalidClientCertificateChain { get; set; }

    public IReadOnlyList<NodeMtlsBinding> Bindings { get; set; } = [];
}

public sealed class NodeMtlsBinding
{
    public Guid NodeId { get; set; }

    public string Thumbprint { get; set; } = string.Empty;
}