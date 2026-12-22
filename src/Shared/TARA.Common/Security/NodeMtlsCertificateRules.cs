namespace TARA.Common.Security;

public static class NodeMtlsCertificateRules
{
    public static string NormalizeThumbprint(string thumbprint) =>
        (thumbprint ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();

    public static bool ThumbprintsEqual(string first, string second) =>
        string.Equals(NormalizeThumbprint(first), NormalizeThumbprint(second), StringComparison.Ordinal);

    public static bool IsValidSha1Thumbprint(string? thumbprint)
    {
        var normalized = NormalizeThumbprint(thumbprint ?? string.Empty);
        if (normalized.Length != 40)
        {
            return false;
        }

        return normalized.All(static c => c is >= '0' and <= '9' or >= 'A' and <= 'F');
    }
}