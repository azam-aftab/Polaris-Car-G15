using CARManagement.API.DTOs.Cars;
using CARManagement.Domain.Entities;
using Microsoft.AspNetCore.Http;

namespace CARManagement.API.Services;

public class InMemoryCarManagementStore : IInMemoryCarManagementStore
{
    private static readonly Lock SyncLock = new();
    private readonly List<User> _users;
    private readonly List<Car> _cars;

    public InMemoryCarManagementStore(IPasswordHasher passwordHasher)
    {
        _users = SeedUsers(passwordHasher);
        _cars = SeedCars(_users);
    }

    public IReadOnlyList<User> GetUsers()
    {
        lock (SyncLock)
        {
            return _users.Select(CloneUser).ToList();
        }
    }

    public IReadOnlyList<Car> GetCars()
    {
        lock (SyncLock)
        {
            return _cars.Select(CloneCar).ToList();
        }
    }

    public User? FindUserByEmail(string email)
    {
        lock (SyncLock)
        {
            var match = _users.FirstOrDefault(user => string.Equals(user.Email, email.Trim(), StringComparison.OrdinalIgnoreCase));
            return match is null ? null : CloneUser(match);
        }
    }

    public User? FindUserById(Guid id)
    {
        lock (SyncLock)
        {
            var match = _users.FirstOrDefault(user => user.Id == id);
            return match is null ? null : CloneUser(match);
        }
    }

    public User CreateUser(string name, string email, string passwordHash, string role, string plant)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();

