using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Auth;
using TARA.Management.API.Security;

namespace TARA.Management.API.Controllers;

[ApiController]
[AllowAnonymous]
[Route($"{ApiRoutes.ManagementApiBase}/auth")]
public sealed class AuthController(DevAuthUserStore users, JwtTokenService tokens) : ControllerBase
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

        var (token, expiresIn) = tokens.CreateToken(user.Username, user.DisplayName, user.Role);
        return Ok(new LoginResponse(token, "Bearer", expiresIn, user.Role, user.DisplayName));
    }
}