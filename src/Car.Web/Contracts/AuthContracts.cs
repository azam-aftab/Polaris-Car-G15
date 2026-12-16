using System.ComponentModel.DataAnnotations;

namespace Car.Web.Contracts;

/// <summary>Credentials for a local username/password sign-in.</summary>
public sealed record LoginRequest
{
    /// <summary>The provisioned application username or email address.</summary>
    [Required, StringLength(320, MinimumLength = 1)]
    public required string Username { get; init; }

    /// <summary>The local account password.</summary>
    [Required, StringLength(256, MinimumLength = 1)]
    public required string Password { get; init; }
}

/// <summary>A JWT bearer token issued after successful sign-in.</summary>
public sealed record LoginResponse(
    string AccessToken,
    string TokenType,
    DateTimeOffset ExpiresAt);

/// <summary>The signed-in application user and assigned CAR roles.</summary>
public sealed record MeResponse(
    string Id,
    string UserName,
    string DisplayName,
    IReadOnlyList<string> Roles);
