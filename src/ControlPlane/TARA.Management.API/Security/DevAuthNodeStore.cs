namespace TARA.Management.API.Security;

public sealed class DevAuthNodeCredential
{
    public Guid NodeId { get; init; }
    public required string ApiKey { get; init; }
    public Guid EnvironmentId { get; init; }
}

public sealed class DevAuthNodeStore(IConfiguration configuration)
{
    public DevAuthNodeCredential? Validate(Guid nodeId, string apiKey)
    {
        var nodes = configuration.GetSection("Tara:DevAuth:Nodes").Get<List<DevAuthNodeCredential>>() ?? [];
        return nodes.FirstOrDefault(
            n => n.NodeId == nodeId &&
                 string.Equals(n.ApiKey, apiKey, StringComparison.Ordinal));
    }
}