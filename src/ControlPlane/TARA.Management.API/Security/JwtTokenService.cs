using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using TARA.Contracts.Security;

namespace TARA.Management.API.Security;

public sealed class JwtTokenService(IConfiguration configuration)
{
    public (string Token, int ExpiresInSeconds) CreateToken(string subject, string displayName, string role)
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
}