        lock (SyncLock)
        {
            var user = new User
            {
                Id = Guid.NewGuid(),
                Name = name.Trim(),
                Email = normalizedEmail,
                PasswordHash = passwordHash,
                Role = role.Trim(),
                Plant = plant.Trim(),
                CreatedOn = DateTime.UtcNow
            };

            _users.Insert(0, user);
            return CloneUser(user);
        }
    }

    public Car? FindCarByNumber(string carNumber)
    {
        lock (SyncLock)
        {
            var car = _cars.FirstOrDefault(item => string.Equals(item.CarNumber, carNumber, StringComparison.OrdinalIgnoreCase));
            return car is null ? null : CloneCar(car);
        }
    }

    public Car CreateCar(CreateCarRequest request, User initiator)
    {
        lock (SyncLock)
        {
            var owner = ResolveOwner(request.AssignedOwnerId, initiator.Id);
            var approver = _users.FirstOrDefault(user => string.Equals(user.Role, "Approver", StringComparison.OrdinalIgnoreCase)) ?? initiator;
            var now = DateTime.UtcNow;
            var car = new Car
            {
                Id = Guid.NewGuid(),
                CarNumber = NextCarNumber(),
                Title = request.Title.Trim(),
                Description = request.Description.Trim(),
                Source = request.Source.Trim(),
                Severity = request.Severity.Trim(),
                Plant = request.Plant.Trim(),
                Line = request.Line.Trim(),
                PartNumber = request.PartNumber.Trim(),
                Status = "Draft",
                OwnerId = owner.Id,
                ApproverId = approver.Id,
                InitiatorId = initiator.Id,
                DueDate = request.DueDate,
                CreatedOn = now,
                ModifiedOn = now,
                History =
                [
                    CreateHistoryEntry(
                        carId: Guid.Empty,
                        actorName: initiator.Name,
                        action: "Draft created through the fast intake form.",
                        createdOn: now)
                ]
            };

            car.History[0].CarId = car.Id;
            _cars.Insert(0, car);
            return CloneCar(car);
        }
    }

    public Car? UpdateNotes(string carNumber, UpdateCarRequest request, string actorName)
    {
        lock (SyncLock)
        {
            var car = _cars.FirstOrDefault(item => string.Equals(item.CarNumber, carNumber, StringComparison.OrdinalIgnoreCase));
            if (car is null)
            {
                return null;
            }

            car.RootCause = request.RootCause ?? string.Empty;
            car.CorrectiveAction = request.CorrectiveAction ?? string.Empty;
            car.ValidationPlan = request.ValidationPlan ?? string.Empty;
            car.ClosureNotes = request.ClosureNotes ?? string.Empty;
            car.ModifiedOn = DateTime.UtcNow;
            car.History.Insert(0, CreateHistoryEntry(car.Id, actorName, "Workflow notes updated.", DateTime.UtcNow));
            return CloneCar(car);
        }
    }

    public TransitionResult ApplyTransition(string carNumber, User actor, string targetStatus, string? comment)
    {
        lock (SyncLock)
        {
            var car = _cars.FirstOrDefault(item => string.Equals(item.CarNumber, carNumber, StringComparison.OrdinalIgnoreCase));
            if (car is null)
            {
                return new TransitionResult
                {
                    Success = false,
                    StatusCode = StatusCodes.Status404NotFound,
                    ErrorMessage = $"No CAR exists with identifier '{carNumber}'."
                };
            }

            if (!TryValidateTransition(car.Status, targetStatus, actor.Role, out var requiresComment, out var errorMessage))
            {
                return new TransitionResult
                {
                    Success = false,
                    StatusCode = StatusCodes.Status400BadRequest,
                    ErrorMessage = errorMessage
                };
            }

            var trimmedComment = comment?.Trim();
            if (requiresComment && string.IsNullOrWhiteSpace(trimmedComment))
            {
                return new TransitionResult
                {
                    Success = false,
                    StatusCode = StatusCodes.Status400BadRequest,
                    ErrorMessage = "Enter a comment before using reject or cancel actions."
                };
            }

            car.Status = targetStatus;
            car.ModifiedOn = DateTime.UtcNow;
            var message = string.IsNullOrWhiteSpace(trimmedComment)
                ? $"Moved to {targetStatus}."
                : $"Moved to {targetStatus}. Comment: {trimmedComment}";
            car.History.Insert(0, CreateHistoryEntry(car.Id, actor.Name, message, DateTime.UtcNow));

            return new TransitionResult
            {
                Success = true,
                Car = CloneCar(car)
            };
        }
    }

    public Car? AddAttachment(string carNumber, string fileName, string actorName)
    {
        lock (SyncLock)
        {
            var car = _cars.FirstOrDefault(item => string.Equals(item.CarNumber, carNumber, StringComparison.OrdinalIgnoreCase));
            if (car is null)
            {
                return null;
            }

            var attachment = new Attachment
            {
                Id = Guid.NewGuid(),
                CarId = car.Id,
                OriginalFileName = fileName.Trim(),
                StoredFileName = fileName.Trim(),
                ContentType = "application/octet-stream",
                FileSize = 12_400_000,
                UploadedBy = actorName,
                CreatedOn = DateTime.UtcNow,
                ModifiedOn = DateTime.UtcNow
            };

            car.Attachments.Insert(0, attachment);
            car.ModifiedOn = DateTime.UtcNow;
            car.History.Insert(0, CreateHistoryEntry(car.Id, actorName, $"Attachment added: {attachment.OriginalFileName}.", DateTime.UtcNow));
            return CloneCar(car);
        }
    }

    public Car? RemoveAttachment(string carNumber, string attachmentId, string actorName)
    {
        lock (SyncLock)
        {
            var car = _cars.FirstOrDefault(item => string.Equals(item.CarNumber, carNumber, StringComparison.OrdinalIgnoreCase));
            if (car is null)
            {
                return null;
            }

            if (!Guid.TryParse(attachmentId, out var parsedAttachmentId))
            {
                return null;
            }

            var attachment = car.Attachments.FirstOrDefault(item => item.Id == parsedAttachmentId);
            if (attachment is null)
            {
                return null;
            }

            car.Attachments.Remove(attachment);
            car.ModifiedOn = DateTime.UtcNow;
            car.History.Insert(0, CreateHistoryEntry(car.Id, actorName, $"Attachment removed: {attachment.OriginalFileName}.", DateTime.UtcNow));
            return CloneCar(car);
        }
    }

    private User ResolveOwner(string assignedOwnerId, Guid fallbackOwnerId)
    {
        if (Guid.TryParse(assignedOwnerId, out var parsedOwnerId))
        {
            var owner = _users.FirstOrDefault(user => user.Id == parsedOwnerId);
            if (owner is not null)
            {
                return owner;
            }
        }

        return _users.First(user => user.Id == fallbackOwnerId);
    }

    private string NextCarNumber()
    {
        var nextNumber = _cars
            .Select(car => car.CarNumber)
            .Where(number => number.StartsWith("CAR-", StringComparison.OrdinalIgnoreCase))
            .Select(number => int.TryParse(number[4..], out var parsed) ? parsed : 1000)
            .DefaultIfEmpty(1000)
            .Max() + 1;

        return $"CAR-{nextNumber}";
    }

    private static bool TryValidateTransition(
        string currentStatus,
        string targetStatus,
        string role,
        out bool requiresComment,
        out string errorMessage)
    {
        requiresComment = false;
        errorMessage = string.Empty;

        var transitionMap = new Dictionary<string, List<(string TargetStatus, string[] Roles, bool RequiresComment)>>(StringComparer.OrdinalIgnoreCase)
        {
            ["Draft"] = [("Open", ["CarInitiator"], false)],
            ["Open"] = [("Root Cause", ["CarOwner", "QualityEngineer"], false)],
            ["Root Cause"] =
            [
                ("Corrective Action", ["CarOwner", "QualityEngineer"], false),
                ("Open", ["Approver", "QualityEngineer"], true)
            ],
            ["Corrective Action"] =
            [
                ("Validation", ["QualityEngineer", "CarOwner"], false),
                ("Root Cause", ["Approver"], true)
            ],
            ["Validation"] =
            [
                ("Closed", ["Approver"], false),
                ("Corrective Action", ["Approver"], true)
            ]
        };

        var allowed = transitionMap.TryGetValue(currentStatus, out var options)
            ? options.ToList()
            : [];
        allowed.Add(("Cancelled", ["Approver", "CarInitiator"], true));

        var match = allowed.FirstOrDefault(option => string.Equals(option.TargetStatus, targetStatus, StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(match.TargetStatus))
        {
            errorMessage = $"Transition from {currentStatus} to {targetStatus} is not allowed.";
            return false;
        }

        if (!match.Roles.Any(allowedRole => string.Equals(allowedRole, role, StringComparison.OrdinalIgnoreCase)))
        {
            errorMessage = $"Role '{role}' cannot move a CAR from {currentStatus} to {targetStatus}.";
            return false;
        }

        requiresComment = match.RequiresComment;
        return true;
    }

    private static AuditLog CreateHistoryEntry(Guid carId, string actorName, string action, DateTime createdOn)
    {
        return new AuditLog
        {
            Id = Guid.NewGuid(),
            CarId = carId,
            Action = action,
            CreatedBy = actorName,
            CreatedOn = createdOn,
            ModifiedOn = createdOn,
            OldValue = string.Empty,
            NewValue = string.Empty
        };
    }

    private static User CloneUser(User user)
    {
        return new User
        {
            Id = user.Id,
            Name = user.Name,
            Email = user.Email,
            PasswordHash = user.PasswordHash,
            Role = user.Role,
            Plant = user.Plant,
            CreatedOn = user.CreatedOn,
            ModifiedOn = user.ModifiedOn
        };
    }

    private static Car CloneCar(Car car)
    {
        return new Car
        {
            Id = car.Id,
            CarNumber = car.CarNumber,
            Title = car.Title,
            Description = car.Description,
            Source = car.Source,
            Severity = car.Severity,
            Plant = car.Plant,
            Line = car.Line,
            PartNumber = car.PartNumber,
            Status = car.Status,
            OwnerId = car.OwnerId,
            ApproverId = car.ApproverId,
            InitiatorId = car.InitiatorId,
            DueDate = car.DueDate,
            RootCause = car.RootCause,
            CorrectiveAction = car.CorrectiveAction,
            ValidationPlan = car.ValidationPlan,
            ClosureNotes = car.ClosureNotes,
            CreatedOn = car.CreatedOn,
            ModifiedOn = car.ModifiedOn,
            Attachments = car.Attachments.Select(CloneAttachment).ToList(),
            History = car.History.Select(CloneHistory).ToList()
        };
    }

    private static Attachment CloneAttachment(Attachment attachment)
    {
        return new Attachment
        {
            Id = attachment.Id,
            CarId = attachment.CarId,
            OriginalFileName = attachment.OriginalFileName,
            StoredFileName = attachment.StoredFileName,
            ContentType = attachment.ContentType,
            FileSize = attachment.FileSize,
            UploadedBy = attachment.UploadedBy,
            CreatedOn = attachment.CreatedOn,
            ModifiedOn = attachment.ModifiedOn
        };
    }

    private static AuditLog CloneHistory(AuditLog history)
    {
        return new AuditLog
        {
            Id = history.Id,
            CarId = history.CarId,
            Action = history.Action,
            OldValue = history.OldValue,
            NewValue = history.NewValue,
            CreatedBy = history.CreatedBy,
            CreatedOn = history.CreatedOn,
            ModifiedOn = history.ModifiedOn
        };
    }

    private static List<User> SeedUsers(IPasswordHasher passwordHasher)
    {
        var now = DateTime.UtcNow.AddDays(-10);
        return
        [
            new User
            {
                Id = Guid.Parse("11111111-1111-1111-1111-111111111111"),
                Name = "Ava Initiator",
                Email = "ava@example.com",
                PasswordHash = passwordHasher.Hash("Password1!"),
                Role = "CarInitiator",
                Plant = "Plant A",
                CreatedOn = now
            },
            new User
            {
                Id = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                Name = "Owen Owner",
                Email = "owen@example.com",
                PasswordHash = passwordHasher.Hash("Password1!"),
                Role = "CarOwner",
                Plant = "Plant B",
                CreatedOn = now
            },
            new User
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
                Name = "Quinn Quality",
                Email = "quinn@example.com",
                PasswordHash = passwordHasher.Hash("Password1!"),
                Role = "QualityEngineer",
                Plant = "Plant A",
                CreatedOn = now
            },
            new User
            {
                Id = Guid.Parse("44444444-4444-4444-4444-444444444444"),
                Name = "Aria Approver",
                Email = "aria@example.com",
                PasswordHash = passwordHasher.Hash("Password1!"),
                Role = "Approver",
                Plant = "Plant C",
                CreatedOn = now
            },
            new User
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555555"),
                Name = "Riley Readonly",
                Email = "riley@example.com",
                PasswordHash = passwordHasher.Hash("Password1!"),
                Role = string.Empty,
                Plant = "Plant A",
                CreatedOn = now
            }
        ];
    }

    private static List<Car> SeedCars(List<User> users)
    {
        var initiator = users.First(user => user.Email == "ava@example.com");
        var owner = users.First(user => user.Email == "owen@example.com");
        var quality = users.First(user => user.Email == "quinn@example.com");
        var approver = users.First(user => user.Email == "aria@example.com");

        return
        [
            CreateSeedCar(
                carNumber: "CAR-1001",
                title: "Brake pad wear spike on line 2",
                description: "Unexpected increase in brake pad wear detected during final inspection.",
                source: "Audit",
                severity: "High",
                plant: "Plant A",
                line: "Line 2",
                partNumber: "BP-4490",
                status: "Open",
                createdAt: DateTime.Parse("2026-11-28T08:00:00Z"),
                dueDate: DateTime.Parse("2026-12-03T00:00:00Z"),
                owner: owner,
                approver: approver,
                initiator: initiator,
                rootCause: string.Empty,
                correctiveAction: string.Empty,
                validationPlan: string.Empty,
                closureNotes: string.Empty,
                attachmentFileName: "inspection-photos.zip",
                attachmentUploadedBy: initiator.Name,
                history: [
                    (initiator.Name, "CAR created from audit finding.", DateTime.Parse("2026-11-28T08:00:00Z")),
                    (owner.Name, "Ownership accepted and due date confirmed.", DateTime.Parse("2026-11-29T09:30:00Z"))
                ]),
            CreateSeedCar(
                carNumber: "CAR-1002",
                title: "Paint adhesion issue on hood assembly",
                description: "Adhesion test failures observed after curing in three consecutive lots.",
                source: "Customer complaint",
                severity: "Critical",
                plant: "Plant B",
                line: "Line 5",
                partNumber: "HD-9920",
                status: "Root Cause",
                createdAt: DateTime.Parse("2026-11-20T11:00:00Z"),
                dueDate: DateTime.Parse("2026-12-07T00:00:00Z"),
                owner: owner,
                approver: approver,
                initiator: initiator,
                rootCause: "Bake cycle drift caused under-cured primer on the hood assembly line.",
                correctiveAction: string.Empty,
                validationPlan: string.Empty,
                closureNotes: string.Empty,
                attachmentFileName: null,
                attachmentUploadedBy: null,
                history: [
                    (initiator.Name, "CAR opened for customer complaint escalation.", DateTime.Parse("2026-11-20T11:00:00Z")),
                    (owner.Name, "Transitioned to Root Cause analysis.", DateTime.Parse("2026-11-25T10:00:00Z"))
                ]),
            CreateSeedCar(
                carNumber: "CAR-1003",
                title: "Torque drift on suspension fasteners",
                description: "Torque readings show a trend outside the upper control limit.",
                source: "SPC alert",
                severity: "Medium",
                plant: "Plant C",
                line: "Line 1",
                partNumber: "SF-3310",
                status: "Corrective Action",
                createdAt: DateTime.Parse("2026-11-18T07:45:00Z"),
                dueDate: DateTime.Parse("2026-12-12T00:00:00Z"),
                owner: quality,
                approver: approver,
                initiator: initiator,
                rootCause: "Torque tool calibration interval exceeded by 4 days.",
                correctiveAction: "Recalibrate tooling, retrain operators, and lock station when calibration expires.",
                validationPlan: string.Empty,
                closureNotes: string.Empty,
                attachmentFileName: null,
                attachmentUploadedBy: null,
                history: [
                    (initiator.Name, "SPC alert converted to CAR.", DateTime.Parse("2026-11-18T07:45:00Z"))
                ]),
            CreateSeedCar(
                carNumber: "CAR-1004",
                title: "Door harness clip misalignment",
                description: "Clip alignment issue found during layered process audit.",
                source: "Layered audit",
                severity: "Low",
                plant: "Plant A",
                line: "Line 4",
                partNumber: "DH-2201",
                status: "Validation",
                createdAt: DateTime.Parse("2026-11-10T12:00:00Z"),
                dueDate: DateTime.Parse("2026-12-05T00:00:00Z"),
                owner: quality,
                approver: approver,
                initiator: initiator,
                rootCause: "Fixture wear introduced 3 mm positional drift.",
                correctiveAction: "Replace fixture stop, add weekly wear verification, and update PM checklist.",
                validationPlan: "Run 3 shifts of layered audit checks with 100% conformance target.",
                closureNotes: string.Empty,
                attachmentFileName: null,
                attachmentUploadedBy: null,
                history: [
                    (quality.Name, "Validation monitoring plan started.", DateTime.Parse("2026-11-10T12:00:00Z"))
                ]),
            CreateSeedCar(
                carNumber: "CAR-1005",
                title: "Seat rail cosmetic scratch trend",
                description: "Recurring superficial scratches on inbound seat rail assemblies.",
                source: "Supplier containment",
                severity: "Medium",
                plant: "Plant B",
                line: "Line 6",
                partNumber: "SR-7840",
                status: "Closed",
                createdAt: DateTime.Parse("2026-10-22T09:00:00Z"),
                dueDate: DateTime.Parse("2026-11-15T00:00:00Z"),
                owner: owner,
                approver: approver,
                initiator: initiator,
                rootCause: "Packaging divider height insufficient for mixed pallet loads.",
                correctiveAction: "Supplier updated packaging dunnage and receiving check sheet.",
                validationPlan: "Verify three incoming shipments show zero damage.",
                closureNotes: "Closed after three clean lots and customer acknowledgement.",
                attachmentFileName: null,
                attachmentUploadedBy: null,
                history: [
                    (approver.Name, "CAR closed after successful validation.", DateTime.Parse("2026-11-16T09:00:00Z"))
                ])
        ];
    }

    private static Car CreateSeedCar(
        string carNumber,
        string title,
        string description,
        string source,
        string severity,
        string plant,
        string line,
        string partNumber,
        string status,
        DateTime createdAt,
        DateTime dueDate,
        User owner,
        User approver,
        User initiator,
        string rootCause,
        string correctiveAction,
        string validationPlan,
        string closureNotes,
        string? attachmentFileName,
        string? attachmentUploadedBy,
        IEnumerable<(string Actor, string Message, DateTime Timestamp)> history)
    {
        var carId = Guid.NewGuid();
        var attachments = new List<Attachment>();

        if (!string.IsNullOrWhiteSpace(attachmentFileName) && !string.IsNullOrWhiteSpace(attachmentUploadedBy))
        {
            attachments.Add(new Attachment
            {
                Id = Guid.NewGuid(),
                CarId = carId,
                OriginalFileName = attachmentFileName,
                StoredFileName = attachmentFileName,
                ContentType = "application/zip",
                FileSize = 18_200_000,
                UploadedBy = attachmentUploadedBy,
                CreatedOn = createdAt.AddMinutes(15),
                ModifiedOn = createdAt.AddMinutes(15)
            });
        }

        return new Car
        {
            Id = carId,
            CarNumber = carNumber,
            Title = title,
            Description = description,
            Source = source,
            Severity = severity,
            Plant = plant,
            Line = line,
            PartNumber = partNumber,
            Status = status,
            OwnerId = owner.Id,
            ApproverId = approver.Id,
            InitiatorId = initiator.Id,
            DueDate = dueDate,
            RootCause = rootCause,
            CorrectiveAction = correctiveAction,
            ValidationPlan = validationPlan,
            ClosureNotes = closureNotes,
            CreatedOn = createdAt,
            ModifiedOn = createdAt,
            Attachments = attachments,
            History = history.Select(entry => CreateHistoryEntry(carId, entry.Actor, entry.Message, entry.Timestamp)).OrderByDescending(entry => entry.CreatedOn).ToList()
        };
    }
}
