namespace TARA.Contracts.Auth;

public sealed record LoginRequest(string Username, string Password);

public sealed record LoginResponse(
    string AccessToken,
    string TokenType,
    int ExpiresInSeconds,
    string Role,
    string DisplayName);

public sealed record OidcStatusDto(bool Enabled, string ProviderLabel);