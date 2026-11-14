using System.ComponentModel.DataAnnotations;

namespace SRConstruction.Api.Contracts;

public sealed class LoginRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";
}

public sealed class CreateUserRequest
{
    [Required, MaxLength(120)]
    public string FullName { get; set; } = "";

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = "";

    [Required, MinLength(10)]
    public string Password { get; set; } = "";

    [Required]
    public string Role { get; set; } = "";
}

public sealed record UserResponse(int Id, string FullName, string Email, string Role, bool IsActive);

public sealed record LoginResponse(string AccessToken, DateTime ExpiresUtc, UserResponse User);

public sealed class UserRoleRequest
{
    [Required]
    public string Role { get; set; } = "";
}
