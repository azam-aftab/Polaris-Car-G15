using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Car.Infrastructure.Identity;
using Car.Web.Contracts;
using Microsoft.IdentityModel.Tokens;

namespace Car.Web.Services;

public sealed class JwtTokenService(byte[] signingKey, TimeProvider timeProvider) : IJwtTokenIssuer
{
    public const string Issuer = "Car.Web";
    public const string Audience = "Car.Api";
    public static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(30);

    public LoginResponse IssueToken(CarUser user, IReadOnlyList<string> roles)
    {
        var now = timeProvider.GetUtcNow();
        var expiresAt = now.Add(TokenLifetime);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Name, user.UserName),
            new(JwtRegisteredClaimNames.Email, user.Email)
        };
        claims.AddRange(roles.Select(role => new Claim("role", role)));

        var signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(signingKey),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiresAt.UtcDateTime,
            signingCredentials: signingCredentials);

        return new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), "Bearer", expiresAt);
    }
}
