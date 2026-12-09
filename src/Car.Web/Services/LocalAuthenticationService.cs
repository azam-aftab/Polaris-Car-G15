using Car.Infrastructure.Identity;
using Car.Infrastructure.Persistence;
using Car.Web.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Car.Web.Services;

public sealed class LocalAuthenticationService(
    CarDbContext dbContext,
    IPasswordHasher<CarUser> passwordHasher,
    IJwtTokenIssuer tokenIssuer) : ILocalAuthenticationService
{
    public async Task<LoginResponse?> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .SingleOrDefaultAsync(candidate =>
                candidate.UserName == request.Username || candidate.Email == request.Username,
                cancellationToken);

        if (user?.PasswordHash is null
            || passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password)
                == PasswordVerificationResult.Failed)
        {
            return null;
        }

        var roles = await dbContext.UserRoles.AsNoTracking()
            .Where(role => role.UserId == user.Id)
            .Select(role => role.Role)
            .ToListAsync(cancellationToken);

        return tokenIssuer.IssueToken(user, roles);
    }
}
