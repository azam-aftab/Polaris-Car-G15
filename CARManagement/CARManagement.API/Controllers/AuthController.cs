using CARManagement.API.DTOs.Auth;
using CARManagement.API.Services;
using CARManagement.Infrastructure.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CARManagement.API.Controllers;

[ApiController]
[Route("auth")]
public class AuthController : ControllerBase
{
    private readonly IJwtService _jwtService;
    private readonly IInMemoryCarManagementStore _store;
    private readonly IPasswordHasher _passwordHasher;

    public AuthController(
        IJwtService jwtService,
        IInMemoryCarManagementStore store,
        IPasswordHasher passwordHasher)
    {
        _jwtService = jwtService;
        _store = store;
        _passwordHasher = passwordHasher;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public IActionResult Login(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email)
            || string.IsNullOrWhiteSpace(request.Password))
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["credentials"] = ["Email and password are required."]
            }));
        }

        var user = _store.FindUserByEmail(request.Email);
        if (user is null || !_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            return Problem(
                title: "Invalid credentials",
                detail: "Enter a valid email and password.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        return Ok(BuildResponse(user));
    }

    [AllowAnonymous]
    [HttpPost("signup")]
    public IActionResult SignUp(SignUpRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name)
            || string.IsNullOrWhiteSpace(request.Email)
            || string.IsNullOrWhiteSpace(request.Plant)
            || string.IsNullOrWhiteSpace(request.Password)
            || string.IsNullOrWhiteSpace(request.Role))
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["signup"] = ["Name, email, plant, password, and role are required."]
            }));
        }

        if (request.Password.Length < 8)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["password"] = ["Password must be at least 8 characters long."]
            }));
        }

        if (_store.FindUserByEmail(request.Email) is not null)
        {
            return Problem(
                title: "User already exists",
                detail: "An account with this email already exists.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var user = _store.CreateUser(
            request.Name,
            request.Email,
            _passwordHasher.Hash(request.Password),
            request.Role,
            request.Plant);

        return Ok(BuildResponse(user));
    }

    [Authorize]
    [HttpGet("me")]
    public IActionResult Me()
    {
        var userId = User.FindFirst("UserId")?.Value;
        if (!Guid.TryParse(userId, out var parsedUserId))
        {
            return Problem(
                title: "Invalid token",
                detail: "The authenticated session is missing the user identifier.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var user = _store.FindUserById(parsedUserId);
        if (user is null)
        {
            return Problem(
                title: "User not found",
                detail: "The authenticated user no longer exists.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        return Ok(MapUser(user));
    }

    private LoginResponse BuildResponse(CARManagement.Domain.Entities.User user)
    {
        return new LoginResponse
        {
            Token = _jwtService.GenerateToken(user),
            ExpiresAt = _jwtService.GetExpiryUtc(),
            User = MapUser(user)
        };
    }

    private static AuthUserResponse MapUser(CARManagement.Domain.Entities.User user)
    {
        return new AuthUserResponse
        {
            Id = user.Id.ToString(),
            Name = user.Name,
            Email = user.Email,
            Plant = user.Plant,
            Roles = string.IsNullOrWhiteSpace(user.Role) ? [] : [user.Role]
        };
    }
}