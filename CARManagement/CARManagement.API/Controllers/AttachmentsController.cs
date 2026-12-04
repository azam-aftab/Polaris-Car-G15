using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CARManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AttachmentsController : ControllerBase
{
    [HttpPost("{carId}")]
    public IActionResult Upload(Guid carId)
    {
        return Ok();
    }

    [HttpGet("{carId}")]
    public IActionResult GetByCar(Guid carId)
    {
        return Ok();
    }

    [HttpGet("download/{id}")]
    public IActionResult Download(Guid id)
    {
        return Ok();
    }

    [HttpDelete("{id}")]
    public IActionResult Delete(Guid id)
    {
        return Ok();
    }
}