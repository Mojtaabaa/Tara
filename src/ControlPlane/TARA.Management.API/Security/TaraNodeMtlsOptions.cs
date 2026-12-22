namespace TARA.Management.API.Security;

public sealed class TaraNodeMtlsOptions
{
    public const string SectionName = "Tara:NodeMtls";

    public bool Enabled { get; set; }

    /// <summary>When true, node API paths accept identity from TLS client certificate (thumbprint binding).</summary>
    public bool AllowClientCertificateAuthentication { get; set; } = true;

    /// <summary>When true, HTTPS endpoints require a client certificate at TLS handshake (production).</summary>
    public bool RequireClientCertificate { get; set; }

    /// <summary>Development/smoke only — accept self-signed node certs at TLS layer; thumbprint still enforced in app code.</summary>
    public bool AllowInvalidClientCertificateChain { get; set; }

    /// <summary>Resolve node identity from ops.ProxyNodes.ClientCertificateThumbprint before config bindings.</summary>
    public bool UseDatabaseThumbprintBindings { get; set; } = true;

    /// <summary>When true, POST /api/v1/auth/node-login returns 403 (mTLS-only nodes).</summary>
    public bool DisableJwtNodeLogin { get; set; }

    public IReadOnlyList<NodeMtlsBinding> Bindings { get; set; } = [];
}

public sealed class NodeMtlsBinding
{
    public Guid NodeId { get; set; }

    public string Thumbprint { get; set; } = string.Empty;
}