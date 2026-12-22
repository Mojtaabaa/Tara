using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: NodeMtlsSmoke <heartbeatUrl> <pfxPath> [password] [--expect-unauth]");
    return 2;
}

var heartbeatUrl = args[0];
var pfxPath = args[1];
var password = args.Length > 2 && !args[2].StartsWith("--", StringComparison.Ordinal) ? args[2] : string.Empty;
var expectUnauth = args.Any(a => a.Equals("--expect-unauth", StringComparison.OrdinalIgnoreCase));

var payload = JsonSerializer.Serialize(new { appliedVersion = 0, state = "Online" });
var code = await SendHeartbeatAsync(heartbeatUrl, payload, expectUnauth ? null : pfxPath, password);
Console.Out.WriteLine(code);
return expectUnauth ? (code == 401 ? 0 : 1) : (code is 200 or 204 ? 0 : 1);

static async Task<int> SendHeartbeatAsync(string url, string json, string? pfxPath, string password)
{
    using var handler = new HttpClientHandler();
    handler.ServerCertificateCustomValidationCallback = static (_, _, _, _) => true;

    if (!string.IsNullOrEmpty(pfxPath))
    {
        var cert = X509CertificateLoader.LoadPkcs12FromFile(pfxPath, password);
        handler.ClientCertificates.Add(cert);
    }

    using var client = new HttpClient(handler);
    using var content = new StringContent(json, Encoding.UTF8, "application/json");
    using var response = await client.PostAsync(url, content);
    var code = (int)response.StatusCode;
    if (code is not (200 or 204))
    {
        var detail = await response.Content.ReadAsStringAsync();
        if (detail.Length > 0)
        {
            Console.Error.WriteLine(detail);
        }
    }

    return code;
}