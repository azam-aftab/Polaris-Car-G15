using CARManagement.API.DTOs.Auth;
using CARManagement.Infrastructure.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace CARManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IJwtService _jwtService;

    public AuthController(IJwtService jwtService)
    {
        _jwtService = jwtService;
    }

    [HttpPost("login")]
    public IActionResult Login(LoginRequest request)
    {
        return Ok();
    }

    [HttpPost("refresh-token")]
    public IActionResult RefreshToken()
    {
        return Ok();
    }

    [HttpGet("me")]
    public IActionResult Me()
    {
        return Ok();
    }
}