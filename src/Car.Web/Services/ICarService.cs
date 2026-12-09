using Car.Domain.Workflow;
using Car.Web.Contracts;

namespace Car.Web.Services;

public interface ICarService
{
    Task<MeResponse> GetMeAsync(string userId, CancellationToken cancellationToken);
    Task<CarSummaryResponse> GetSummaryAsync(CancellationToken cancellationToken);
    Task<PagedCarsResponse> GetCarsAsync(CarListQuery query, CancellationToken cancellationToken);
    Task<CarDetailsResponse> GetCarAsync(Guid id, CancellationToken cancellationToken);
    Task<IReadOnlyList<AvailableTransitionResponse>> GetAvailableTransitionsAsync(
        Guid id,
        string userId,
        IReadOnlySet<CarRole> roles,
        CancellationToken cancellationToken);
    Task<CarDetailsResponse> CreateCarAsync(
        CreateCarRequest request,
        string initiatorId,
        string idempotencyKey,
        CancellationToken cancellationToken);
    Task<CarDetailsResponse> UpdateCarAsync(
        Guid id,
        UpdateCarRequest request,
        string userId,
        IReadOnlySet<CarRole> roles,
        CancellationToken cancellationToken);
    Task<CarDetailsResponse> TransitionAsync(
        Guid id,
        TransitionCarRequest request,
        string userId,
        IReadOnlySet<CarRole> roles,
        CancellationToken cancellationToken);
}

public sealed record CarListQuery(
    Car.Domain.Entities.CarStatus? Status,
    Car.Domain.Entities.CarSeverity? Severity,
    string? Plant,
    string? OwnerId,
    bool? Overdue,
    string? Search,
    string? SortBy,
    string? SortDirection,
    int Page,
    int PageSize);
