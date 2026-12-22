using System.Security.Cryptography;
using System.Text;

namespace TARA.Common.Security;

public static class GatewayApiKeyHasher
{
    public static string Hash(string plainKey, string salt)
    {
        var bytes = Encoding.UTF8.GetBytes(salt + plainKey);
        return Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    }

    public static string GeneratePlainKey()
    {
        var bytes = RandomNumberGenerator.GetBytes(24);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', 'x').Replace('/', 'y');
    }
}