using System.Security.Cryptography;

namespace TARA.Persistence.Links;

/// <summary>
/// PBKDF2-SHA256 password hashing (D-05). Hashes are only stored in SQL Server and are never
/// included in snapshots, logs, analytics, exports or cache payloads.
/// </summary>
public static class LinkPasswordHasher
{
    public const int MinLength = 8;
    public const int MaxLength = 256;
    private const int Iterations = 210_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const string Prefix = "v1";

    public static string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"{Prefix}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string password, string? encodedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(encodedHash))
            return false;

        try
        {
            var parts = encodedHash.Split('$');
            if (parts.Length != 4 || !string.Equals(parts[0], Prefix, StringComparison.Ordinal))
                return false;
            if (!int.TryParse(parts[1], out var iterations) || iterations < 100_000 || iterations > 1_000_000)
                return false;
            var salt = Convert.FromBase64String(parts[2]);
            var expected = Convert.FromBase64String(parts[3]);
            if (salt.Length < 8 || expected.Length < 16)
                return false;
            var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    public static IReadOnlyList<string> ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password))
            return ["Password is required."];
        if (password.Length < MinLength || password.Length > MaxLength)
            return [$"Password must be between {MinLength} and {MaxLength} characters."];
        if (password.Any(char.IsControl))
            return ["Password must not contain control characters."];
        return [];
    }
}
