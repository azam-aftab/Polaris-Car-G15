namespace Car.Web.Services;

public sealed class CarApiException(
    int statusCode,
    string title,
    string detail,
    IReadOnlyDictionary<string, string[]>? errors = null) : Exception(detail)
{
    public int StatusCode { get; } = statusCode;
    public string Title { get; } = title;
    public string Detail { get; } = detail;
    public IReadOnlyDictionary<string, string[]>? Errors { get; } = errors;

    public static CarApiException BadRequest(string detail, string? field = null) =>
        new(
            StatusCodes.Status400BadRequest,
            "Validation failed",
            detail,
            field is null ? null : new Dictionary<string, string[]> { [field] = [detail] });

    public static CarApiException Forbidden() =>
        new(StatusCodes.Status403Forbidden, "Forbidden", "You are not allowed to perform this action.");

    public static CarApiException NotFound() =>
        new(StatusCodes.Status404NotFound, "Not Found", "The requested CAR was not found.");

    public static CarApiException Conflict(string detail) =>
        new(StatusCodes.Status409Conflict, "Conflict", detail);

    public static CarApiException PayloadTooLarge(string detail) =>
        new(StatusCodes.Status413PayloadTooLarge, "Payload Too Large", detail);
}
