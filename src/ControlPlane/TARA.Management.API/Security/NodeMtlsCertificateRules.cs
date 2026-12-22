namespace TARA.Management.API.Security;

public static class NodeMtlsCertificateRules
{
    public static string NormalizeThumbprint(string thumbprint) =>
        (thumbprint ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();

    public static bool ThumbprintsEqual(string first, string second) =>
        string.Equals(NormalizeThumbprint(first), NormalizeThumbprint(second), StringComparison.Ordinal);
}