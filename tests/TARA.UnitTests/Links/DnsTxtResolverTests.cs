using System.Buffers.Binary;
using System.Text;
using TARA.Persistence.Links;

namespace TARA.UnitTests.Links;

public sealed class DnsTxtResolverTests
{
    [Fact]
    public void ParseResponse_reads_TXT_record_with_split_character_strings()
    {
        var response = BuildResponse(0x1234, 0x8180, [new[] { "part-one", "part-two" }], ttl: 300);

        var parsed = DnsTxtResolver.ParseResponse(response, 0x1234);

        Assert.Equal("Ok", parsed.Status);
        Assert.Equal(["part-onepart-two"], parsed.Values);
        Assert.Equal(300, parsed.TtlSeconds);
    }

    [Fact]
    public void ParseResponse_reads_multiple_TXT_records_and_minimum_ttl()
    {
        var response = BuildResponse(0x1234, 0x8180, [new[] { "tara-link-verify-aaa" }, new[] { "tara-link-verify-bbb" }], ttl: 120);
        // Override first RR TTL to verify minimum TTL selection.
        var responseMin = MutateFirstAnswerTtl(response, 600);

        var parsed = DnsTxtResolver.ParseResponse(responseMin, 0x1234);

        Assert.Equal("Ok", parsed.Status);
        Assert.Equal(2, parsed.Values.Count);
        Assert.Contains("tara-link-verify-aaa", parsed.Values);
        Assert.Contains("tara-link-verify-bbb", parsed.Values);
        Assert.Equal(120, parsed.TtlSeconds);
    }

    [Fact]
    public void ParseResponse_maps_NXDOMAIN_to_NotFound()
    {
        var response = BuildHeaderOnly(0x1111, 0x8183);
        var parsed = DnsTxtResolver.ParseResponse(response, 0x1111);
        Assert.Equal("NotFound", parsed.Status);
        Assert.Equal(3, parsed.RCode);
    }

    [Fact]
    public void ParseResponse_maps_empty_NOERROR_to_NoData()
    {
        var response = BuildHeaderOnly(0x1111, 0x8180);
        var parsed = DnsTxtResolver.ParseResponse(response, 0x1111);
        Assert.Equal("NoData", parsed.Status);
    }

    [Fact]
    public void ParseResponse_maps_SERVFAIL_to_TemporaryFailure()
    {
        var response = BuildHeaderOnly(0x1111, 0x8182);
        var parsed = DnsTxtResolver.ParseResponse(response, 0x1111);
        Assert.Equal("TemporaryFailure", parsed.Status);
    }

    [Fact]
    public void ParseResponse_marks_truncated_flag()
    {
        var response = BuildHeaderOnly(0x1111, 0x8380);
        var parsed = DnsTxtResolver.ParseResponse(response, 0x1111);
        Assert.Equal("Truncated", parsed.Status);
    }

    [Fact]
    public void ParseResponse_rejects_mismatched_id_and_malformed_payloads()
    {
        var response = BuildHeaderOnly(0x1111, 0x8180);
        Assert.Equal("id-mismatch", DnsTxtResolver.ParseResponse(response, 0x2222).Error);
        Assert.Equal("short-response", DnsTxtResolver.ParseResponse([1, 2, 3], 1).Error);
        // TC bit set in response with malformed answer is treated as truncation before parse.
        Assert.Equal("Truncated", DnsTxtResolver.ParseResponse([0, 1, 0x83, 0x80, 0, 0, 0, 0, 0, 0, 0, 0], 1).Status);
    }

    [Fact]
    public void BuildTxtQuery_encodes_question_for_punycode_name()
    {
        Assert.True(DnsTxtResolver.TryNormalizeQueryName("_tara-link.münich.example", out var normalized));
        Assert.Equal("_tara-link.xn--mnich-kva.example.", normalized);

        var id = (ushort)0xABCD;
        var query = DnsTxtResolver.BuildTxtQuery(normalized, id);
        Assert.Equal(0xAB, query[0]);
        Assert.Equal(0xCD, query[1]);
        Assert.Equal(1, BinaryPrimitives.ReadUInt16BigEndian(query.AsSpan(4, 2)));
        Assert.Contains((byte)'_', query);
        Assert.Equal(0, query[^5]); // root label before QTYPE/QCLASS
    }

    [Fact]
    public void NormalizeQueryName_rejects_empty_controls_and_long_labels()
    {
        Assert.False(DnsTxtResolver.TryNormalizeQueryName(" ", out _));
        Assert.False(DnsTxtResolver.TryNormalizeQueryName("bad\u0001.example", out _));
        Assert.False(DnsTxtResolver.TryNormalizeQueryName(new string('a', 64) + ".example", out _));
    }

    private static byte[] BuildHeaderOnly(ushort id, ushort flags)
    {
        var buffer = new byte[12];
        BinaryPrimitives.WriteUInt16BigEndian(buffer.AsSpan(0, 2), id);
        BinaryPrimitives.WriteUInt16BigEndian(buffer.AsSpan(2, 2), flags);
        BinaryPrimitives.WriteUInt16BigEndian(buffer.AsSpan(4, 2), 0);
        return buffer;
    }

    private static byte[] BuildResponse(ushort id, ushort flags, IReadOnlyList<string[]> records, int ttl)
    {
        using var ms = new MemoryStream();
        Span<byte> header = stackalloc byte[12];
        BinaryPrimitives.WriteUInt16BigEndian(header[0..2], id);
        BinaryPrimitives.WriteUInt16BigEndian(header[2..4], flags);
        BinaryPrimitives.WriteUInt16BigEndian(header[4..6], 1); // qd
        BinaryPrimitives.WriteUInt16BigEndian(header[6..8], (ushort)records.Count);
        ms.Write(header);
        // question: _tara-link.example.test
        foreach (var label in new[] { "_tara-link", "example", "test" })
        {
            var bytes = Encoding.ASCII.GetBytes(label);
            ms.WriteByte((byte)bytes.Length);
            ms.Write(bytes);
        }

        ms.WriteByte(0);
        ms.WriteByte(0);
        ms.WriteByte(16);
        ms.WriteByte(0);
        ms.WriteByte(1);

        foreach (var strings in records)
        {
            ms.WriteByte(0xC0);
            ms.WriteByte(0x0C);
            ms.WriteByte(0);
            ms.WriteByte(16); // TXT
            ms.WriteByte(0);
            ms.WriteByte(1);
            Span<byte> t = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(t, ttl);
            ms.Write(t);
            var rdata = new List<byte>();
            foreach (var s in strings)
            {
                if (string.IsNullOrEmpty(s)) continue;
                var b = Encoding.UTF8.GetBytes(s);
                rdata.Add((byte)b.Length);
                rdata.AddRange(b);
            }

            ms.WriteByte((byte)(rdata.Count >> 8));
            ms.WriteByte((byte)rdata.Count);
            ms.Write(rdata.ToArray());
        }

        return ms.ToArray();
    }

    private static byte[] MutateFirstAnswerTtl(byte[] response, int ttl)
    {
        // Answer TTL is located after the question and answer name (2 bytes) + type/class (4 bytes).
        var offset = 12;
        while (response[offset] != 0)
            offset += 1 + response[offset];
        offset += 1 + 4; // root + qtype/qclass
        offset += 2 + 2 + 2; // pointer name + type + class
        BinaryPrimitives.WriteInt32BigEndian(response.AsSpan(offset, 4), ttl);
        return response;
    }
}

