using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;

namespace SRConstruction.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    AccessTokenService tokens,
    TimeProvider timeProvider) : ControllerBase
{
    private static readonly DateTimeOffset LicenceExpiresAt =
        new(2026, 11, 30, 18, 0, 0, TimeSpan.FromMinutes(330));

    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(
        LoginRequest request)
    {
        if (timeProvider.GetUtcNow() >= LicenceExpiresAt)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Licence expired." });

        var user = await users.FindByEmailAsync(request.Email.Trim());

        if (user is null || !user.IsActive)
            return Unauthorized(new { message = "Invalid email or password." });

        var result = await signIn.CheckPasswordSignInAsync(
            user, request.Password, lockoutOnFailure: true);

        if (!result.Succeeded)
            return Unauthorized(new { message = "Invalid email or password." });

        var (token, expiresUtc) = tokens.Issue(user);
        return Ok(new LoginResponse(token, expiresUtc, Map(user)));
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<UserResponse>> Me()
    {
        var user = await CurrentUserAsync();
        return user is null ? Unauthorized() : Ok(Map(user));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        var user = await CurrentUserAsync();
        if (user is null)
            return Unauthorized();

        // Revoke every outstanding token for this account.
        var result = await users.UpdateSecurityStampAsync(user);
        return result.Succeeded ? NoContent() : StatusCode(500);
    }

    private async Task<AppUser?> CurrentUserAsync()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return id is null ? null : await users.FindByIdAsync(id);
    }

    private static UserResponse Map(AppUser user) =>
        new(user.Id, user.FullName, user.Email ?? "", user.Role, user.IsActive);
}
