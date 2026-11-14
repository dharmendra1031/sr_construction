using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Controllers;

[Authorize(Roles = UserRoles.Admin)]
[ApiController]
[Route("api/users")]
public sealed class UsersController(
    UserManager<AppUser> users,
    ConstructionDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserResponse>>> List(
        CancellationToken cancellationToken)
    {
        var items = await db.Users.AsNoTracking()
            .OrderBy(x => x.FullName)
            .Select(x => new UserResponse(x.Id, x.FullName, x.Email ?? "", x.Role, x.IsActive))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpPost]
    public async Task<ActionResult<UserResponse>> Create(
        CreateUserRequest request)
    {
        if (!UserRoles.IsValid(request.Role))
            return BadRequest(new { message = "Invalid user role." });
        if (string.IsNullOrWhiteSpace(request.FullName))
            return BadRequest(new { message = "Full name is required." });

        var email = request.Email.Trim();
        var user = new AppUser
        {
            UserName = email,
            Email = email,
            FullName = request.FullName.Trim(),
            Role = request.Role,
            IsActive = true
        };

        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded)
            return BadRequest(new { errors = created.Errors.Select(x => x.Description) });

        return CreatedAtAction(nameof(List), new UserResponse(
            user.Id, user.FullName, user.Email!, user.Role, user.IsActive));
    }

    [HttpPatch("{id:int}/role")]
    public async Task<IActionResult> ChangeRole(int id, UserRoleRequest request)
    {
        if (!UserRoles.IsValid(request.Role))
            return BadRequest(new { message = "Invalid user role." });

        var user = await users.FindByIdAsync(id.ToString());
        if (user is null)
            return NotFound();
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString())
            return Conflict(new { message = "You cannot change your own role." });

        user.Role = request.Role;
        var saved = await users.UpdateAsync(user);
        if (!saved.Succeeded)
            return BadRequest(new { errors = saved.Errors.Select(x => x.Description) });

        var revoked = await users.UpdateSecurityStampAsync(user);
        return revoked.Succeeded ? NoContent() : StatusCode(500);
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(int id, StatusRequest request)
    {
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null)
            return NotFound();
        if (!request.IsActive && User.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString())
            return Conflict(new { message = "You cannot deactivate your own account." });

        user.IsActive = request.IsActive;
        var saved = await users.UpdateAsync(user);
        if (!saved.Succeeded)
            return BadRequest(new { errors = saved.Errors.Select(x => x.Description) });

        var revoked = await users.UpdateSecurityStampAsync(user);
        return revoked.Succeeded ? NoContent() : StatusCode(500);
    }
}
