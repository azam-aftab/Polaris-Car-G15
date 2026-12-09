using Car.Web.Contracts;
using Car.Web.Services;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Car.Web.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/auth/login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting("login")
            .WithName("Login")
            .WithSummary("Sign in with a local username and password.")
            .WithDescription("Returns a short-lived JWT bearer token for the provisioned local account.")
            .Produces<LoginResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);
    }

    private static async Task<Results<Ok<LoginResponse>, UnauthorizedHttpResult>> LoginAsync(
        LoginRequest request,
        ILocalAuthenticationService authenticationService,
        CancellationToken cancellationToken)
    {
        var response = await authenticationService.LoginAsync(request, cancellationToken);
        return response is null
            ? TypedResults.Unauthorized()
            : TypedResults.Ok(response);
    }
}
