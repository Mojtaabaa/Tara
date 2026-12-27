using System.Globalization;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace TARA.Persistence.Links;

public interface IDnsTxtResolver
{
    Task<DnsTxtLookupResult> ResolveTxtAsync(string recordName, CancellationToken cancellationToken);
}

public sealed record DnsTxtLookupResult(
    IReadOnlyList<string> Values,
    string Status,
    string? Error = null,
    int? TtlSeconds = null);

/// <summary>
/// DNS TXT validation client using UDP/53 with TCP fallback for truncated responses.
/// Only the exact challenge record name registered for a domain is queried; no HTTP resolver is used.
/// </summary>
public sealed class DnsTxtResolver(IConfiguration configuration) : IDnsTxtResolver
{
    private static readonly TimeSpan QueryTimeout = TimeSpan.FromSeconds(3);

    public async Task<DnsTxtLookupResult> ResolveTxtAsync(string recordName, CancellationToken cancellationToken)
    {
        if (!TryNormalizeQueryName(recordName, out var name))
            return new DnsTxtLookupResult([], "Error", "invalid-record-name");

        var serverText = configuration["Tara:Link:Dns:ResolverAddress"];
        var serverIp = IPAddress.TryParse(serverText, out var parsed) ? parsed : ResolveSystemDnsServer();
        if (serverIp is null)
            return new DnsTxtLookupResult([], "Error", "no-dns-resolver");

        var id = (ushort)Random.Shared.Next(1, ushort.MaxValue);
        var query = BuildTxtQuery(name, id);

        try
        {
            var udpResult = await QueryUdpAsync(serverIp, query, id, cancellationToken);
            if (udpResult.Status == "Truncated")
            {
                try
                {
                    var tcpResult = await QueryTcpAsync(serverIp, query, id, cancellationToken);
                    return tcpResult;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    return new DnsTxtLookupResult([], "Error", $"tcp-fallback:{ex.GetType().Name}");
                }
            }

            return udpResult;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new DnsTxtLookupResult([], "Error", ex.GetType().Name);
        }
    }

    private async Task<DnsTxtLookupResult> QueryUdpAsync(
        IPAddress serverIp,
        byte[] query,
        ushort id,
        CancellationToken cancellationToken)
    {
        using var udp = new UdpClient(serverIp.AddressFamily);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(QueryTimeout);
        try
        {
            await udp.SendAsync(query, query.Length, new IPEndPoint(serverIp, 53));
            var receive = await udp.ReceiveAsync(timeoutCts.Token);
            return ToLookupResult(receive.Buffer, id);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return new DnsTxtLookupResult([], "Timeout", "dns-timeout");
        }
        catch (SocketException ex)
        {
            return new DnsTxtLookupResult([], "TemporaryFailure", $"socket:{ex.SocketErrorCode}");
        }
    }

    private static async Task<DnsTxtLookupResult> QueryTcpAsync(
        IPAddress serverIp,
        byte[] query,
        ushort id,
        CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(QueryTimeout);
        using var tcp = new TcpClient(serverIp.AddressFamily);
        await tcp.ConnectAsync(serverIp, 53, timeoutCts.Token);
        await using var stream = tcp.GetStream();
        var lengthPrefix = new[] { (byte)(query.Length >> 8), (byte)query.Length };
        await stream.WriteAsync(lengthPrefix, timeoutCts.Token);
        await stream.WriteAsync(query, timeoutCts.Token);
        await stream.FlushAsync(timeoutCts.Token);

        var header = await ReadExactAsync(stream, 2, timeoutCts.Token);
        var responseLength = (header[0] << 8) | header[1];
        if (responseLength is < 12 or > 65_535)
            return new DnsTxtLookupResult([], "Error", "invalid-tcp-length");
        var response = await ReadExactAsync(stream, responseLength, timeoutCts.Token);
        return ToLookupResult(response, id);
    }

    private static async Task<byte[]> ReadExactAsync(NetworkStream stream, int length, CancellationToken cancellationToken)
    {
        var buffer = new byte[length];
        var read = 0;
        while (read < length)
        {
            var n = await stream.ReadAsync(buffer.AsMemory(read, length - read), cancellationToken);
            if (n == 0)
                throw new IOException("Unexpected end of DNS TCP stream.");
            read += n;
        }

        return buffer;
    }

    internal static DnsTxtLookupResult ToLookupResult(byte[] buffer, ushort expectedId)
    {
        var parsed = ParseResponse(buffer, expectedId);
        return parsed.Status switch
        {
            "Ok" => new DnsTxtLookupResult(parsed.Values, "Ok", null, parsed.TtlSeconds),
            "NoData" => new DnsTxtLookupResult([], "NoData", "no-txt-record", parsed.TtlSeconds),
            "NotFound" => new DnsTxtLookupResult([], "NotFound", "nxdomain"),
            "Truncated" => new DnsTxtLookupResult([], "Truncated", "truncated"),
            "TemporaryFailure" => new DnsTxtLookupResult([], "TemporaryFailure", $"rcode-{parsed.RCode}"),
            _ => new DnsTxtLookupResult([], "Error", parsed.Error ?? $"rcode-{parsed.RCode}"),
        };
    }

    internal sealed record DnsParseResult(
        string Status,
        IReadOnlyList<string> Values,
        int TtlSeconds,
        int RCode,
        string? Error = null);

