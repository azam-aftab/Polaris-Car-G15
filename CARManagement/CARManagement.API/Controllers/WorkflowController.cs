using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CARManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class WorkflowController : ControllerBase
{
    [HttpPost("{id}/open")]
    public IActionResult Open(Guid id)
    {
        return Ok();
    }

    [HttpPost("{id}/containment")]
    public IActionResult Containment(Guid id)
    {
        return Ok();
    }

    [HttpPost("{id}/rootcause")]
    public IActionResult RootCause(Guid id)
    {
        return Ok();
    }

    [HttpPost("{id}/correctiveaction")]
    public IActionResult CorrectiveAction(Guid id)
    {
        return Ok();
    }

    [HttpPost("{id}/verification")]
    public IActionResult Verification(Guid id)
    {
        return Ok();
    }

    [HttpPost("{id}/close")]
    public IActionResult Close(Guid id)
    {
        return Ok();
    }

    [HttpPost("{id}/reject")]
    public IActionResult Reject(Guid id)
    {
        return Ok();
    }

    [HttpPost("{id}/cancel")]
    public IActionResult Cancel(Guid id)
    {
        return Ok();
    }
}