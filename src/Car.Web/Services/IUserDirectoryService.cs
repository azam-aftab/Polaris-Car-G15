using Car.Web.Contracts;

namespace Car.Web.Services;

public interface IUserDirectoryService
{
    Task<IReadOnlyList<CarAssigneeResponse>> GetAssigneesAsync(
        string role,
        CancellationToken cancellationToken);
}
