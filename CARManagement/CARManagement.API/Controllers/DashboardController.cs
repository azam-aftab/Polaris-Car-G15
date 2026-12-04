using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CARManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DashboardController : ControllerBase
{
    [HttpGet("summary")]
    public IActionResult Summary()
    {
        return Ok();
    }

    [HttpGet("status")]
    public IActionResult Status()
    {
        return Ok();
    }

    [HttpGet("severity")]
    public IActionResult Severity()
    {
        return Ok();
    }

    [HttpGet("overdue")]
    public IActionResult Overdue()
    {
        return Ok();
    }
}