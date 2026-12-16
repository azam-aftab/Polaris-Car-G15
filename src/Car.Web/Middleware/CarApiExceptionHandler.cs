using Car.Web.Services;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Car.Web.Middleware;

public sealed class CarApiExceptionHandler(
    ILogger<CarApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, detail, errors) = exception switch
        {
            CarApiException apiException =>
                (apiException.StatusCode, apiException.Title, apiException.Detail, apiException.Errors),
            BadHttpRequestException { StatusCode: StatusCodes.Status400BadRequest } =>
                (StatusCodes.Status400BadRequest, "Bad Request", "The request body is invalid.",
                    (IReadOnlyDictionary<string, string[]>?)null),
            _ => (0, string.Empty, string.Empty, null)
        };
        if (statusCode == 0)
        {
            return false;
        }

        logger.LogWarning(
            "Handled API error {StatusCode} for {Path}: {Title}",
            statusCode,
            httpContext.Request.Path,
            title);

        httpContext.Response.StatusCode = statusCode;
        var problem = errors is null
            ? new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Instance = httpContext.Request.Path
            }
            : new ValidationProblemDetails(errors.ToDictionary(entry => entry.Key, entry => entry.Value))
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Instance = httpContext.Request.Path
            };

        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}
