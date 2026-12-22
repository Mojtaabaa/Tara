using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Options;
using TARA.Common.Security;
using TARA.Contracts.Security;
using TARA.Persistence.Nodes;

namespace TARA.Management.API.Security;

public sealed class NodeMtlsValidator(
    IOptions<TaraNodeMtlsOptions> options,
    ProxyNodeSyncService nodes)
{
    public async Task<ClaimsPrincipal?> TryCreatePrincipalAsync(
        X509Certificate2 certificate,
        CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.Enabled || !settings.AllowClientCertificateAuthentication)
        {
            return null;
        }

        var thumbprint = NodeMtlsCertificateRules.NormalizeThumbprint(certificate.Thumbprint);
        if (thumbprint.Length != 40)
        {
            return null;
        }

        Guid? nodeId = null;
        if (settings.UseDatabaseThumbprintBindings)
        {
            nodeId = await nodes.ResolveNodeIdByClientCertificateThumbprintAsync(thumbprint, cancellationToken);
        }

        if (nodeId is null)
        {
            var binding = settings.Bindings.FirstOrDefault(b =>
                NodeMtlsCertificateRules.ThumbprintsEqual(b.Thumbprint, thumbprint));
            if (binding is not null && binding.NodeId != Guid.Empty)
            {
                nodeId = binding.NodeId;
            }
        }

        if (nodeId is null)
        {
            return null;
        }

        var identity = await nodes.GetNodeIdentityAsync(nodeId.Value, cancellationToken);
        if (identity is null)
        {
            return null;
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.Role, TaraRoles.Node),
            new(TaraClaimTypes.NodeId, nodeId.Value.ToString("D")),
            new(TaraClaimTypes.EnvironmentId, identity.Value.EnvironmentId.ToString("D")),
            new(ClaimTypes.Name, identity.Value.Name),
        };

        var identity_ = new ClaimsIdentity(claims, TaraAuthSchemes.NodeClientCertificate);
        return new ClaimsPrincipal(identity_);
    }
}