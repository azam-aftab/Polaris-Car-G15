using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CARManagement.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CARManagement.Infrastructure.Authentication;

public class JwtService : IJwtService
{
    private readonly JwtSettings _jwt;

    public JwtService(IOptions<JwtSettings> jwtOptions)
    {
        _jwt = jwtOptions.Value;
    }

    public string GenerateToken(User user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email),
            new("Plant", user.Plant),
            new("UserId", user.Id.ToString())
        };

        if (!string.IsNullOrWhiteSpace(user.Role))
        {
            claims.Add(new Claim(ClaimTypes.Role, user.Role));
        }

        byte[] secretKeyBytes = System.Text.Encoding.UTF8.GetBytes(_jwt.Key);

        var key = new SymmetricSecurityKey(secretKeyBytes);

        var creds = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            expires: GetExpiryUtc(),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }

    public DateTime GetExpiryUtc()
    {
        return DateTime.UtcNow.AddHours(_jwt.ExpiryHours);
    }
}