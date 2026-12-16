using Car.Infrastructure.Identity;
using Car.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Car.Web.Services;

public interface ILocalUserBootstrapper
{
    Task ProvisionAsync(CancellationToken cancellationToken);
}

public sealed class LocalUserBootstrapper(
    CarDbContext dbContext,
    IPasswordHasher<CarUser> passwordHasher,
    IConfiguration configuration) : ILocalUserBootstrapper
{
    private static readonly HashSet<string> AllowedRoles =
    [
        "Car.Initiator",
        "Car.Owner",
        "Car.Approver"
    ];

    public async Task ProvisionAsync(CancellationToken cancellationToken)
    {
        var userName = RequiredSetting("Bootstrap:UserName");
        var email = RequiredSetting("Bootstrap:Email");
        var displayName = RequiredSetting("Bootstrap:DisplayName");
        var password = RequiredSetting("Bootstrap:Password");
        var roles = configuration.GetSection("Bootstrap:Roles")
            .GetChildren()
            .Select(section => section.Value)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (password.Length < 12)
        {
            throw new InvalidOperationException("Bootstrap password must be at least 12 characters.");
        }

        if (roles.Length == 0 || roles.Any(role => !AllowedRoles.Contains(role)))
        {
            throw new InvalidOperationException(
                "Bootstrap:Roles must contain one or more valid Car.Initiator, Car.Owner, or Car.Approver roles.");
        }

        var matchedUsers = await dbContext.Users
            .Where(user => user.UserName == userName || user.Email == email)
            .ToListAsync(cancellationToken);
        if (matchedUsers.Count > 1)
        {
            throw new InvalidOperationException("Bootstrap username and email belong to different users.");
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var user = matchedUsers.SingleOrDefault();
        if (user is null)
        {
            user = new CarUser
            {
                Id = email,
                UserName = userName,
                Email = email,
                DisplayName = displayName
            };
            dbContext.Users.Add(user);
        }
        else
        {
            user.UserName = userName;
            user.Email = email;
            user.DisplayName = displayName;
        }

        user.PasswordHash = passwordHasher.HashPassword(user, password);

        var currentRoles = await dbContext.UserRoles
            .Where(role => role.UserId == user.Id)
            .ToListAsync(cancellationToken);
        var targetRoles = roles.ToHashSet(StringComparer.Ordinal);
        dbContext.UserRoles.RemoveRange(currentRoles.Where(role => !targetRoles.Contains(role.Role)));
        var existingRoles = currentRoles.Select(role => role.Role).ToHashSet(StringComparer.Ordinal);
        dbContext.UserRoles.AddRange(targetRoles
            .Where(role => !existingRoles.Contains(role))
            .Select(role => new CarUserRole
        {
            UserId = user.Id,
            Role = role
        }));

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private string RequiredSetting(string key) =>
        configuration[key] is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException(
                $"Missing user-secrets setting '{key}'. Configure it before running the bootstrap command.");
}
