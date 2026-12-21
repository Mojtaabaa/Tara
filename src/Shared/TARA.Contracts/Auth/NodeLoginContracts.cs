namespace TARA.Contracts.Auth;

public sealed record NodeLoginRequest(Guid NodeId, string ApiKey);

public sealed record NodeLoginResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    Guid NodeId,
    Guid EnvironmentId);