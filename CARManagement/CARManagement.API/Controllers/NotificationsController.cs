using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CARManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotificationsController : ControllerBase
{
    [HttpPost("email")]
    public IActionResult SendEmail()
    {
        return Ok();
    }

    [HttpPost("test")]
    public IActionResult SendTest()
    {
        return Ok();
    }

    [HttpGet]
    public IActionResult History()
    {
        return Ok();
    }
}