using System.Security.Claims;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Options;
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

        var binding = settings.Bindings.FirstOrDefault(b =>
            NodeMtlsCertificateRules.ThumbprintsEqual(b.Thumbprint, thumbprint));
        if (binding is null || binding.NodeId == Guid.Empty)
        {
            return null;
        }

        var identity = await nodes.GetNodeIdentityAsync(binding.NodeId, cancellationToken);
        if (identity is null)
        {
            return null;
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.Role, TaraRoles.Node),
            new(TaraClaimTypes.NodeId, binding.NodeId.ToString("D")),
            new(TaraClaimTypes.EnvironmentId, identity.Value.EnvironmentId.ToString("D")),
            new(ClaimTypes.Name, identity.Value.Name),
        };

        var identity_ = new ClaimsIdentity(claims, TaraAuthSchemes.NodeClientCertificate);
        return new ClaimsPrincipal(identity_);
    }
}