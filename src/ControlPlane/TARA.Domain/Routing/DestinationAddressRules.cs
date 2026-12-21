namespace TARA.Domain.Routing;

public static class DestinationAddressRules
{
    public static bool TryNormalize(string? address, out Uri? normalized, out string? error)
    {
        normalized = null;
        error = null;

        if (string.IsNullOrWhiteSpace(address))
        {
            error = "Address is required.";
            return false;
        }

        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri))
        {
            error = "Address must be an absolute URI.";
            return false;
        }

        if (uri.Scheme is not "http" and not "https")
        {
            error = "Address scheme must be http or https.";
            return false;
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            error = "Address must not include userinfo.";
            return false;
        }

        if (!string.IsNullOrEmpty(uri.Fragment) || !string.IsNullOrEmpty(uri.Query))
        {
            error = "Address must not include query or fragment.";
            return false;
        }

        if (uri.Port is < 1 or > 65535)
        {
            error = "Port must be between 1 and 65535.";
            return false;
        }

        normalized = uri;
        return true;
    }
}