using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using TARA.Contracts.Security;

namespace TARA.Management.API.Security;

public sealed class JwtTokenService(IConfiguration configuration)
{
    public (string Token, int ExpiresInSeconds) CreateToken(
        string subject,
        string displayName,
        string role,
        string? tenantExternalKey = null)
    {
        var section = configuration.GetSection("Tara:Jwt");
        var signingKey = section["SigningKey"]
            ?? throw new InvalidOperationException("Tara:Jwt:SigningKey is not configured.");
        var issuer = section["Issuer"] ?? "TARA";
        var audience = section["Audience"] ?? "TARA.Console";
        var expiresMinutes = section.GetValue("ExpiresMinutes", 480);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, subject),
            new(JwtRegisteredClaimNames.Name, displayName),
            new(ClaimTypes.Role, role),
            new(ClaimTypes.Name, subject),
        };

        if (!string.IsNullOrWhiteSpace(tenantExternalKey))
        {
            claims.Add(new Claim(TaraClaimTypes.TenantExternalKey, tenantExternalKey.Trim()));
        }

        foreach (var permission in LinkPermissionCatalog.PermissionsForRole(role))
        {
            claims.Add(new Claim(TaraClaimTypes.Permission, permission));
        }

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            SecurityAlgorithms.HmacSha256);

        var expires = DateTime.UtcNow.AddMinutes(expiresMinutes);
        var token = new JwtSecurityToken(
            issuer,
            audience,
            claims,
            expires: expires,
            signingCredentials: credentials);

        var expiresIn = (int)Math.Max(1, (expires - DateTime.UtcNow).TotalSeconds);
        return (new JwtSecurityTokenHandler().WriteToken(token), expiresIn);
    }

    public (string Token, int ExpiresInSeconds) CreateNodeToken(Guid nodeId, string nodeName, Guid environmentId)
    {
        var section = configuration.GetSection("Tara:Jwt");
        var signingKey = section["SigningKey"]
            ?? throw new InvalidOperationException("Tara:Jwt:SigningKey is not configured.");
        var issuer = section["Issuer"] ?? "TARA";
        var audience = section["NodeAudience"] ?? section["Audience"] ?? "TARA.Node";
        var expiresMinutes = section.GetValue("NodeExpiresMinutes", 1440);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, nodeId.ToString("D")),
            new(JwtRegisteredClaimNames.Name, nodeName),
            new(ClaimTypes.Role, TaraRoles.Node),
            new(TaraClaimTypes.NodeId, nodeId.ToString("D")),
            new(TaraClaimTypes.EnvironmentId, environmentId.ToString("D")),
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            SecurityAlgorithms.HmacSha256);

        var expires = DateTime.UtcNow.AddMinutes(expiresMinutes);
        var token = new JwtSecurityToken(
            issuer,
            audience,
            claims,
            expires: expires,
            signingCredentials: credentials);

        var expiresIn = (int)Math.Max(1, (expires - DateTime.UtcNow).TotalSeconds);
        return (new JwtSecurityTokenHandler().WriteToken(token), expiresIn);
    }

    public (string Token, int ExpiresInSeconds, string JwtId) CreateGatewayToken(string tenantExternalKey)
    {
        var section = configuration.GetSection("Tara:Jwt");
        var signingKey = section["SigningKey"]
            ?? throw new InvalidOperationException("Tara:Jwt:SigningKey is not configured.");
        var issuer = configuration["Tara:Gateway:Jwt:Issuer"] ?? section["Issuer"] ?? "TARA";
        var audience = configuration["Tara:Gateway:Jwt:Audience"] ?? "TARA.Gateway";
        var expiresMinutes = section.GetValue("GatewayExpiresMinutes", 60);

        var jti = Guid.NewGuid().ToString("D");
        var claims = new List<Claim>
        {
            new(TaraClaimTypes.TenantExternalKey, tenantExternalKey),
            new(JwtRegisteredClaimNames.Sub, tenantExternalKey),
            new(JwtRegisteredClaimNames.Jti, jti),
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            SecurityAlgorithms.HmacSha256);

        var expires = DateTime.UtcNow.AddMinutes(expiresMinutes);
        var token = new JwtSecurityToken(issuer, audience, claims, expires: expires, signingCredentials: credentials);
        var expiresIn = (int)Math.Max(1, (expires - DateTime.UtcNow).TotalSeconds);
        return (new JwtSecurityTokenHandler().WriteToken(token), expiresIn, jti);
    }
}