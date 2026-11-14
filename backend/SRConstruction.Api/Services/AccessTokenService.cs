using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Services;

public sealed class AccessTokenService(IConfiguration configuration)
{
    public (string Token, DateTime ExpiresUtc) Issue(AppUser user)
    {
        var expiresUtc = DateTime.UtcNow.AddMinutes(45);
        var key = GetSigningKey(configuration);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email ?? ""),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("session_stamp", user.SecurityStamp ?? "")
        };

        var token = new JwtSecurityToken(
            issuer: "SRConstruction.Api",
            audience: "SRConstruction.Web",
            claims: claims,
            expires: expiresUtc,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresUtc);
    }

    public static SymmetricSecurityKey GetSigningKey(IConfiguration configuration)
    {
        var secret = configuration["Auth:SigningKey"] ?? "";
        if (Encoding.UTF8.GetByteCount(secret) < 32)
            throw new InvalidOperationException(
                "Auth:SigningKey must be configured with at least 32 UTF-8 bytes.");

        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
    }
}
