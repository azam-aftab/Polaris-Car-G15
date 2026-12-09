using System.Security.Claims;
using Car.Domain.Workflow;
using Car.Web.Contracts;
using Car.Web.Services;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Car.Web.Endpoints;

public static class CarEndpoints
{
    public static void MapCarEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1")
            .RequireAuthorization("CarRole")
            .WithTags("CARs");

        group.MapGet("/me", GetMeAsync)
            .WithName("GetCurrentUser")
            .WithSummary("Get the current user and CAR roles.")
            .WithDescription("Returns the authenticated account and its application-managed CAR role grants.")
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapGet("/users/assignees", GetAssigneesAsync)
            .WithName("GetCarAssignees")
            .WithSummary("List users assignable as a CAR owner or approver.")
            .WithDescription("Only application-managed user ID, username, and display name are returned.")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet("/cars/summary", GetSummaryAsync)
            .WithName("GetCarSummary")
            .WithSummary("Get dashboard counts for CARs.")
            .WithDescription("Returns counts by status and severity, plus the number of overdue CARs.");

        group.MapGet("/cars", GetCarsAsync)
            .WithName("GetCars")
            .WithSummary("List CARs with filters, sorting, and paging.")
            .WithDescription("Supports status, severity, plant, owner, overdue, search, dueDate/createdAt sorting, and paging.")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapGet("/cars/{id:guid}", GetCarAsync)
            .WithName("GetCarById")
            .WithSummary("Get a CAR and its history.")
            .WithDescription("Returns one CAR, its row version, and newest-first append-only history.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/cars/{id:guid}/transitions", GetAvailableTransitionsAsync)
            .WithName("GetAvailableCarTransitions")
            .WithSummary("Get transitions currently permitted for the signed-in user.")
            .WithDescription("Transition options are evaluated by the server-side workflow state machine.")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/cars", CreateCarAsync)
            .RequireAuthorization(policy => policy.RequireRole("Car.Initiator"))
            .WithName("CreateCar")
            .WithSummary("Create a CAR in Draft status.")
            .WithDescription("Requires an Idempotency-Key header. The initiator is taken from the validated JWT.")
            .Produces<CarDetailsResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPut("/cars/{id:guid}", UpdateCarAsync)
            .WithName("UpdateCar")
            .WithSummary("Update fields editable in the CAR's current status.")
            .WithDescription("Requires the latest Base64 RowVersion in the request body; conflicting edits return 409.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/cars/{id:guid}/transitions", TransitionAsync)
            .WithName("TransitionCar")
            .WithSummary("Apply a guarded CAR workflow transition.")
            .WithDescription("Accepts only transitions permitted by the domain CarWorkflow state machine.")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<Results<Ok<MeResponse>, UnauthorizedHttpResult>> GetMeAsync(
        ClaimsPrincipal principal,
        ICarService carService,
        CancellationToken cancellationToken)
    {
        var userId = principal.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await carService.GetMeAsync(userId, cancellationToken));
    }

    private static async Task<Ok<IReadOnlyList<CarAssigneeResponse>>> GetAssigneesAsync(
        [FromQuery] string role,
        IUserDirectoryService userDirectoryService,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await userDirectoryService.GetAssigneesAsync(role, cancellationToken));

    private static async Task<Ok<CarSummaryResponse>> GetSummaryAsync(
        ICarService carService,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await carService.GetSummaryAsync(cancellationToken));

    private static async Task<Ok<PagedCarsResponse>> GetCarsAsync(
        [AsParameters] CarListQueryParameters query,
        ICarService carService,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await carService.GetCarsAsync(
            new CarListQuery(
                query.Status,
                query.Severity,
                query.Plant,
                query.OwnerId,
                query.Overdue,
                query.Search,
                query.SortBy,
                query.SortDirection,
                query.Page,
                query.PageSize),
            cancellationToken));

    private static async Task<Ok<CarDetailsResponse>> GetCarAsync(
        Guid id,
        ICarService carService,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await carService.GetCarAsync(id, cancellationToken));

    private static async Task<Ok<IReadOnlyList<AvailableTransitionResponse>>> GetAvailableTransitionsAsync(
        Guid id,
        HttpContext httpContext,
        ICarService carService,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await carService.GetAvailableTransitionsAsync(
            id,
            GetUserId(httpContext.User),
            GetCarRoles(httpContext.User),
            cancellationToken));

    private static async Task<Created<CarDetailsResponse>> CreateCarAsync(
        CreateCarRequest request,
        HttpContext httpContext,
        ICarService carService,
        CancellationToken cancellationToken)
    {
        var userId = httpContext.User.FindFirstValue("sub");
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw CarApiException.Forbidden();
        }

        var response = await carService.CreateCarAsync(
            request,
            userId,
            httpContext.Request.Headers["Idempotency-Key"].ToString(),
            cancellationToken);

        return TypedResults.Created($"/api/v1/cars/{response.Id}", response);
    }

    private static async Task<Ok<CarDetailsResponse>> UpdateCarAsync(
        Guid id,
        UpdateCarRequest request,
        HttpContext httpContext,
        ICarService carService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(httpContext.User);
        var roles = GetCarRoles(httpContext.User);
        return TypedResults.Ok(await carService.UpdateCarAsync(id, request, userId, roles, cancellationToken));
    }

    private static async Task<Ok<CarDetailsResponse>> TransitionAsync(
        Guid id,
        TransitionCarRequest request,
        HttpContext httpContext,
        ICarService carService,
        CancellationToken cancellationToken)
    {
        var userId = GetUserId(httpContext.User);
        var roles = GetCarRoles(httpContext.User);
        return TypedResults.Ok(await carService.TransitionAsync(id, request, userId, roles, cancellationToken));
    }

    private static string GetUserId(ClaimsPrincipal principal) =>
        principal.FindFirstValue("sub") is { Length: > 0 } userId
            ? userId
            : throw CarApiException.Forbidden();

    private static IReadOnlySet<CarRole> GetCarRoles(ClaimsPrincipal principal) =>
        principal.FindAll("role")
            .Select(claim => claim.Value switch
            {
                "Car.Initiator" => CarRole.Initiator,
                "Car.Owner" => CarRole.Owner,
                "Car.Approver" => CarRole.Approver,
                _ => (CarRole?)null
            })
            .OfType<CarRole>()
            .ToHashSet();
}
