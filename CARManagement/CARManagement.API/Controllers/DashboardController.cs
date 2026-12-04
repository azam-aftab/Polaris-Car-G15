using CARManagement.API.DTOs.Cars;
using CARManagement.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CARManagement.API.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize]
public class DashboardController : ControllerBase
{
    private static readonly string[] OrderedSeverities = ["Low", "Medium", "High", "Critical"];
    private readonly IInMemoryCarManagementStore _store;

    public DashboardController(IInMemoryCarManagementStore store)
    {
        _store = store;
    }

    [HttpGet("summary")]
    public IActionResult Summary()
    {
        var cars = _store.GetCars();
        var severityCounts = OrderedSeverities.ToDictionary(
            severity => severity,
            severity => cars.Count(car => string.Equals(car.Severity, severity, StringComparison.OrdinalIgnoreCase)));

        return Ok(new DashboardSummaryResponse
        {
            SeverityCounts = severityCounts,
            Total = cars.Count,
            OverdueCount = cars.Count(car => car.DueDate.Date < DateTime.UtcNow.Date && car.Status is not "Closed" and not "Cancelled")
        });
    }

    [HttpGet("severity")]
    public IActionResult Severity()
    {
        var cars = _store.GetCars();
        return Ok(OrderedSeverities.ToDictionary(
            severity => severity,
            severity => cars.Count(car => string.Equals(car.Severity, severity, StringComparison.OrdinalIgnoreCase))));
    }
}