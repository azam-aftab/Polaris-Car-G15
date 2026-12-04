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
        var claims = new[]
        {
            new Claim(ClaimTypes.Name, user.Email),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("UserId", user.Id.ToString())
        };

        byte[] secretKeyBytes = System.Text.Encoding.UTF8.GetBytes(_jwt.Key);

        var key = new SymmetricSecurityKey(secretKeyBytes);

        var creds = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(
                _jwt.ExpiryHours),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler()
            .WriteToken(token);
    }
}