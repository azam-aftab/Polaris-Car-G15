using CARManagement.API.DTOs.Cars;
using CARManagement.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CARManagement.API.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize]
public class CarsController : ControllerBase
{
    private readonly IInMemoryCarManagementStore _store;

    public CarsController(IInMemoryCarManagementStore store)
    {
        _store = store;
    }

    [HttpPost]
    public IActionResult Create(CreateCarRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title)
            || string.IsNullOrWhiteSpace(request.Description)
            || string.IsNullOrWhiteSpace(request.Source)
            || string.IsNullOrWhiteSpace(request.Plant)
            || string.IsNullOrWhiteSpace(request.Line)
            || string.IsNullOrWhiteSpace(request.PartNumber)
            || string.IsNullOrWhiteSpace(request.AssignedOwnerId)
            || request.DueDate == default)
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["car"] = ["Complete the required CAR fields before saving."]
            }));
        }

        var currentUser = GetCurrentUser();
        if (currentUser is null)
        {
            return Unauthorized();
        }

        var created = _store.CreateCar(request, currentUser);
        return CreatedAtAction(nameof(GetById), new { id = created.CarNumber }, MapCar(created));
    }

    [HttpGet]
    public IActionResult GetAll(
        [FromQuery] string? status,
        [FromQuery] string? severity,
        [FromQuery] string? plant,
        [FromQuery] string? ownerId,
        [FromQuery] bool overdueOnly = false,
        [FromQuery] string? sortBy = "dueDate",
        [FromQuery] string? sortDirection = "asc",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 5)
    {
        var users = _store.GetUsers().ToList();
        var cars = _store.GetCars();

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
        {
            cars = cars.Where(car => string.Equals(car.Status, status, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(severity) && !string.Equals(severity, "All", StringComparison.OrdinalIgnoreCase))
        {
            cars = cars.Where(car => string.Equals(car.Severity, severity, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(plant) && !string.Equals(plant, "All", StringComparison.OrdinalIgnoreCase))
        {
            cars = cars.Where(car => string.Equals(car.Plant, plant, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(ownerId) && !string.Equals(ownerId, "All", StringComparison.OrdinalIgnoreCase))
        {
            cars = cars.Where(car => string.Equals(car.OwnerId.ToString(), ownerId, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (overdueOnly)
        {
            var today = DateTime.UtcNow.Date;
            cars = cars.Where(car => car.DueDate.Date < today && car.Status is not "Closed" and not "Cancelled").ToList();
        }

        cars = SortCars(cars, sortBy, sortDirection);

        var total = cars.Count;
        var normalizedPage = Math.Max(1, page);
        var normalizedPageSize = pageSize is 5 or 10 or 20 ? pageSize : 5;

        var items = cars
            .Skip((normalizedPage - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .Select(MapCar)
            .ToList();

        return Ok(new CarSearchResponse
        {
            Items = items,
            Total = total,
            AvailablePlants = _store.GetCars().Select(car => car.Plant).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(plantName => plantName).ToList(),
            Owners = users.Select(MapUser).ToList()
        });
    }

    [HttpGet("{id}")]
    public IActionResult GetById(string id)
    {
        var car = _store.FindCarByNumber(id);
        return car is null
            ? NotFound(Problem(title: "CAR not found", detail: $"No CAR exists with identifier '{id}'.", statusCode: StatusCodes.Status404NotFound))
            : Ok(MapCar(car));
    }

    [HttpPut("{id}/notes")]
    public IActionResult Update(string id, UpdateCarRequest request)
    {
        var currentUser = GetCurrentUser();
        if (currentUser is null)
        {
            return Unauthorized();
        }

        var updated = _store.UpdateNotes(id, request, currentUser.Name);
        return updated is null
            ? NotFound(Problem(title: "CAR not found", detail: $"No CAR exists with identifier '{id}'.", statusCode: StatusCodes.Status404NotFound))
            : Ok(MapCar(updated));
    }

    [HttpPost("{id}/transitions")]
    public IActionResult Transition(string id, CarTransitionRequest request)
    {
        var currentUser = GetCurrentUser();
        if (currentUser is null)
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(request.TargetStatus))
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["targetStatus"] = ["A target status is required."]
            }));
        }

        var result = _store.ApplyTransition(id, currentUser, request.TargetStatus, request.Comment);
        if (!result.Success)
        {
            return Problem(
                title: "Transition rejected",
                detail: result.ErrorMessage,
                statusCode: result.StatusCode);
        }

        return Ok(MapCar(result.Car!));
    }

    [HttpPost("{id}/attachments")]
    public IActionResult AddAttachment(string id, AddAttachmentRequest request)
    {
        var currentUser = GetCurrentUser();
        if (currentUser is null)
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(request.FileName))
        {
            return ValidationProblem(new ValidationProblemDetails(new Dictionary<string, string[]>
            {
                ["fileName"] = ["Attachment file name is required."]
            }));
        }

        var updated = _store.AddAttachment(id, request.FileName, currentUser.Name);
        return updated is null
            ? NotFound(Problem(title: "CAR not found", detail: $"No CAR exists with identifier '{id}'.", statusCode: StatusCodes.Status404NotFound))
            : Ok(MapCar(updated));
    }

    [HttpDelete("{id}/attachments/{attachmentId}")]
    public IActionResult Delete(string id, string attachmentId)
    {
        var currentUser = GetCurrentUser();
        if (currentUser is null)
        {
            return Unauthorized();
        }

        var updated = _store.RemoveAttachment(id, attachmentId, currentUser.Name);
        return updated is null
            ? NotFound(Problem(title: "Attachment not found", detail: $"The requested attachment does not exist for CAR '{id}'.", statusCode: StatusCodes.Status404NotFound))
            : Ok(MapCar(updated));
    }

    private CARManagement.Domain.Entities.User? GetCurrentUser()
    {
        var userId = User.FindFirst("UserId")?.Value;
        return Guid.TryParse(userId, out var parsedUserId)
            ? _store.FindUserById(parsedUserId)
            : null;
    }

    private static List<CARManagement.Domain.Entities.Car> SortCars(
        IReadOnlyList<CARManagement.Domain.Entities.Car> cars,
        string? sortBy,
        string? sortDirection)
    {
        var sortDescending = string.Equals(sortDirection, "desc", StringComparison.OrdinalIgnoreCase);
        var sorted = string.Equals(sortBy, "createdAt", StringComparison.OrdinalIgnoreCase)
            ? (sortDescending ? cars.OrderByDescending(car => car.CreatedOn) : cars.OrderBy(car => car.CreatedOn))
            : (sortDescending ? cars.OrderByDescending(car => car.DueDate) : cars.OrderBy(car => car.DueDate));

        return sorted.ToList();
    }

    private static CarResponse MapCar(CARManagement.Domain.Entities.Car car)
    {
        return new CarResponse
        {
            Id = car.CarNumber,
            Title = car.Title,
            Description = car.Description,
            Source = car.Source,
            Severity = car.Severity,
            Status = car.Status,
            Plant = car.Plant,
            Line = car.Line,
            PartNumber = car.PartNumber,
            AssignedOwnerId = car.OwnerId.ToString(),
            InitiatorId = car.InitiatorId.ToString(),
            RootCause = car.RootCause,
            CorrectiveAction = car.CorrectiveAction,
            ValidationPlan = car.ValidationPlan,
            ClosureNotes = car.ClosureNotes,
            Attachments = car.Attachments
                .OrderByDescending(attachment => attachment.CreatedOn)
                .Select(attachment => new CarAttachmentResponse
                {
                    Id = attachment.Id.ToString(),
                    FileName = attachment.OriginalFileName,
                    SizeMb = Math.Round(attachment.FileSize / 1024d / 1024d, 1),
                    UploadedAt = attachment.CreatedOn,
                    UploadedBy = attachment.UploadedBy
                })
                .ToList(),
            History = car.History
                .OrderByDescending(entry => entry.CreatedOn)
                .Select(entry => new CarHistoryResponse
                {
                    Id = entry.Id.ToString(),
                    Timestamp = entry.CreatedOn,
                    Actor = entry.CreatedBy,
                    Message = entry.Action
                })
                .ToList(),
            DueDate = car.DueDate,
            CreatedAt = car.CreatedOn
        };
    }

    private static UserResponse MapUser(CARManagement.Domain.Entities.User user)
    {
        return new UserResponse
        {
            Id = user.Id.ToString(),
            Name = user.Name,
            Email = user.Email,
            Plant = user.Plant,
            Roles = string.IsNullOrWhiteSpace(user.Role) ? [] : [user.Role]
        };
    }
}