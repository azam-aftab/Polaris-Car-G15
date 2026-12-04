using CARManagement.Domain.Entities;

namespace CARManagement.API.Services;

public class TransitionResult
{
    public bool Success { get; init; }

    public int StatusCode { get; init; }

    public string ErrorMessage { get; init; } = string.Empty;

    public Car? Car { get; init; }
}
