using System.Text.RegularExpressions;

namespace TARA.Domain.Routing;

public static partial class RoutingIdentifiers
{
    public static bool IsValidResourceId(string? id) =>
        id is not null && ResourceIdPattern().IsMatch(id);

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$")]
    private static partial Regex ResourceIdPattern();
}