    internal static byte[] BuildTxtQuery(string name, ushort id)
    {
        using var ms = new MemoryStream();
        WriteUInt16(ms, id);
        WriteUInt16(ms, 0x0100); // RD
        WriteUInt16(ms, 1);
        WriteUInt16(ms, 0);
        WriteUInt16(ms, 0);
        WriteUInt16(ms, 0);
        foreach (var label in name.TrimEnd('.').Split('.'))
        {
            var bytes = Encoding.ASCII.GetBytes(label);
            if (bytes.Length is 0 or > 63)
                throw new ArgumentException("Invalid DNS label.");
            ms.WriteByte((byte)bytes.Length);
            ms.Write(bytes);
        }

        ms.WriteByte(0);
        WriteUInt16(ms, 16); // TXT
        WriteUInt16(ms, 1);  // IN
        return ms.ToArray();
    }

    internal static DnsParseResult ParseResponse(byte[] buffer, ushort expectedId)
    {
        if (buffer.Length < 12)
            return new DnsParseResult("Error", [], 0, -1, "short-response");

        var id = (buffer[0] << 8) | buffer[1];
        if (id != expectedId)
            return new DnsParseResult("Error", [], 0, -1, "id-mismatch");

        var flags = (buffer[2] << 8) | buffer[3];
        if ((flags & 0x8000) == 0)
            return new DnsParseResult("Error", [], 0, -1, "not-a-response");
        if ((flags & 0x0200) != 0)
            return new DnsParseResult("Truncated", [], 0, flags & 0x0F);

        var rcode = flags & 0x0F;
        if (rcode == 3)
            return new DnsParseResult("NotFound", [], 0, rcode);
        if (rcode != 0)
            return new DnsParseResult(rcode is 2 or 5 ? "TemporaryFailure" : "Error", [], 0, rcode);

        var qdCount = (buffer[4] << 8) | buffer[5];
        var anCount = (buffer[6] << 8) | buffer[7];
        var offset = 12;
        for (var i = 0; i < qdCount; i++)
        {
            if (!SkipName(buffer, ref offset) || offset + 4 > buffer.Length)
                return new DnsParseResult("Error", [], 0, rcode, "invalid-question");
            offset += 4;
        }

        var values = new List<string>();
        var minTtl = int.MaxValue;
        for (var i = 0; i < anCount; i++)
        {
            if (!SkipName(buffer, ref offset) || offset + 10 > buffer.Length)
                return new DnsParseResult("Error", [], 0, rcode, "invalid-answer");
            var type = (buffer[offset] << 8) | buffer[offset + 1];
            var ttl = (buffer[offset + 4] << 24) | (buffer[offset + 5] << 16) |
                      (buffer[offset + 6] << 8) | buffer[offset + 7];
            var rdLength = (buffer[offset + 8] << 8) | buffer[offset + 9];
            offset += 10;
            if (rdLength < 0 || offset + rdLength > buffer.Length)
                return new DnsParseResult("Error", [], 0, rcode, "truncated-answer");
            if (type == 16)
            {
                var end = offset + rdLength;
                var pos = offset;
                var sb = new StringBuilder();
                while (pos < end)
                {
                    var len = buffer[pos++];
                    if (len == 0 || pos + len > end)
                        return new DnsParseResult("Error", [], 0, rcode, "invalid-txt-chunk");
                    sb.Append(Encoding.UTF8.GetString(buffer, pos, len));
                    pos += len;
                }

                values.Add(sb.ToString());
                if (ttl >= 0 && ttl < minTtl)
                    minTtl = ttl;
            }

            offset += rdLength;
        }

        if (values.Count == 0)
            return new DnsParseResult("NoData", [], 0, rcode);

        return new DnsParseResult("Ok", values, minTtl == int.MaxValue ? 0 : minTtl, rcode);
    }

    internal static bool TryNormalizeQueryName(string? recordName, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(recordName))
            return false;
        var raw = recordName.Trim().TrimEnd('.');
        if (raw.Length == 0)
            return false;
        try
        {
            var labels = raw.Split('.');
            for (var i = 0; i < labels.Length; i++)
            {
                var label = labels[i].Trim();
                if (label.Length == 0)
                    return false;
                if (label.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c is '.'))
                    return false;
                // DNS labels may contain underscores (e.g. _tara-link); only apply IDN Punycode to non-ASCII labels.
                if (label.All(c => c <= 0x7F))
                {
                    if (!label.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_'))
                        return false;
                    labels[i] = label.ToLowerInvariant();
                }
                else
                {
                    labels[i] = new IdnMapping().GetAscii(label).ToLowerInvariant();
                }

                if (labels[i].Length is 0 or > 63)
                    return false;
            }

            normalized = string.Join('.', labels) + ".";
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static IPAddress? ResolveSystemDnsServer()
    {
        try
        {
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up)
                    continue;
                var addresses = nic.GetIPProperties().DnsAddresses;
                var ipv4 = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a));
                if (ipv4 is not null)
                    return ipv4;
                var any = addresses.FirstOrDefault();
                if (any is not null)
                    return any;
            }
        }
        catch
        {
            // ignore and fall back
        }

        return null;
    }

    private static void WriteUInt16(Stream stream, int value)
    {
        stream.WriteByte((byte)(value >> 8));
        stream.WriteByte((byte)value);
    }

    private static bool SkipName(byte[] buffer, ref int offset)
    {
        var guard = 0;
        while (offset < buffer.Length && guard++ < 128)
        {
            var len = buffer[offset];
            if (len == 0)
            {
                offset++;
                return true;
            }

            if ((len & 0xC0) == 0xC0)
            {
                offset += 2;
                return offset <= buffer.Length;
            }

            offset += 1 + len;
            if (offset > buffer.Length)
                return false;
        }

        return false;
    }
}
