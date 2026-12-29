using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using SRConstruction.Api.Entities;

namespace SRConstruction.Api.Services;

public sealed class AccessTokenService(SymmetricSecurityKey signingKey)
{
    public (string Token, DateTime ExpiresUtc) Issue(AppUser user)
    {
        var expiresUtc = DateTime.UtcNow.AddMinutes(45);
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
            signingCredentials: new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresUtc);
    }

}
