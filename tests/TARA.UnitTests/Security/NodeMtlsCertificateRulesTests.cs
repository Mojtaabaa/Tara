using TARA.Management.API.Security;

namespace TARA.UnitTests.Security;

public class NodeMtlsCertificateRulesTests
{
    [Fact]
    public void ThumbprintsEqual_ignores_spaces_and_case()
    {
        var thumb = "ABCDEF01" + new string('0', 32);
        Assert.True(NodeMtlsCertificateRules.ThumbprintsEqual(thumb, thumb.ToLowerInvariant()));
        Assert.True(NodeMtlsCertificateRules.ThumbprintsEqual("AB CD EF 01" + new string('0', 32), thumb));
    }

    [Fact]
    public void NormalizeThumbprint_strips_spaces()
    {
        var normalized = NodeMtlsCertificateRules.NormalizeThumbprint("aa bb");
        Assert.DoesNotContain(' ', normalized);
        Assert.Equal("AABB", normalized);
    }
}