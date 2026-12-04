using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CARManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AuditController : ControllerBase
{
    [HttpGet("car/{id}")]
    public IActionResult GetAudit(Guid id)
    {
        return Ok();
    }
}