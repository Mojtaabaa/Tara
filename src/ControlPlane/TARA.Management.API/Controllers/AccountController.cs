using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Application.Console;
using TARA.Contracts;
using TARA.Contracts.Security;

namespace TARA.Management.API.Controllers;

[ApiController]
[Authorize(Policy = TaraPolicies.Viewer)]
[Route($"{ApiRoutes.ManagementApiBase}/account")]
public sealed class AccountController(ConsoleUserProfileService profiles) : ControllerBase
{
    [HttpGet("profile")]
    [ProducesResponseType(typeof(AccountProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AccountProfileDto>> GetProfileAsync(CancellationToken cancellationToken)
    {
        var username = GetUsername();
        var profile = await profiles.GetProfileAsync(username, cancellationToken);
        return Ok(ToDto(username, profile));
    }

    [HttpPut("profile")]
    [ProducesResponseType(typeof(AccountProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AccountProfileDto>> UpdateProfileAsync(
        [FromBody] UpdateAccountProfileRequest request,
        CancellationToken cancellationToken)
    {
        var username = GetUsername();
        var profile = await profiles.SaveProfileAsync(username, request.DisplayName, cancellationToken);
        return Ok(ToDto(username, profile));
    }

    [HttpPost("avatar")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    [ProducesResponseType(typeof(AccountProfileDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AccountProfileDto>> UploadAvatarAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file.Length == 0)
        {
            return BadRequest(new { title = "Empty file." });
        }

        var username = GetUsername();
        await using var stream = file.OpenReadStream();
        var profile = await profiles.SaveAvatarAsync(username, stream, Path.GetExtension(file.FileName), cancellationToken);
        return Ok(ToDto(username, profile));
    }

    [HttpGet("avatar")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetAvatar([FromQuery] string user)
    {
        if (string.IsNullOrWhiteSpace(user))
        {
            return BadRequest();
        }

        var path = profiles.GetAvatarPath(user);
        if (path is null)
        {
            return NotFound();
        }

        var contentType = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".gif" => "image/gif",
            _ => "image/jpeg",
        };

        return PhysicalFile(path, contentType);
    }

    private string GetUsername()
    {
        var name = User.FindFirstValue(ClaimTypes.Name) ?? User.FindFirstValue("unique_name");
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidOperationException("Username claim is missing from token.");
        }

        return name;
    }

    private AccountProfileDto ToDto(string username, ConsoleUserProfile profile)
    {
        var avatarUrl = profile.AvatarFileName is not null
            ? $"{ApiRoutes.ManagementApiBase}/account/avatar?user={Uri.EscapeDataString(username)}"
            : null;
        return new AccountProfileDto(username, profile.DisplayName, avatarUrl);
    }
}

public sealed record UpdateAccountProfileRequest(string DisplayName);
public sealed record AccountProfileDto(string Username, string DisplayName, string? AvatarUrl);