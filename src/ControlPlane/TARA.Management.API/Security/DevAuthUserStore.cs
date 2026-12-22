namespace TARA.Management.API.Security;

public sealed class DevAuthUser
{
    public required string Username { get; init; }
    public required string Password { get; init; }
    public required string Role { get; init; }
    public required string DisplayName { get; init; }
    public string? TenantExternalKey { get; init; }
}

public sealed class DevAuthUserStore(IConfiguration configuration)
{
    public DevAuthUser? Validate(string username, string password)
    {
        var users = configuration.GetSection("Tara:DevAuth:Users").Get<List<DevAuthUser>>() ?? [];
        var user = users.FirstOrDefault(
            u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase));
        if (user is null)
        {
            return null;
        }

        return string.Equals(user.Password, password, StringComparison.Ordinal)
            ? user
            : null;
    }
}