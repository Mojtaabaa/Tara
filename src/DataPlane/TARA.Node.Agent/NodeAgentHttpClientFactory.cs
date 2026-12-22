using System.Security.Cryptography.X509Certificates;

namespace TARA.Node.Agent;

public static class NodeAgentHttpClientFactory
{
    public static HttpClient Create(NodeAgentOptions options)
    {
        if (!options.UseMutualTls)
        {
            return new HttpClient();
        }

        var certificate = LoadClientCertificate(options);
        var handler = new HttpClientHandler();
        handler.ClientCertificates.Add(certificate);

        if (options.DangerousSkipServerCertificateValidation)
        {
            handler.ServerCertificateCustomValidationCallback = static delegate { return true; };
        }

        return new HttpClient(handler);
    }

    private static X509Certificate2 LoadClientCertificate(NodeAgentOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.ClientCertificatePath))
        {
            var path = options.ClientCertificatePath.Trim();
            return X509CertificateLoader.LoadPkcs12FromFile(
                path,
                options.ClientCertificatePassword ?? string.Empty);
        }

        if (!string.IsNullOrWhiteSpace(options.ClientCertificateThumbprint))
        {
            var normalized = options.ClientCertificateThumbprint.Replace(" ", string.Empty, StringComparison.Ordinal)
                .ToUpperInvariant();
            using var store = new X509Store(StoreName.My, StoreLocation.LocalMachine);
            store.Open(OpenFlags.ReadOnly);
            var matches = store.Certificates.Find(
                X509FindType.FindByThumbprint,
                normalized,
                validOnly: false);
            if (matches.Count == 0)
            {
                store.Close();
                using var userStore = new X509Store(StoreName.My, StoreLocation.CurrentUser);
                userStore.Open(OpenFlags.ReadOnly);
                matches = userStore.Certificates.Find(X509FindType.FindByThumbprint, normalized, validOnly: false);
            }

            if (matches.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Client certificate thumbprint '{normalized}' was not found in LocalMachine\\My or CurrentUser\\My.");
            }

            return matches[0];
        }

        throw new InvalidOperationException(
            "Mutual TLS requires ClientCertificatePath or ClientCertificateThumbprint.");
    }
}