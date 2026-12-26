using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TARA.Application.Abstractions;
using TARA.Contracts;
using TARA.Contracts.Auth;
using TARA.Contracts.Gateway;
using TARA.Management.API.Security;
using TARA.Persistence.Nodes;

namespace TARA.Management.API.Controllers;

[ApiController]
[Route($"{ApiRoutes.ManagementApiBase}/auth")]
public sealed class AuthController(
    DevAuthUserStore users,
    DevAuthNodeStore nodes,
    JwtTokenService tokens,
    ProxyNodeSyncService nodeSync,
    IOptions<TaraNodeMtlsOptions> nodeMtlsOptions,
    IOptions<TaraOidcOptions> oidcOptions,
    IHostEnvironment hostEnvironment,
    IActivityLogWriter activityLogs) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("oidc/status")]
    [ProducesResponseType(typeof(OidcStatusDto), StatusCodes.Status200OK)]
    public ActionResult<OidcStatusDto> GetOidcStatus()
    {
        var oidc = oidcOptions.Value;
        return Ok(new OidcStatusDto(oidc.Enabled, oidc.ProviderLabel));
    }

    [AllowAnonymous]
    [HttpGet("oidc/login")]
    public IActionResult OidcLogin([FromQuery] string? returnUrl)
    {
        if (!oidcOptions.Value.Enabled)
        {
            return NotFound(new { title = "OIDC is not enabled." });
        }

        var redirectAfter = string.IsNullOrWhiteSpace(returnUrl)
            ? "/login/oidc-callback"
            : returnUrl.Trim();
        var completeUri = Url.Action(nameof(OidcComplete), values: new { returnUrl = redirectAfter });
        if (string.IsNullOrEmpty(completeUri))
        {
            return StatusCode(StatusCodes.Status500InternalServerError);
        }

        var properties = new AuthenticationProperties { RedirectUri = completeUri };
        return Challenge(properties, "Oidc");
    }

    [HttpGet("oidc/complete")]
    [Authorize(AuthenticationSchemes = TaraOidcOptions.HandoffScheme)]
    public async Task<IActionResult> OidcComplete([FromQuery] string? returnUrl, CancellationToken cancellationToken)
    {
        var oidc = oidcOptions.Value;
        var role = OidcRoleMapper.MapRole(User, oidc);
        var subject = OidcRoleMapper.ResolveSubject(User);
        var displayName = OidcRoleMapper.ResolveDisplayName(User);
        var (accessToken, _) = tokens.CreateToken(subject, displayName, role);

        await HttpContext.SignOutAsync(TaraOidcOptions.HandoffScheme);

        await activityLogs.AppendAsync(
            actor: subject,
            action: "GET auth/oidc/complete",
            resourceType: "session",
            resourceId: role,
            beforeJson: null,
            afterJson: null,
            detail: $"OIDC sign-in ({displayName}, role {role})",
            outcome: "Success",
            traceId: HttpContext.TraceIdentifier,
            cancellationToken);

        var target = string.IsNullOrWhiteSpace(returnUrl) ? "/login/oidc-callback" : returnUrl.Trim();
        var fragment =
            $"access_token={Uri.EscapeDataString(accessToken)}&role={Uri.EscapeDataString(role)}&display_name={Uri.EscapeDataString(displayName)}";
        return Redirect($"{target}#{fragment}");
    }
    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var username = request.Username?.Trim() ?? string.Empty;
        var user = users.Validate(username, request.Password);
        if (user is null)
        {
            await activityLogs.AppendAsync(
                actor: string.IsNullOrEmpty(username) ? "anonymous" : username,
                action: "POST auth/login",
                resourceType: "session",
                resourceId: null,
                beforeJson: null,
                afterJson: null,
                detail: "Invalid credentials",
                outcome: "Failed",
                traceId: HttpContext.TraceIdentifier,
                cancellationToken);
            return Unauthorized(new { title = "Invalid username or password." });
        }

        var (token, expiresIn) = tokens.CreateToken(user.Username, user.DisplayName, user.Role, user.TenantExternalKey);
        await activityLogs.AppendAsync(
            actor: user.Username,
            action: "POST auth/login",
            resourceType: "session",
            resourceId: user.Role,
            beforeJson: null,
            afterJson: null,
            detail: $"Console sign-in ({user.DisplayName}, role {user.Role})",
            outcome: "Success",
            traceId: HttpContext.TraceIdentifier,
            cancellationToken);
        return Ok(new LoginResponse(token, "Bearer", expiresIn, user.Role, user.DisplayName));
    }

    [AllowAnonymous]
    [HttpPost("node-login")]
    [ProducesResponseType(typeof(NodeLoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<NodeLoginResponse>> NodeLogin(
        [FromBody] NodeLoginRequest request,
        CancellationToken cancellationToken)
    {
        if (nodeMtlsOptions.Value.DisableJwtNodeLogin)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new { title = "JWT node-login is disabled. Use mutual TLS." });
        }

        var credential = nodes.Validate(request.NodeId, request.ApiKey);
        if (credential is null)
        {
            return Unauthorized(new { title = "Invalid node credentials." });
        }

        var identity = await nodeSync.GetNodeIdentityAsync(request.NodeId, cancellationToken);
        if (identity is null)
        {
            return Unauthorized(new { title = "Node is not registered or is disabled." });
        }

        var (name, environmentId) = identity.Value;
        var (token, expiresIn) = tokens.CreateNodeToken(request.NodeId, name, environmentId);
        return Ok(new NodeLoginResponse(token, "Bearer", expiresIn, request.NodeId, environmentId));
    }

    /// <summary>Development helper — gateway JWT for smoke tests (not for production clients).</summary>
    [AllowAnonymous]
    [HttpPost("gateway-dev-token")]
    [ProducesResponseType(typeof(GatewayDevTokenResponse), StatusCodes.Status200OK)]
    public ActionResult<GatewayDevTokenResponse> GatewayDevToken([FromBody] CreateTenantRequest request)
    {
        if (!hostEnvironment.IsDevelopment())
        {
            return NotFound();
        }

        var tenant = request.ExternalKey?.Trim();
        if (string.IsNullOrWhiteSpace(tenant))
        {
            return BadRequest(new { title = "ExternalKey is required." });
        }

        var (token, expiresIn, jwtId) = tokens.CreateGatewayToken(tenant);
        return Ok(new GatewayDevTokenResponse(token, expiresIn, jwtId, tenant));
    }
}