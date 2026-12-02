using System.Data;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SRConstruction.Api.Contracts;
using SRConstruction.Api.Data;
using SRConstruction.Api.Entities;
using SRConstruction.Api.Services;

namespace SRConstruction.Api.Controllers;

[Authorize(Roles = UserRoles.Admin)]
[ApiController]
[Route("api/users")]
public sealed class UsersController(
    UserManager<AppUser> users,
    ConstructionDbContext db, StockPostingService posting) : ControllerBase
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

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await LockStaffAdminAsync()) return Forbid();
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

        await transaction.CommitAsync();
        return CreatedAtAction(nameof(List), new UserResponse(
            user.Id, user.FullName, user.Email!, user.Role, user.IsActive));
    }

    [HttpPatch("{id:int}/role")]
    public async Task<IActionResult> ChangeRole(int id, UserRoleRequest request)
    {
        if (!UserRoles.IsValid(request.Role))
            return BadRequest(new { message = "Invalid user role." });

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await LockStaffAdminAsync()) return Forbid();
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null)
            return NotFound();
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString())
            return Conflict(new { message = "You cannot change your own role." });

        user.Role = request.Role;
        // Identity persists the changed role and fresh security stamp together.
        var saved = await users.UpdateSecurityStampAsync(user);
        if (!saved.Succeeded)
            return BadRequest(new { errors = saved.Errors.Select(x => x.Description) });
        await transaction.CommitAsync();
        return NoContent();
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> ChangeStatus(int id, StatusRequest request)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (!await LockStaffAdminAsync()) return Forbid();
        var user = await users.FindByIdAsync(id.ToString());
        if (user is null)
            return NotFound();
        if (!request.IsActive && User.FindFirstValue(ClaimTypes.NameIdentifier) == id.ToString())
            return Conflict(new { message = "You cannot deactivate your own account." });

        user.IsActive = request.IsActive;
        var saved = await users.UpdateSecurityStampAsync(user);
        if (!saved.Succeeded)
            return BadRequest(new { errors = saved.Errors.Select(x => x.Description) });
        await transaction.CommitAsync();
        return NoContent();
    }

    // Recheck the caller after the lock: two administrators cannot concurrently
    // deactivate/demote each other using sessions validated before either change.
    private async Task<bool> LockStaffAdminAsync()
    {
        await posting.LockAsync("SRStaffAdministration", HttpContext.RequestAborted);
        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var stamp = User.FindFirstValue("session_stamp");
        if (!int.TryParse(actorId, out var id) || string.IsNullOrEmpty(stamp)) return false;
        return await db.Users.AsNoTracking().AnyAsync(x => x.Id == id && x.IsActive &&
            x.Role == UserRoles.Admin && x.SecurityStamp == stamp, HttpContext.RequestAborted);
    }
}
