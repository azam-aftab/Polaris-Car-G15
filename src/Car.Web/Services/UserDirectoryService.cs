using Car.Infrastructure.Persistence;
using Car.Web.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Car.Web.Services;

public sealed class UserDirectoryService(CarDbContext dbContext) : IUserDirectoryService
{
    public async Task<IReadOnlyList<CarAssigneeResponse>> GetAssigneesAsync(
        string role,
        CancellationToken cancellationToken)
    {
        if (role is not "Car.Owner" and not "Car.Approver")
        {
            throw CarApiException.BadRequest("Role must be Car.Owner or Car.Approver.", "role");
        }

        return await dbContext.UserRoles.AsNoTracking()
            .Where(userRole => userRole.Role == role)
            .Join(
                dbContext.Users.AsNoTracking(),
                userRole => userRole.UserId,
                user => user.Id,
                (_, user) => user)
            .OrderBy(user => user.DisplayName)
            .Select(user => new CarAssigneeResponse(user.Id, user.UserName, user.DisplayName))
            .ToListAsync(cancellationToken);
    }
}
