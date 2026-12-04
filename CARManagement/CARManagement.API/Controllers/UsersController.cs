using CARManagement.API.DTOs.Cars;
using CARManagement.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CARManagement.API.Controllers;

[ApiController]
[Route("api/v1/[controller]")]
[Authorize]
public class UsersController : ControllerBase
{
    private readonly IInMemoryCarManagementStore _store;

    public UsersController(IInMemoryCarManagementStore store)
    {
        _store = store;
    }

    [HttpGet]
    public IActionResult GetAll()
    {
        return Ok(_store.GetUsers().Select(MapUser).ToList());
    }

    [HttpGet("{id}")]
    public IActionResult GetById(Guid id)
    {
        var user = _store.FindUserById(id);
        return user is null
            ? NotFound(Problem(title: "User not found", detail: $"No user exists with id '{id}'.", statusCode: StatusCodes.Status404NotFound))
            : Ok(MapUser(user));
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