using CARManagement.API.DTOs.Cars;
using CARManagement.Domain.Entities;

namespace CARManagement.API.Services;

public interface IInMemoryCarManagementStore
{
    IReadOnlyList<User> GetUsers();

    IReadOnlyList<Car> GetCars();

    User? FindUserByEmail(string email);

    User? FindUserById(Guid id);

    User CreateUser(string name, string email, string passwordHash, string role, string plant);

    Car? FindCarByNumber(string carNumber);

    Car CreateCar(CreateCarRequest request, User initiator);

    Car? UpdateNotes(string carNumber, UpdateCarRequest request, string actorName);

    TransitionResult ApplyTransition(string carNumber, User actor, string targetStatus, string? comment);

    Car? AddAttachment(string carNumber, string fileName, string actorName);

    Car? RemoveAttachment(string carNumber, string attachmentId, string actorName);
}
