using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using TARA.Contracts;
using TARA.Contracts.Auth;
using TARA.Contracts.Gateway;
using TARA.Management.API.Security;
using TARA.Persistence.Nodes;

namespace TARA.Management.API.Controllers;

[ApiController]
[AllowAnonymous]
[Route($"{ApiRoutes.ManagementApiBase}/auth")]
public sealed class AuthController(
    DevAuthUserStore users,
    DevAuthNodeStore nodes,
    JwtTokenService tokens,
    ProxyNodeSyncService nodeSync,
    IOptions<TaraNodeMtlsOptions> nodeMtlsOptions,
    IHostEnvironment hostEnvironment) : ControllerBase
{
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
  [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public ActionResult<LoginResponse> Login([FromBody] LoginRequest request)
    {
        var user = users.Validate(request.Username, request.Password);
        if (user is null)
        {
            return Unauthorized(new { title = "Invalid username or password." });
        }

        var (token, expiresIn) = tokens.CreateToken(user.Username, user.DisplayName, user.Role, user.TenantExternalKey);
        return Ok(new LoginResponse(token, "Bearer", expiresIn, user.Role, user.DisplayName));
    }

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